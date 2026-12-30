#include "hook_engine.h"
#include "x64_lde.h"
#include <tlhelp32.h>
#include <cstring>
#include <utility>

// ============================================================================
// hook_engine.cpp
// ============================================================================

namespace {

constexpr size_t kPatchSize = 5;         // E9 rel32
constexpr size_t kRelayOffsetInPage = 0x800;

// 绝对跳转：FF 25 00 00 00 00 <addr64>   (jmp qword ptr [rip+0])
inline void EmitAbsJump(uint8_t* dst, const void* target) {
    dst[0] = 0xFF; dst[1] = 0x25;
    dst[2] = 0; dst[3] = 0; dst[4] = 0; dst[5] = 0;
    uint64_t a = (uint64_t)(uintptr_t)target;
    memcpy(dst + 6, &a, 8);
}

inline bool FitsRel32(const uint8_t* from, const uint8_t* to) {
    int64_t d = (int64_t)(to - from);
    return d >= INT32_MIN && d <= INT32_MAX;
}

// 在 target 附近（±2GB 内）找一块空闲可执行内存
uint8_t* AllocNear(const void* target, size_t size) {
    SYSTEM_INFO si{};
    GetSystemInfo(&si);
    const uintptr_t gran = si.dwAllocationGranularity;
    const uintptr_t base = (uintptr_t)target & ~(uintptr_t)(gran - 1);
    const uintptr_t lo = (uintptr_t)si.lpMinimumApplicationAddress;
    const uintptr_t hi = (uintptr_t)si.lpMaximumApplicationAddress;

    for (uintptr_t delta = gran; delta < 0x7FF00000ULL; delta += gran) {
        uintptr_t cands[2] = { base - delta, base + delta };
        for (uintptr_t c : cands) {
            if (c < lo || c + size > hi) continue;
            void* p = VirtualAlloc((void*)c, size, MEM_RESERVE | MEM_COMMIT, PAGE_EXECUTE_READWRITE);
            if (p) return (uint8_t*)p;
        }
    }
    return nullptr;
}

struct SuspendedThread {
    HANDLE handle;
    DWORD  tid;
};

// 挂起当前进程中的其它线程。
// 如果某个线程的 RIP 正好落在 [patchAddr, patchAddr + patchLen) 内，
// 把它重定位到 trampoline 中对应指令的副本上（origOffToTrampOff 记录映射）。
std::vector<SuspendedThread> SuspendOtherThreads(const uint8_t* patchAddr, size_t patchLen,
                                                 const uint8_t* trampBase,
                                                 const std::vector<std::pair<uint32_t, uint32_t>>& offMap) {
    std::vector<SuspendedThread> out;
    HANDLE snap = CreateToolhelp32Snapshot(TH32CS_SNAPTHREAD, 0);
    if (snap == INVALID_HANDLE_VALUE) return out;

    DWORD pid = GetCurrentProcessId();
    DWORD self = GetCurrentThreadId();
    THREADENTRY32 te{};
    te.dwSize = sizeof(te);
    if (Thread32First(snap, &te)) {
        do {
            if (te.th32OwnerProcessID != pid || te.th32ThreadID == self) continue;
            HANDLE h = OpenThread(THREAD_SUSPEND_RESUME | THREAD_GET_CONTEXT | THREAD_SET_CONTEXT |
                                  THREAD_QUERY_INFORMATION, FALSE, te.th32ThreadID);
            if (!h) continue;
            if (SuspendThread(h) == (DWORD)-1) { CloseHandle(h); continue; }

            if (trampBase != nullptr) {
                CONTEXT ctx{};
                ctx.ContextFlags = CONTEXT_CONTROL;
                if (GetThreadContext(h, &ctx)) {
                    uint64_t rip = ctx.Rip;
                    if (rip >= (uint64_t)(uintptr_t)patchAddr && rip < (uint64_t)(uintptr_t)(patchAddr + patchLen)) {
                        uint32_t off = (uint32_t)(rip - (uint64_t)(uintptr_t)patchAddr);
                        for (const auto& m : offMap) {
                            if (m.first == off) {
                                ctx.Rip = (uint64_t)(uintptr_t)(trampBase + m.second);
                                SetThreadContext(h, &ctx);
                                break;
                            }
                        }
                    }
                }
            }
            out.push_back({ h, te.th32ThreadID });
        } while (Thread32Next(snap, &te));
    }
    CloseHandle(snap);
    return out;
}

void ResumeThreads(std::vector<SuspendedThread>& list) {
    for (auto& t : list) {
        ResumeThread(t.handle);
        CloseHandle(t.handle);
    }
    list.clear();
}

bool WriteCode(const uint8_t* addr, const uint8_t* data, size_t size,
               const uint8_t* trampBase = nullptr,
               const std::vector<std::pair<uint32_t, uint32_t>>* offMap = nullptr) {
    std::vector<std::pair<uint32_t, uint32_t>> empty;
    auto list = SuspendOtherThreads(addr, size, trampBase, offMap ? *offMap : empty);

    DWORD oldProtect = 0;
    BOOL ok = VirtualProtect((void*)addr, size, PAGE_EXECUTE_READWRITE, &oldProtect);
    if (ok) {
        memcpy((void*)addr, data, size);
        DWORD tmp = 0;
        VirtualProtect((void*)addr, size, oldProtect, &tmp);
        FlushInstructionCache(GetCurrentProcess(), addr, size);
    }
    ResumeThreads(list);
    return ok != 0;
}

} // namespace

