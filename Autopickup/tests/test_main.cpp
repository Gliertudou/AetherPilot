// ============================================================================
// test_main.cpp —— 重建工程的离线验证程序（不依赖游戏）
//   1) LDE：对原 DLL 622 个函数入口共 3064 条指令，与 capstone 长度逐一比对
//   2) Inline Hook 引擎：RIP 相对指令重定位 + 挂钩/摘钩/原函数回调
//   3) 配置/分类/黑名单文件：默认模板、黑名单、白名单、override 展开、.black 增删
// ============================================================================
#include <windows.h>
#include <cstdio>
#include <cstring>
#include <string>
#include <vector>
#include <direct.h>

#include "../src/x64_lde.h"
#include "../src/hook_engine.h"
#include "../src/config.h"
#include "../src/classifier.h"
#include "../src/blacklist_file.h"
#include "../src/globals.h"
#include "../src/hook_handler.h"

#include "lde_cases.inc"

static int g_fail = 0;
static int g_pass = 0;

#define CHECK(cond, ...)                                   \
    do {                                                   \
        if (cond) { ++g_pass; }                            \
        else { ++g_fail; printf("  [FAIL] " __VA_ARGS__);  \
               printf("  (line %d)\n", __LINE__); }        \
    } while (0)

// ---------------------------------------------------------------------------
// 1) LDE
// ---------------------------------------------------------------------------
static void TestLde() {
    printf("[1] LDE vs capstone: %d instructions\n", (int)(sizeof(kLdeCases) / sizeof(kLdeCases[0])));
    int bad = 0;
    for (const auto& c : kLdeCases) {
        X64Insn in{};
        bool ok = DecodeX64Insn(c.bytes, in);
        if (!ok || in.len != c.expected) {
            if (bad < 20) {
                printf("  mismatch mnem=%-8s expected=%d got=%d(bytes", c.mnem, c.expected, ok ? in.len : -1);
                for (int i = 0; i < c.len; ++i) printf(" %02x", c.bytes[i]);
                printf(")\n");
            }
            ++bad;
        }
    }
    printf("  mismatches: %d\n", bad);
    CHECK(bad == 0, "LDE length mismatches: %d", bad);
}

// ---------------------------------------------------------------------------
// 2) Inline Hook 引擎
// ---------------------------------------------------------------------------
static int (*g_trampTarget)(int, int) = nullptr;
static volatile int g_detourHits = 0;

static int __fastcall TargetDetour(int a, int b) {
    ++g_detourHits;
    return g_trampTarget(a, b) + 1000;
}

static void TestHookEngine() {
    printf("[2] Inline hook engine\n");
    HookEngine& he = HookEngine::Instance();

    // 手工构造一个目标函数（含 RIP 相对寻址）：
    //   mov eax, [rip+disp]   ; 从 +0x40 处读 4 字节整数 (100)
    //   add eax, ecx          ; + a
    //   add eax, edx          ; + b
    //   ret
    uint8_t* page = (uint8_t*)VirtualAlloc(nullptr, 0x1000, MEM_RESERVE | MEM_COMMIT, PAGE_EXECUTE_READWRITE);
    CHECK(page != nullptr, "VirtualAlloc failed");
    if (!page) return;

    uint8_t code[] = {
        0x8B, 0x05, 0x3A, 0x00, 0x00, 0x00,   // mov eax, [rip+0x3a]  (next=+6, data@+0x40)
        0x01, 0xC8,                           // add eax, ecx
        0x01, 0xD0,                           // add eax, edx
        0xC3                                  // ret
    };
    memcpy(page, code, sizeof(code));
    int* slot = (int*)(page + 0x40);
    *slot = 100;

    typedef int (__fastcall *TargetFn)(int, int);
    TargetFn target = (TargetFn)page;

    int r0 = target(1, 2);
    CHECK(r0 == 103, "original target(1,2)=%d, want 103", r0);

    bool installed = he.Install((void*)page, (void*)&TargetDetour, (void**)&g_trampTarget);
    CHECK(installed, "Install failed");

    g_detourHits = 0;
    int r1 = target(1, 2);
    CHECK(r1 == 1103, "hooked target(1,2)=%d, want 1103", r1);
    CHECK(g_detourHits == 1, "detour hits=%d, want 1", (int)g_detourHits);

    bool dis = he.SetEnabled((void*)page, false);
    CHECK(dis, "SetEnabled(false) failed");
    int r2 = target(5, 6);
    CHECK(r2 == 111, "disabled target(5,6)=%d, want 111", r2);
    CHECK(g_detourHits == 1, "detour should not be hit while disabled (hits=%d)", (int)g_detourHits);

    bool en = he.SetEnabled((void*)page, true);
    CHECK(en, "SetEnabled(true) failed");
    int r3 = target(10, 20);
    CHECK(r3 == 1130, "re-enabled target(10,20)=%d, want 1130", r3);
    CHECK(g_detourHits == 2, "detour hits=%d, want 2", (int)g_detourHits);

    // 修改数据槽：trampoline 里的 RIP 相对寻址必须指向同一个槽
    *slot = 500;
    int r4 = target(1, 1);
    CHECK(r4 == 1502, "after slot change target(1,1)=%d, want 1502", r4);
    *slot = 100;

    CHECK(he.SetAllEnabled(false), "SetAllEnabled(false) failed");
    int r5 = target(1, 2);
    CHECK(r5 == 103, "after SetAllEnabled(false) target(1,2)=%d, want 103", r5);

    he.Shutdown();
    VirtualFree(page, 0, MEM_RELEASE);

    // 重复安装 / 安装后再安装应失败
    printf("  hook engine tests done\n");
}

