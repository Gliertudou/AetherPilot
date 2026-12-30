#include "classifier.h"
#include "config.h"
#include "item_db.h"
#include <windows.h>
#include <cstring>
#include <cstdint>
#include <unordered_map>

// ============================================================================
// classifier.cpp
// ============================================================================

// ---------------------------------------------------------------------------
// 内置物品库：懒构建的 hash 表（原版用 FNV-1a 64 的 open-addressing map；这里用标准容器，语义一致）
// 构建顺序即优先级：先插入者生效（重复名忽略）
// ---------------------------------------------------------------------------
int StaticClassify(const char* name) {
    static const std::unordered_map<std::string, int> kMap = [] {
        std::unordered_map<std::string, int> m;
        m.reserve(2048);
        auto add = [&m](const char* const* arr, size_t n, int cat) {
            for (size_t i = 0; i < n; ++i) {
                if (arr[i] && arr[i][0]) m.emplace(arr[i], cat);
            }
        };
        add(itemdb::kDrops1Star,  sizeof(itemdb::kDrops1Star)  / sizeof(const char*), 0);
        add(itemdb::kDrops2Star,  sizeof(itemdb::kDrops2Star)  / sizeof(const char*), 1);
        add(itemdb::kDrops3Star,  sizeof(itemdb::kDrops3Star)  / sizeof(const char*), 2);
        add(itemdb::kDrops4Star,  sizeof(itemdb::kDrops4Star)  / sizeof(const char*), 3);
        add(itemdb::kRelicNames,  sizeof(itemdb::kRelicNames)  / sizeof(const char*), 4);
        add(itemdb::kGatherNames, sizeof(itemdb::kGatherNames) / sizeof(const char*), 5);
        return m;
    }();

    if (!name) return -1;
    auto it = kMap.find(name);
    return it == kMap.end() ? -1 : it->second;
}

// ---------------------------------------------------------------------------
// 指针可读性检查（原 0x1800019b0）
// ---------------------------------------------------------------------------
bool IsReadableMemory(const void* p) {
    uintptr_t v = (uintptr_t)p;
    if ((uint64_t)(v - 0x10000) >= 0x7fffffff0000ULL) return false;
    MEMORY_BASIC_INFORMATION mbi{};
    if (VirtualQuery(p, &mbi, sizeof(mbi)) == 0) return false;
    if (mbi.State != MEM_COMMIT) return false;
    if (mbi.Protect & (PAGE_NOACCESS | PAGE_GUARD)) return false;
    return true;
}

// ---------------------------------------------------------------------------
// 从游戏物品对象提取显示名（原 0x180001fc0）
//
// 游戏内的“字符串对象”布局（从反编译可见）：长度(int) 在 +0x10，宽字符内容在 +0x14。
// pass0：读 obj+0x38 指向的主名称，UTF-8 转换后写入 out。
// pass1：若 out 仍为空，则依次看 obj+0x00..0x58 的 12 个字段，
//        取第一个“能转成 UTF-8、不以 UI_ 开头、且含有 >0x7F 字节（即中文）”的名字。
// ---------------------------------------------------------------------------
namespace {

void CopyToOut(char out[192], const char* src) {
    // 原版 strcpy_s(out, 0xc0, src)：最多 191 字节 + '\0'
    size_t len = strnlen(src, 191);
    memcpy(out, src, len);
    out[len] = '\0';
}

// 把一个宽字符串对象转成 UTF-8；成功返回 true 并输出到 mbuf（零结尾）
bool ConvertWideStringObj(const void* field, char mbuf[128], int* outLen) {
    if (!IsReadableMemory(field)) return false;
    int len = *(const int*)((const char*)field + 0x10);
    if ((uint32_t)(len - 1) >= 0x20) return false;    // 只接受 1..32 个宽字符

    wchar_t wbuf[40] = {};
    memcpy(wbuf, (const char*)field + 0x14, (size_t)len * sizeof(wchar_t));
    wbuf[len] = 0;

    memset(mbuf, 0, 128);
    int n = WideCharToMultiByte(CP_UTF8, 0, wbuf, len, mbuf, 0x7f, nullptr, nullptr);
    if (n < 1) return false;
    mbuf[n] = '\0';
    *outLen = n;
    return true;
}

} // namespace

