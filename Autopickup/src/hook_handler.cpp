#include "hook_handler.h"
#include "globals.h"
#include "config.h"
#include "classifier.h"
#include "blacklist_file.h"
#include <cstring>
#include <vector>
#include <mutex>

// ============================================================================
// hook_handler.cpp —— 拾取决策 + 64 槽计数表 + 每秒定时线程
// ============================================================================

namespace {

using DisplayFn  = __int64 (__fastcall*)(void* self, void* item, void* arg3);
using PickupFn   = void (__fastcall*)(void* self);
using CountFn    = int  (__fastcall*)();

constexpr int      kSlotCount         = 64;
constexpr int      kPickupLimitPerSec = 5;        // 同一掉落物每秒最多拾取 5 次
constexpr uint32_t kCooldownMs        = 300000;   // 达到上限后冷却 5 分钟，并拉黑该物品

ItemSlot  g_slots[kSlotCount] = {};   // 原 0x180052c30，步长 0x6c，共 64 个
std::mutex g_slotMutex;               // 原 0x180041e30

// 线程局部重入保护（原 TLS index 偏移 +8）：钩子里再触发钩子时直接放行原函数
thread_local uint32_t t_inHookDisplay = 0;

} // namespace

// ---------------------------------------------------------------------------
// 钩子 2 / 3 的 detour：原版就是一条 `ret`（把该游戏函数抹成空函数）
// ---------------------------------------------------------------------------
void __cdecl NullGameFunc() {
    // 故意留空：编译器会生成一条 ret
}

// ---------------------------------------------------------------------------
// 直接触发一次对 item 的拾取（原 0x180002a70）
//
// 先确认 self->[0x78] 是一个对齐的堆指针，再取“当前可拾取数量” n，
// 临时把 self->[0xcc] 改成 n-1 后调用游戏的拾取函数，最后还原 self->[0xcc]。
// ---------------------------------------------------------------------------
void TriggerPickup(void* self, void* item) {
    (void)item;
    if (!self) return;

    void* v = *(void**)((char*)self + 0x78);
    uint64_t uv = (uint64_t)(uintptr_t)v;
    if ((uint64_t)(uv - 0x10001) >= 0x7ffffffefffeULL) return;   // 0 或明显非法
    if ((uv & 7) != 0) return;

    if (!g_pickupTarget || !g_queryCountTarget) return;

    int n = ((CountFn)g_queryCountTarget)();
    if (n <= 0) return;

    int saved = *(int*)((char*)self + 0xcc);
    *(int*)((char*)self + 0xcc) = n - 1;
    ((PickupFn)g_pickupTarget)(self);
    *(int*)((char*)self + 0xcc) = saved;
}

// ---------------------------------------------------------------------------
// 显示钩子 detour（原 0x180002b50）—— 整个插件的核心：每次游戏要显示一个掉落物/提示时进来
// ---------------------------------------------------------------------------
__int64 __fastcall HookDisplay(void* self, void* item, void* arg3) {
    DisplayFn orig = (DisplayFn)g_origHookDisplay;

    // 重入 / 空参数 → 直接走原函数
    if (t_inHookDisplay != 0 || self == nullptr || item == nullptr) {
        return orig(self, item, arg3);
    }
    t_inHookDisplay = 1;

    // 1) 取物品名并分类（分类前先拿到名字）
    char name[192];
    memset(name, 0, sizeof(name));
    GetItemDisplayName(item, name);
    int cls = ClassifyForPickup(name);

    // 2) 先调用原显示函数，保证游戏 UI 正常
    __int64 ret = orig(self, item, arg3);

    if (cls != kPickupNone) {
        bool enableAll;
        {
            std::lock_guard<std::mutex> lk(g_configMutex);
            enableAll = g_config.optEnableAll;
        }

        if (enableAll) {
            // ---- 圣遗物 / 采集物 / 名字为空：直接拾取，不计流控 ----
            if (cls == kPickupRelic || cls == kPickupGather || name[0] == '\0') {
                TriggerPickup(self, item);
                t_inHookDisplay = 0;
                return ret;
            }

            // ---- 掉落物：带 5 次/秒 的流控 + 300 秒冷却 + 自动拉黑 ----
            uint32_t now = GetTickCount();
            uint32_t nowSec = now / 1000;

            std::unique_lock<std::mutex> lk(g_slotMutex);

            ItemSlot* found = nullptr;        // 同名槽
            ItemSlot* firstEmpty = nullptr;   // 第一个空槽（若有）

            for (int i = 0; i < kSlotCount; ++i) {
                ItemSlot& s = g_slots[i];
                if (s.name[0] == '\0') {
                    if (!firstEmpty) firstEmpty = &s;
                    continue;
                }
                if (strcmp(s.name, name) == 0) {
                    found = &s;
                    break;
                }
            }

            if (!found && !firstEmpty) {
                // 64 个槽全满且没有同名项 → 直接拾取（不流控）
                lk.unlock();
                TriggerPickup(self, item);
                t_inHookDisplay = 0;
                return ret;
            }

            if (!found) {
                found = firstEmpty;
                strcpy_s(found->name, sizeof(found->name), name);
                found->count = 0;
                found->lastSecond = nowSec;
                found->dueTick = 0;
            }

            // 冷却到期（或从未冷却）
            if (found->dueTick == 0 || (int)(found->dueTick - now) < 1) {
                if (found->lastSecond != nowSec) {
                    found->lastSecond = nowSec;
                    found->count = 0;
                }
                int c = found->count;
                found->count = c + 1;
                if (c + 1 < kPickupLimitPerSec) {
                    lk.unlock();
                    TriggerPickup(self, item);
                    t_inHookDisplay = 0;
                    return ret;
                }
                // 达到上限：进入 300 秒冷却，并把名字写入黑名单文件
                found->dueTick = now + kCooldownMs;
                lk.unlock();
                AppendCandidateNameToBlackList(name);
            }
            // 否则：冷却中 → 本次不拾取
        }
    }

    t_inHookDisplay = 0;
    return ret;
}

// ---------------------------------------------------------------------------
// 每秒定时线程（原 0x1800053f0）
//   Sleep(1000) → 扫描 64 个槽，把“冷却已到期”的槽收走并清空 →
//   对这些名字从 .black 里删掉 → ReloadConfig()
// ---------------------------------------------------------------------------
DWORD WINAPI TickThread(LPVOID param) {
    (void)param;
    for (;;) {
        if (g_exiting) return 0;
        Sleep(1000);
        uint32_t now = GetTickCount();

        std::vector<std::string> expired;
        {
            std::lock_guard<std::mutex> lk(g_slotMutex);
            for (int i = 0; i < kSlotCount; ++i) {
                ItemSlot& s = g_slots[i];
                if (s.name[0] != '\0' && s.dueTick != 0 && (int)(s.dueTick - now) < 1) {
                    expired.emplace_back(s.name);
                    memset(&s, 0, sizeof(s));
                }
            }
        }

        for (const auto& nm : expired) {
            RemoveNameFromBlackList(nm);
        }
        ReloadConfig();
    }
}