// ---------------------------------------------------------------------------
// 2b) NullGameFunc 应当编译成一条 ret（原版 0x180002b40 就是 c2 00 00 / ret）
// ---------------------------------------------------------------------------
static void TestNullGameFunc() {
    printf("[2b] NullGameFunc code bytes\n");
    const uint8_t* p = (const uint8_t*)&NullGameFunc;
    printf("  bytes: %02x %02x %02x %02x\n", p[0], p[1], p[2], p[3]);
    CHECK(p[0] == 0xC3 || (p[0] == 0xC2 && p[1] == 0x00 && p[2] == 0x00), "NullGameFunc should be a bare ret, got %02x", p[0]);
    // 真的调用一下不应崩溃
    ((void(__cdecl*)())&NullGameFunc)();
    ++g_pass;
}

// ---------------------------------------------------------------------------
// 3) 配置 / 分类 / 文件
// ---------------------------------------------------------------------------
static void WriteFileA(const std::wstring& path, const std::string& data) {
    HANDLE h = CreateFileW(path.c_str(), GENERIC_WRITE, 0, nullptr, CREATE_ALWAYS, FILE_ATTRIBUTE_NORMAL, nullptr);
    if (h == INVALID_HANDLE_VALUE) return;
    DWORD w = 0;
    WriteFile(h, data.data(), (DWORD)data.size(), &w, nullptr);
    CloseHandle(h);
}

static std::string ReadFileA(const std::wstring& path) {
    HANDLE h = CreateFileW(path.c_str(), GENERIC_READ, FILE_SHARE_READ | FILE_SHARE_WRITE, nullptr, OPEN_EXISTING,
                           FILE_ATTRIBUTE_NORMAL, nullptr);
    if (h == INVALID_HANDLE_VALUE) return "";
    char buf[65536];
    DWORD got = 0;
    ReadFile(h, buf, sizeof(buf), &got, nullptr);
    CloseHandle(h);
    return std::string(buf, got);
}

static std::wstring g_tmpDir;