// ---------------------------------------------------------------------------
struct HookEngine::Record {
    uint8_t* target = nullptr;
    uint8_t* detour = nullptr;
    uint8_t* page = nullptr;       // VirtualAlloc 得到的整页（trampoline 与 relay 同页）
    uint8_t* trampoline = nullptr;
    uint8_t* relay = nullptr;
    uint8_t  saved[16] = {};       // target 开头被覆盖前的原始字节
    uint32_t savedLen = 0;         // 被覆盖长度（= 5）
    uint32_t copiedLen = 0;        // trampoline 里搬运的原指令总长
    bool     enabled = false;
};

HookEngine& HookEngine::Instance() {
    static HookEngine inst;
    return inst;
}

HookEngine::Record* HookEngine::Find(void* target) {
    for (auto* r : records_) {
        if (r->target == (uint8_t*)target) return r;
    }
    return nullptr;
}

bool HookEngine::Install(void* targetVoid, void* detourVoid, void** origOut) {
    std::lock_guard<std::mutex> lk(mutex_);
    uint8_t* target = (uint8_t*)targetVoid;
    uint8_t* detour = (uint8_t*)detourVoid;
    if (!target || !detour) return false;
    if (Find(target)) return false;                       // 同一目标不重复挂钩

    // --- 0. 目标与跳板地址都必须落在可执行/可读内存里 ---
    MEMORY_BASIC_INFORMATION mbi{};
    if (VirtualQuery(target, &mbi, sizeof(mbi)) == 0 || mbi.State != MEM_COMMIT) return false;
    if (VirtualQuery(detour, &mbi, sizeof(mbi)) == 0 || mbi.State != MEM_COMMIT) return false;

    // --- 1. 解码 target 开头若干条完整指令，凑够 5 字节 ---
    X64Insn insns[16];
    uint32_t srcOff[16];
    int n = 0;
    uint32_t copied = 0;
    while (copied < kPatchSize) {
        if (n >= 16) return false;
        X64Insn in{};
        if (!DecodeX64Insn(target + copied, in) || in.len == 0) return false;
        insns[n] = in;
        srcOff[n] = copied;
        copied += in.len;
        ++n;
    }

    // --- 2. 分配可执行内存（同页内：trampoline + relay） ---
    uint8_t* page = AllocNear(target, 0x1000);
    if (!page) return false;
    uint8_t* tramp = page;
    uint8_t* relay = page + kRelayOffsetInPage;

    // --- 3. 生成 trampoline：搬运并修正相对寻址 ---
    uint8_t* dst = tramp;
    uint32_t trampOff[16];
    for (int k = 0; k < n; ++k) {
        const uint8_t* src = target + srcOff[k];
        const X64Insn& in = insns[k];
        trampOff[k] = (uint32_t)(dst - tramp);
        switch (in.brKind) {
        case 1: { // jcc rel8 → 0F 8x rel32
            int8_t rel = *(const int8_t*)(src + in.brOffset);
            const uint8_t* dest = src + in.len + rel;
            dst[0] = 0x0F;
            dst[1] = (uint8_t)(0x80 | (src[in.opcodeOffset] & 0x0F));
            int32_t nr = (int32_t)(dest - (dst + 6));
            memcpy(dst + 2, &nr, 4);
            dst += 6;
            break;
        }
        case 2: { // jcc rel32
            int32_t rel = *(const int32_t*)(src + in.brOffset);
            const uint8_t* dest = src + in.len + rel;
            memcpy(dst, src, in.len);
            int32_t nr = (int32_t)(dest - (dst + in.len));
            memcpy(dst + in.brOffset, &nr, 4);
            dst += in.len;
            break;
        }
        case 3: { // jmp rel8 → 绝对跳转
            int8_t rel = *(const int8_t*)(src + in.brOffset);
            const uint8_t* dest = src + in.len + rel;
            EmitAbsJump(dst, dest);
            dst += 14;
            break;
        }
        case 4: { // jmp rel32 → 绝对跳转
            int32_t rel = *(const int32_t*)(src + in.brOffset);
            const uint8_t* dest = src + in.len + rel;
            EmitAbsJump(dst, dest);
            dst += 14;
            break;
        }
        case 5: { // call rel32 → call qword ptr [rip+2] + addr64
            int32_t rel = *(const int32_t*)(src + in.brOffset);
            const uint8_t* dest = src + in.len + rel;
            dst[0] = 0xFF; dst[1] = 0x15;
            uint32_t disp = 2;
            memcpy(dst + 2, &disp, 4);
            uint64_t a = (uint64_t)(uintptr_t)dest;
            memcpy(dst + 6, &a, 8);
            dst += 14;
            break;
        }
        default: {
            memcpy(dst, src, in.len);
            if (in.ripRel) {
                int32_t origDisp = *(const int32_t*)(src + in.dispOffset);
                const uint8_t* dest = src + in.len + origDisp;
                int32_t newDisp = (int32_t)(dest - (dst + in.len));
                memcpy(dst + in.dispOffset, &newDisp, 4);
            }
            dst += in.len;
            break;
        }
        }
    }
    // 末尾跳回 target + copied
    EmitAbsJump(dst, target + copied);
    dst += 14;

    // 原偏移 → trampoline 偏移 映射（挂起线程时修正 RIP 用）
    std::vector<std::pair<uint32_t, uint32_t>> offMap;
    for (int k = 0; k < n; ++k) offMap.push_back({ srcOff[k], trampOff[k] });

    // --- 4. 生成对 target 的补丁：E9 rel32 -> detour（距离过远则经 relay 中转） ---
    uint8_t* jmpTo = detour;
    if (!FitsRel32(target + kPatchSize, detour)) {
        EmitAbsJump(relay, detour);
        jmpTo = relay;
    }
    uint8_t patch[8] = {};
    patch[0] = 0xE9;
    int32_t rel = (int32_t)(jmpTo - (target + kPatchSize));
    memcpy(patch + 1, &rel, 4);

    // --- 5. 记录并写入 ---
    Record* rec = new Record();
    rec->target = target;
    rec->detour = detour;
    rec->page = page;
    rec->trampoline = tramp;
    rec->relay = relay;
    memcpy(rec->saved, target, kPatchSize);
    rec->savedLen = (uint32_t)kPatchSize;
    rec->copiedLen = copied;

    if (!WriteCode(target, patch, kPatchSize, tramp, &offMap)) {
        delete rec;
        VirtualFree(page, 0, MEM_RELEASE);
        return false;
    }
    rec->enabled = true;
    records_.push_back(rec);
    if (origOut) *origOut = (void*)tramp;
    return true;
}