void GetItemDisplayName(const void* obj, char out[192]) {
    out[0] = '\0';
    if (!obj) return;

    // ---- pass 0：主名称字段 obj+0x38 ----
    {
        char mbuf[128];
        int n = 0;
        const void* field = *(const void* const*)((const char*)obj + 0x38);
        if (ConvertWideStringObj(field, mbuf, &n)) {
            CopyToOut(out, mbuf);
        }
    }
    if (out[0] != '\0') return;

    // ---- pass 1：兜底扫描 obj+0x00 ~ obj+0x58，找第一个中文名字 ----
    for (int off = 0; off < 0x60; off += 8) {
        char mbuf[128];
        int n = 0;
        const void* field = *(const void* const*)((const char*)obj + off);
        if (!ConvertWideStringObj(field, mbuf, &n)) continue;

        if (mbuf[0] == 'U' && mbuf[1] == 'I' && mbuf[2] == '_') continue;   // 跳过 UI_ 开头的内部名

        for (int i = 0; i < n; ++i) {
            if ((unsigned char)mbuf[i] > 0x7f) {
                if (out[0] == '\0') CopyToOut(out, mbuf);
                break;   // 这个字段只看第一个高字节，然后继续下一个字段
            }
        }
    }
}

// ---------------------------------------------------------------------------
// 拾取分类（原 0x180001a40）
// ---------------------------------------------------------------------------
namespace {

// 前缀匹配：name 以 entry 开头，并且紧跟的字符是 '\0' 或 '-'（例如 "禽肉" 匹配 "禽肉-xxx"，但不匹配 "禽肉卷"）
bool PrefixMatch(const char* name, const char* entry) {
    if (!entry || !entry[0]) return false;
    size_t n = strlen(entry);
    if (strncmp(name, entry, n) != 0) return false;
    char c = name[n];
    return c == '\0' || c == '-';
}

const itemdb::OverrideEntry* FindOverride(const char* entry) {
    for (const auto& e : itemdb::kOverrideTable) {
        if (strcmp(e.name, entry) == 0) return &e;
    }
    return nullptr;
}

bool MatchAnyPrefix(const char* name, const std::vector<std::string>& list) {
    for (const auto& s : list) {
        if (PrefixMatch(name, s.c_str())) return true;
    }
    return false;
}

} // namespace

int ClassifyForPickup(const char* name) {
    std::lock_guard<std::mutex> lk(g_configMutex);

    // ---- 1) 黑名单（前缀匹配），带“掉落物 → 来源名”覆盖表 ----
    for (const auto& b : g_config.blacklist) {
        if (b.empty()) continue;
        if (PrefixMatch(name, b.c_str())) return kPickupNone;

        // 如果黑名单项本身是“鳗肉 / 螃蟹 …”这类掉落物名，
        // 那么对应的怪物名（流沙鳗鳗 / 太阳蟹 …）也一并拉黑
        if (const itemdb::OverrideEntry* ov = FindOverride(b.c_str())) {
            for (size_t i = 0; i < ov->count; ++i) {
                if (PrefixMatch(name, ov->prefixes[i])) return kPickupNone;
            }
        }
    }

    // ---- 2) 黑名单模式：内置清单按子串（strstr）匹配 ----
    if (!g_config.optWhitelist) {
        if (g_config.optGathers) {
            for (const auto& s : g_config.gathers)
                if (!s.empty() && strstr(name, s.c_str())) return kPickupGather;
        }
        if (g_config.optRelics) {
            for (const auto& s : g_config.relics)
                if (!s.empty() && strstr(name, s.c_str())) return kPickupRelic;
        }
        if (g_config.optDrops1 || g_config.optDrops2 || g_config.optDrops3 || g_config.optDrops4) {
            for (const auto& s : g_config.drops)
                if (!s.empty() && strstr(name, s.c_str())) return kPickupDrop;
        }
        return kPickupNone;
    }

    // ---- 3) 白名单模式：各分类开关开启时做前缀匹配 ----
    if (g_config.optDrops1 && MatchAnyPrefix(name, g_config.wlStars[0])) return kPickupDrop;
    if (g_config.optDrops2 && MatchAnyPrefix(name, g_config.wlStars[1])) return kPickupDrop;
    if (g_config.optDrops3 && MatchAnyPrefix(name, g_config.wlStars[2])) return kPickupDrop;
    if (g_config.optDrops4 && MatchAnyPrefix(name, g_config.wlStars[3])) return kPickupDrop;
    if (g_config.optRelics && MatchAnyPrefix(name, g_config.wlRelics))  return kPickupRelic;
    if (g_config.optGathers && MatchAnyPrefix(name, g_config.wlGathers)) return kPickupGather;

    return kPickupNone;
}