static void TestConfigAndClassifier() {
    printf("[3] config / classifier / blacklist file\n");

    g_configPath = g_tmpDir + L"\\config.ini";
    g_blackPath = g_tmpDir + L"\\Autopickup.black";
    DeleteFileW(g_configPath.c_str());
    DeleteFileW(g_blackPath.c_str());

    // --- 默认模板写出：必须 1426 字节且能回读 ---
    EnsureConfigFileExists();
    std::string tpl = ReadFileA(g_configPath);
    CHECK(tpl.size() == 1426, "default config size=%d, want 1426", (int)tpl.size());
    CHECK(tpl.find("[Option_1]") != std::string::npos, "template missing [Option_1]");

    // --- 默认配置：全开、黑名单为空、四个星级 + 圣遗物 + 采集都加载 ---
    ReloadConfig();
    CHECK(g_config.optEnableAll, "default optEnableAll should be true");
    CHECK(g_config.optDrops1 && g_config.optDrops2 && g_config.optDrops3 && g_config.optDrops4,
          "default drop options should be true");
    CHECK(g_config.optRelics && g_config.optGathers, "default relic/gather options should be true");
    CHECK(!g_config.optWhitelist, "default whitelist should be false");
    CHECK(g_config.blacklist.empty(), "default blacklist should be empty (size=%d)", (int)g_config.blacklist.size());
    CHECK(g_config.drops.size() == 19 + 53 + 56 + 34, "drops size=%d want 162", (int)g_config.drops.size());
    CHECK(g_config.relics.size() == 299, "relics size=%d want 299", (int)g_config.relics.size());
    CHECK(g_config.gathers.size() == 1276, "gathers size=%d want 1276", (int)g_config.gathers.size());

    // --- 静态分类 ---
    CHECK(StaticClassify("嵌合种") == 0, "嵌合种 should be 1-star(0) got %d", StaticClassify("嵌合种"));
    CHECK(StaticClassify("史莱姆凝液") == 0, "史莱姆凝液 should be 1-star");
    CHECK(StaticClassify("幽雾化形") == 1, "幽雾化形 should be 2-star got %d", StaticClassify("幽雾化形"));
    CHECK(StaticClassify("禽肉") == 5, "禽肉 should be gather(5) got %d", StaticClassify("禽肉"));
    CHECK(StaticClassify("沉玉仙茗") == 5, "BetterGI new item 沉玉仙茗 should be gather(5) got %d", StaticClassify("沉玉仙茗"));
    CHECK(StaticClassify("不存在的名字") == -1, "unknown should be -1 got %d", StaticClassify("不存在的名字"));

    // --- 黑名单模式分类 ---
    CHECK(ClassifyForPickup("史莱姆凝液") == 1, "史莱姆凝液 -> drop(1) got %d", ClassifyForPickup("史莱姆凝液"));
    CHECK(ClassifyForPickup("禽肉") == 3, "禽肉 -> gather(3) got %d", ClassifyForPickup("禽肉"));
    CHECK(ClassifyForPickup("沉玉仙茗") == 3, "BetterGI new item 沉玉仙茗 -> gather(3) got %d", ClassifyForPickup("沉玉仙茗"));
    CHECK(ClassifyForPickup("完全未知") == 0, "未知 -> 0 got %d", ClassifyForPickup("完全未知"));
    // BetterGI 默认黑名单精确排除交互文本，避免内置采集表子串误判
    CHECK(ClassifyForPickup("观察甜甜花") == 0, "观察甜甜花 should be blocked by BetterGI default blacklist got %d", ClassifyForPickup("观察甜甜花"));
    CHECK(ClassifyForPickup("「风车菊」") == 0, "「风车菊」 should be blocked by BetterGI default blacklist got %d", ClassifyForPickup("「风车菊」"));
    CHECK(ClassifyForPickup("风车菊") == 3, "风车菊 itself should still be picked got %d", ClassifyForPickup("风车菊"));

    // --- 黑名单前缀匹配 + '-' 边界 ---
    std::string cfg = tpl;
    // PresetNames1 换成 "禽肉 史莱姆凝液"
    {
        size_t p = cfg.find("\r\nPresetNames1 =") + 2;
        size_t e = cfg.find("\r\n", p);
        cfg.replace(p, e - p, std::string("PresetNames1 = ") + "禽肉 史莱姆凝液");
        // Option_7 保持 1
    }
    WriteFileA(g_configPath, cfg);
    ReloadConfig();
    CHECK(g_config.blacklist.size() == 2, "blacklist size=%d want 2", (int)g_config.blacklist.size());
    CHECK(ClassifyForPickup("禽肉") == 0, "禽肉 blacklisted -> 0 got %d", ClassifyForPickup("禽肉"));
    CHECK(ClassifyForPickup("禽肉-测试") == 0, "禽肉-测试 prefix blacklisted -> 0 got %d", ClassifyForPickup("禽肉-测试"));
    // 边界规则：黑名单 "禽肉" 不拦 "禽肉卷"（后面不是 '-' 或结束），但它含子串 "禽肉"，仍会被采集表命中为 3
    CHECK(ClassifyForPickup("禽肉卷") == 3, "禽肉卷 -> substring gather(3) got %d", ClassifyForPickup("禽肉卷"));
    CHECK(ClassifyForPickup("史莱姆凝液") == 0, "史莱姆凝液 blacklisted -> 0 got %d", ClassifyForPickup("史莱姆凝液"));

    // --- override：黑名单写"鳗肉" → 怪物名"流沙鳗鳗"也应被拉黑 ---
    {
        std::string cfg2 = cfg;
        size_t p = cfg2.find("\r\nPresetNames1 =") + 2;
        size_t e = cfg2.find("\r\n", p);
        cfg2.replace(p, e - p, "PresetNames1 = 鳗肉");
        WriteFileA(g_configPath, cfg2);
        ReloadConfig();
        CHECK(ClassifyForPickup("鳗肉") == 0, "鳗肉 blacklisted got %d", ClassifyForPickup("鳗肉"));
        CHECK(ClassifyForPickup("流沙鳗鳗") == 0, "流沙鳗鳗 via override should be 0 got %d", ClassifyForPickup("流沙鳗鳗"));
        CHECK(ClassifyForPickup("深海鳗鳗") == 0, "深海鳗鳗 via override should be 0 got %d", ClassifyForPickup("深海鳗鳗"));
        // 未拉黑时：流沙鳗鳗属于 gathers（怪物名）→ 3
        std::string cfg3 = cfg;
        p = cfg3.find("\r\nPresetNames1 =") + 2;
        e = cfg3.find("\r\n", p);
        cfg3.replace(p, e - p, "PresetNames1 =");
        WriteFileA(g_configPath, cfg3);
        ReloadConfig();
        CHECK(ClassifyForPickup("流沙鳗鳗") == 3, "流沙鳗鳗 default -> 3 got %d", ClassifyForPickup("流沙鳗鳗"));
    }

    // --- .black 文件：非圣遗物/采集的行追加到黑名单；圣遗物/采集物行忽略 ---
    WriteFileA(g_blackPath, "\xEF\xBB\xBF" "  未知怪A  \r\n" "; comment\r\n# comment2\r\n史莱姆凝液\r\n");
    ReloadConfig();
    {
        bool hasA = false, hasSlime = false;
        for (const auto& b : g_config.blacklist) {
            if (b == "未知怪A") hasA = true;
            if (b == "史莱姆凝液") hasSlime = true;
        }
        CHECK(hasA, ".black line '未知怪A' should be in blacklist");
        CHECK(hasSlime, ".black line '史莱姆凝液' should be in blacklist (static class 0)");
        CHECK(g_config.blacklist.size() == 2, "blacklist size=%d want 2", (int)g_config.blacklist.size());
        CHECK(ClassifyForPickup("未知怪A") == 0, "未知怪A -> 0");
    }

    // --- AppendCandidateNameToBlackList / RemoveNameFromBlackList ---
    AppendCandidateNameToBlackList("测试候选");
    AppendCandidateNameToBlackList("测试候选");   // 重复写应被跳过
    std::string black = ReadFileA(g_blackPath);
    {
        int cnt = 0;
        size_t pos = 0;
        while ((pos = black.find("测试候选", pos)) != std::string::npos) { ++cnt; ++pos; }
        CHECK(cnt == 1, "candidate appended %d times, want 1", cnt);
        CHECK(black.find("测试候选\r\n") != std::string::npos, "candidate should end with CRLF");
    }
    RemoveNameFromBlackList("测试候选");
    black = ReadFileA(g_blackPath);
    CHECK(black.find("测试候选") == std::string::npos, "candidate should be removed from .black");
    CHECK(black.find("未知怪A\r\n") != std::string::npos, "other lines should be kept");
    CHECK(black.find("; comment") == std::string::npos && black.find("# comment2") == std::string::npos,
          "comment lines should not be written back");

    // --- 白名单模式 ---
    DeleteFileW(g_blackPath.c_str());
    {
        std::string c = tpl;
        size_t p = c.find("[Option_9]");
        size_t v = c.find("Value =", p);
        size_t ve = c.find("\r\n", v);
        c.replace(v, ve - v, "Value = 1");
        p = c.find("\r\nWhiteNames =") + 2;
        ve = c.find("\r\n", p);
        c.replace(p, ve - p, "WhiteNames = 晶核, 禽肉\t禽肉");
        WriteFileA(g_configPath, c);
        ReloadConfig();
        CHECK(g_config.optWhitelist, "optWhitelist should be true");
        CHECK(g_config.hasCustomWhitelist, "hasCustomWhitelist should be true");
        CHECK(g_config.wlGathers.size() == 9 + 1, "wlGathers size=%d want 10 (9 prefixes of 晶核 + 禽肉)", (int)g_config.wlGathers.size());
        CHECK(g_config.wlRelics.empty() && g_config.wlStars[0].empty(), "wl relic/star should be empty");
        CHECK(ClassifyForPickup("风晶蝶") == 3, "风晶蝶 in whitelist -> 3 got %d", ClassifyForPickup("风晶蝶"));
        CHECK(ClassifyForPickup("禽肉") == 3, "禽肉 in whitelist -> 3 got %d", ClassifyForPickup("禽肉"));
        CHECK(ClassifyForPickup("甜甜花") == 0, "甜甜花 not in whitelist -> 0 got %d", ClassifyForPickup("甜甜花"));
        CHECK(ClassifyForPickup("晶核") == 0, "晶核 itself is not added (only prefixes) -> 0 got %d", ClassifyForPickup("晶核"));
    }

    // --- 白名单留空：自动使用内置 BetterGI 默认白名单 + 内置模糊白名单 ---
    {
        std::string c = tpl;
        size_t p = c.find("[Option_9]");
        size_t v = c.find("Value =", p);
        size_t ve = c.find("\r\n", v);
        c.replace(v, ve - v, "Value = 1");
        WriteFileA(g_configPath, c);
        ReloadConfig();
        CHECK(g_config.optWhitelist, "default whitelist mode should be true");
        CHECK(!g_config.hasCustomWhitelist, "hasCustomWhitelist should be false when WhiteNames is empty");
        CHECK(g_config.wlGathers.size() == 422, "built-in BetterGI whitelist should load (wlGathers=%d want 422)", (int)g_config.wlGathers.size());
        CHECK(ClassifyForPickup("禽肉") == 3, "built-in whitelist 禽肉 -> 3 got %d", ClassifyForPickup("禽肉"));
        CHECK(ClassifyForPickup("沉玉仙茗") == 3, "built-in whitelist 沉玉仙茗 -> 3 got %d", ClassifyForPickup("沉玉仙茗"));
        CHECK(ClassifyForPickup("星蕈") == 3, "built-in whitelist 星蕈 -> 3 got %d", ClassifyForPickup("星蕈"));
        CHECK(ClassifyForPickup("星天") == 3, "built-in fuzzy whitelist 星〇 -> 星蕈 -> 3 got %d", ClassifyForPickup("星天"));
        CHECK(ClassifyForPickup("完全未知") == 0, "built-in whitelist unknown -> 0 got %d", ClassifyForPickup("完全未知"));

        // 自定义模糊白名单 pattern=物品名
        p = c.find("\r\nWhiteNames =") + 2;
        ve = c.find("\r\n", p);
        c.replace(p, ve - p, "WhiteNames = 沉玉仙茗\r\nFuzzyWhiteNames = 沉玉仙〇=沉玉仙茗");
        WriteFileA(g_configPath, c);
        ReloadConfig();
        CHECK(g_config.fuzzyWhitelist.size() == 1, "custom fuzzy rule size=%d want 1", (int)g_config.fuzzyWhitelist.size());
        CHECK(ClassifyForPickup("沉玉仙某") == 3, "custom fuzzy rule 沉玉仙〇 -> 沉玉仙茗 -> 3 got %d", ClassifyForPickup("沉玉仙某"));
        CHECK(ClassifyForPickup("禽肉") == 0, "custom whitelist should not include default 禽肉 -> 0 got %d", ClassifyForPickup("禽肉"));
    }

    // --- 白名单 + 分类开关关闭：optGathers=false 时不再拾取 ---
    {
        std::string c = tpl;
        size_t p = c.find("[Option_9]");
        size_t v = c.find("Value =", p);
        size_t ve = c.find("\r\n", v);
        c.replace(v, ve - v, "Value = 1");
        p = c.find("[Option_8]");
        v = c.find("Value =", p);
        ve = c.find("\r\n", v);
        c.replace(v, ve - v, "Value = 0");
        p = c.find("\r\nWhiteNames =") + 2;
        ve = c.find("\r\n", p);
        c.replace(p, ve - p, "WhiteNames = 禽肉");
        WriteFileA(g_configPath, c);
        ReloadConfig();
        CHECK(!g_config.optGathers, "optGathers should be false");
        CHECK(ClassifyForPickup("禽肉") == 0, "禽肉 with optGathers=false -> 0 got %d", ClassifyForPickup("禽肉"));
    }

    // --- 总开关关闭：分类结果仍返回 1/2/3（总开关在 HookDisplay 中判断）---
    {
        std::string c = tpl;
        size_t p = c.find("[Option_1]");
        size_t v = c.find("Value =", p);
        size_t ve = c.find("\r\n", v);
        c.replace(v, ve - v, "Value = 0");
        WriteFileA(g_configPath, c);
        ReloadConfig();
        CHECK(!g_config.optEnableAll, "optEnableAll should be false");
        CHECK(ClassifyForPickup("史莱姆凝液") == 1, "classify still returns 1 when optEnableAll=false got %d", ClassifyForPickup("史莱姆凝液"));
    }

    // --- ParseBoolOption 语义 ---
    CHECK(ParseBoolOption("True", false) == true, "ParseBool(True)");
    CHECK(ParseBoolOption("1", false) == true, "ParseBool(1)");
    CHECK(ParseBoolOption("yes", false) == true, "ParseBool(yes)");
    CHECK(ParseBoolOption("0", true) == false, "ParseBool(0)");
    CHECK(ParseBoolOption("False", true) == false, "ParseBool(False)");
    CHECK(ParseBoolOption("No", true) == false, "ParseBool(No)");
    CHECK(ParseBoolOption("", true) == true, "ParseBool('') default true");
    CHECK(ParseBoolOption("", false) == false, "ParseBool('') default false");
    CHECK(ParseBoolOption("xyz", true) == true, "ParseBool(garbage) -> default");
    CHECK(ParseBoolOption("xyz1", false) == true, "ParseBool finds '1' later");

    // --- SplitNames ---
    {
        std::vector<std::string> out;
        SplitNames("  a, b;c|d\te\nf\r\ng  ; ;", out);
        CHECK(out.size() == 7, "SplitNames count=%d want 7", (int)out.size());
        CHECK(out.size() == 7 && out[0] == "a" && out[1] == "b" && out[2] == "c" && out[3] == "d" &&
              out[4] == "e" && out[5] == "f" && out[6] == "g", "SplitNames tokens mismatch");
    }

    // --- INI 解析细节：section 精确、键去尾空格、值去首空白、未找到返回默认 ---
    {
        WriteFileA(g_configPath,
                   "[General]\r\n"
                   "PresetNames1 = \r\n"
                   "[Option_7]\r\n"
                   "Value = 2\r\n"
                   "[Blacklist]\r\n"
                   "  PresetNames2  =  甲 乙 丙  \r\n"
                   "PresetNames1 = 不应读到\r\n"
                   "[Option_2]\r\n"
                   "Value = off\r\n");
        ReloadConfig();
        // presets 顺序 General -> Blacklist -> Option_8 -> Option_7 -> Option_9：General 空 → Blacklist 的 PresetNames2
        CHECK(g_config.blacklist.size() == 3 && g_config.blacklist[0] == "甲", "preset2 from Blacklist expected, got %d items",
              (int)g_config.blacklist.size());
        CHECK(!g_config.optDrops1, "Option_2='off' should be false got %d", (int)g_config.optDrops1);
        CHECK(g_config.optDrops2, "Option_3 missing -> default true got %d", (int)g_config.optDrops2);
    }

    // --- 启动器 SaveLists 兼容性：UTF-8 无 BOM、CRLF、[Option_9] 尾部名单，等待 mtime 变化后热重载 ---
    {
        DeleteFileW(g_blackPath.c_str());
        std::string out = tpl;
        auto setValue = [&](const char* section, const char* value) {
            size_t p = out.find(std::string("[") + section + "]");
            size_t v = out.find("Value =", p);
            size_t ve = out.find("\r\n", v);
            out.replace(v, ve - v, std::string("Value = ") + value);
        };
        auto setName = [&](const char* key, const char* value) {
            size_t p = out.find(std::string("\r\n") + key + " =") + 2;
            size_t e = out.find("\r\n", p);
            out.replace(p, e - p, std::string(key) + " = " + value);
        };
        setValue("Option_7", "2");
        setValue("Option_9", "0");
        setName("PresetNames1", "鳗肉 蜥蜴尾巴");
        setName("PresetNames2", "蒲公英籽 日落果");
        setName("PresetNames3", "薄荷 甜甜花");
        setName("WhiteNames", "史莱姆凝液 甜甜花");

        Sleep(1100);
        WriteFileA(g_configPath, out);
        ReloadConfig();
        CHECK(g_config.blacklist.size() == 2, "launcher SaveLists preset2 size=%d want 2", (int)g_config.blacklist.size());
        CHECK(g_config.blacklist.size() == 2 && g_config.blacklist[0] == "蒲公英籽" && g_config.blacklist[1] == "日落果",
              "launcher SaveLists UTF-8 preset2 names mismatch");
        CHECK(ClassifyForPickup("蒲公英籽") == 0, "蒲公英籽 blacklisted -> 0 got %d", ClassifyForPickup("蒲公英籽"));
        CHECK(ClassifyForPickup("流沙鳗鳗") == 3, "preset1 item should not block 流沙鳗鳗 when preset2 active got %d", ClassifyForPickup("流沙鳗鳗"));

        setValue("Option_7", "3");
        Sleep(1100);
        WriteFileA(g_configPath, out);
        ReloadConfig();
        CHECK(g_config.blacklist.size() == 2 && g_config.blacklist[0] == "薄荷" && g_config.blacklist[1] == "甜甜花",
              "launcher SaveLists preset3 mismatch (size=%d)", (int)g_config.blacklist.size());
        CHECK(ClassifyForPickup("薄荷") == 0, "薄荷 blacklisted -> 0 got %d", ClassifyForPickup("薄荷"));

        setValue("Option_9", "1");
        Sleep(1100);
        WriteFileA(g_configPath, out);
        ReloadConfig();
        CHECK(g_config.optWhitelist, "launcher SaveLists whitelist mode should be true");
        CHECK(ClassifyForPickup("甜甜花") == 3, "甜甜花 whitelisted gather -> 3 got %d", ClassifyForPickup("甜甜花"));
        CHECK(ClassifyForPickup("薄荷") == 0, "薄荷 not in whitelist -> 0 got %d", ClassifyForPickup("薄荷"));

        // 清空 Autopickup.black（启动器“清空临时黑名单”会截断文件）后 ReloadConfig 应立即丢弃临时项
        AppendCandidateNameToBlackList("临时块测试");
        ReloadConfig();
        bool hasTemp = false;
        for (const auto& b : g_config.blacklist) if (b == "临时块测试") hasTemp = true;
        CHECK(hasTemp, "temporary blacklist entry should be loaded from Autopickup.black");
        HANDLE h = CreateFileW(g_blackPath.c_str(), GENERIC_WRITE, 0, nullptr, CREATE_ALWAYS, FILE_ATTRIBUTE_NORMAL, nullptr);
        if (h != INVALID_HANDLE_VALUE) CloseHandle(h);
        ReloadConfig();
        hasTemp = false;
        for (const auto& b : g_config.blacklist) if (b == "临时块测试") hasTemp = true;
        CHECK(!hasTemp, "truncated Autopickup.black should drop temporary entries on reload");
    }
}

int wmain() {
    SetConsoleOutputCP(65001);
    g_tmpDir = L"build\\testtmp";
    _wmkdir(g_tmpDir.c_str());

    TestLde();
    TestHookEngine();
    TestNullGameFunc();
    TestConfigAndClassifier();

    printf("\n==== RESULT: pass=%d fail=%d ====\n", g_pass, g_fail);
    return g_fail == 0 ? 0 : 1;
}