bool HookEngine::SetEnabled(void* targetVoid, bool enable) {
    std::lock_guard<std::mutex> lk(mutex_);
    Record* r = Find(targetVoid);
    if (!r) return false;
    if (r->enabled == enable) return true;

    if (enable) {
        uint8_t patch[8] = {};
        patch[0] = 0xE9;
        int32_t rel = (int32_t)(r->detour - (r->target + kPatchSize));
        if (!FitsRel32(r->target + kPatchSize, r->detour)) {
            EmitAbsJump(r->relay, r->detour);
            rel = (int32_t)(r->relay - (r->target + kPatchSize));
        }
        memcpy(patch + 1, &rel, 4);
        if (!WriteCode(r->target, patch, kPatchSize, r->trampoline, nullptr)) return false;
    } else {
        if (!WriteCode(r->target, r->saved, r->savedLen)) return false;
    }
    r->enabled = enable;
    return true;
}

bool HookEngine::SetAllEnabled(bool enable) {
    std::lock_guard<std::mutex> lk(mutex_);
    bool ok = true;
    for (auto* r : records_) {
        if (r->enabled == enable) continue;
        if (enable) {
            uint8_t patch[8] = {};
            patch[0] = 0xE9;
            int32_t rel = (int32_t)(r->detour - (r->target + kPatchSize));
            if (!FitsRel32(r->target + kPatchSize, r->detour)) {
                EmitAbsJump(r->relay, r->detour);
                rel = (int32_t)(r->relay - (r->target + kPatchSize));
            }
            memcpy(patch + 1, &rel, 4);
            if (WriteCode(r->target, patch, kPatchSize, r->trampoline, nullptr)) r->enabled = true;
            else ok = false;
        } else {
            if (WriteCode(r->target, r->saved, r->savedLen)) r->enabled = false;
            else ok = false;
        }
    }
    return ok;
}

void HookEngine::Shutdown() {
    std::lock_guard<std::mutex> lk(mutex_);
    for (auto* r : records_) {
        if (r->enabled) {
            WriteCode(r->target, r->saved, r->savedLen);
            r->enabled = false;
        }
        if (r->page) VirtualFree(r->page, 0, MEM_RELEASE);
        delete r;
    }
    records_.clear();
}
