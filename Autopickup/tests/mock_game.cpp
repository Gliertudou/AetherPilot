// ============================================================================
// mock_game.cpp —— 端到端“模拟游戏”验证
//
// 思路：把重建出的 Autopickup.dll 当成真的外挂插件加载进一个小宿主进程。
//   - 宿主把自己的映像基址当作“游戏基址”，在 base+各个偏移处分配可执行内存并写入
//     桩函数（模拟游戏里的 拾取 / 查数量 / 显示 / 两个被打空的函数）；
//   - LoadLibrary 加载重建的 DLL → DllMain 自动起 InitThread → 装 3 个钩子；
//   - 构造一个假的“掉落物对象”（名字=史莱姆凝液），调用显示函数 →
//     验证 DLL 的显示钩子确实触发并调用了模拟的拾取函数；
//   - 连续调用 6 次：验证“每秒 5 次上限”与 .black 追加；
//   - FreeLibrary：验证钩子被卸掉（目标地址恢复原字节）。
// ============================================================================
#include <windows.h>
#include <cstdio>
#include <cstring>
#include <string>

static volatile LONG g_displayCalls = 0;   // 模拟的“显示函数”被调用次数（经 trampoline）
static volatile LONG g_pickupCalls  = 0;   // 模拟的“拾取函数”被调用次数
static volatile LONG g_countCalls   = 0;   // 模拟的“查数量函数”被调用次数

static int g_fail = 0, g_pass = 0;
#define CHECK(cond, ...)                                     \
    do {                                                     \
        if (cond) { ++g_pass; }                              \
        else { ++g_fail; printf("  [FAIL] " __VA_ARGS__);    \
               printf("  (line %d)\n", __LINE__); }          \
    } while (0)

static long __fastcall MockDisplay(void* self, void* item, void* arg3) {
    (void)self; (void)item; (void)arg3;
    InterlockedIncrement(&g_displayCalls);
    return 0x1234;
}
static long __fastcall MockPickup(void* self) {
    (void)self;
    InterlockedIncrement(&g_pickupCalls);
    return 1;
}
static int __fastcall MockCount(void) {
    InterlockedIncrement(&g_countCalls);
    return 3;
}

// 写一个 “mov rax, imm64; jmp rax” 桩，跳到给定 C 函数
static void WriteJmpStub(uint8_t* p, void* target) {
    p[0] = 0x48; p[1] = 0xB8;
    uint64_t a = (uint64_t)(uintptr_t)target;
    memcpy(p + 2, &a, 8);
    p[10] = 0xFF; p[11] = 0xE0;
    FlushInstructionCache(GetCurrentProcess(), p, 12);
}

static uint8_t* MapAt(uintptr_t addr) {
    uintptr_t base = addr & ~(uintptr_t)0xFFFF;
    uint8_t* region = (uint8_t*)VirtualAlloc((void*)base, 0x10000, MEM_COMMIT | MEM_RESERVE, PAGE_EXECUTE_READWRITE);
    // VirtualAlloc 返回 64K 对齐的区域首地址，需要加上偏移才是 base+off 处的桩函数
    return region ? region + (addr & 0xFFFF) : nullptr;
}

struct FakeStr { unsigned char pad[0x10]; int len; wchar_t chars[32]; };

int wmain() {
    SetConsoleOutputCP(65001);
    HMODULE self = GetModuleHandleW(nullptr);
    uintptr_t base = (uintptr_t)self;
    printf("host base = %p\n", (void*)base);

    // 与 game_offsets.h 一致
    uint8_t* pDisplay = MapAt(base + 0xe4dea10);
    uint8_t* pPickup  = MapAt(base + 0xe4e5f90);
    uint8_t* pCount   = MapAt(base + 0xb2b9bc0);
    uint8_t* pNeuterA = MapAt(base + 0xf7c7780);
    uint8_t* pNeuterB = MapAt(base + 0xf7d0c50);
    // 偏移处必须在刚分配的区域里
    CHECK(pDisplay && pPickup && pCount && pNeuterA && pNeuterB, "VirtualAlloc at fake game offsets failed");
    if (!(pDisplay && pPickup && pCount && pNeuterA && pNeuterB)) return 2;

    WriteJmpStub(pDisplay, (void*)&MockDisplay);
    WriteJmpStub(pPickup, (void*)&MockPickup);
    WriteJmpStub(pCount, (void*)&MockCount);
    // 两个“被打空”的函数：开头必须是 48 83 EC 28（sub rsp,28h），返回 0x77
    uint8_t neuterCode[] = { 0x48, 0x83, 0xEC, 0x28, 0xB8, 0x77, 0x00, 0x00, 0x00, 0x48, 0x83, 0xC4, 0x28, 0xC3 };
    memcpy(pNeuterA, neuterCode, sizeof(neuterCode));
    memcpy(pNeuterB, neuterCode, sizeof(neuterCode));
    FlushInstructionCache(GetCurrentProcess(), pNeuterA, sizeof(neuterCode));
    FlushInstructionCache(GetCurrentProcess(), pNeuterB, sizeof(neuterCode));

    typedef long (__fastcall *DisplayFn)(void*, void*, void*);
    DisplayFn fnDisplay = (DisplayFn)pDisplay;
    typedef int (__cdecl *SimpleFn)();
    SimpleFn fnNeuterA = (SimpleFn)pNeuterA;
    SimpleFn fnNeuterB = (SimpleFn)pNeuterB;

    CHECK(fnDisplay(nullptr, nullptr, nullptr) == 0x1234 && g_displayCalls == 1, "pre-load display stub");
    CHECK(fnNeuterA() == 0x77 && fnNeuterB() == 0x77, "pre-load neuter stubs should return 0x77");

    // 清理 DLL 同目录可能残留的旧配置，让 DLL 自己生成默认模板
    DeleteFileW(L"build\\Release\\config.ini");
    DeleteFileW(L"build\\Release\\Autopickup.ini");
    DeleteFileW(L"build\\Release\\Autopickup.black");

    printf("loading build\\Release\\Autopickup.dll ...\n");
    HMODULE mod = LoadLibraryW(L"build\\Release\\Autopickup.dll");
    CHECK(mod != nullptr, "LoadLibrary failed err=%lu", GetLastError());
    if (!mod) return 2;
    Sleep(700);   // 等 InitThread 跑完

    // 1) 3 个钩子是否装上（第一字节变成 E9 = jmp rel32）
    CHECK(pDisplay[0] == 0xE9, "display hook not installed (byte0=%02x)", pDisplay[0]);
    CHECK(pNeuterA[0] == 0xE9, "neuterA hook not installed (byte0=%02x)", pNeuterA[0]);
    CHECK(pNeuterB[0] == 0xE9, "neuterB hook not installed (byte0=%02x)", pNeuterB[0]);

    // 2) 两个“被打空”的函数：现在调用应直接返回（eax 保持不变，不再返回 0x77）
    {
        long r = fnNeuterA();
        printf("  neutered A() -> eax=0x%lx (expected != 0x77)\n", r & 0xffffffff);
        CHECK((r & 0xffffffff) != 0x77, "neuterA should not return 0x77 anymore");
    }

    // 3) 构造假物品：名字 "史莱姆凝液"（1 星掉落 → 分类 1）
    static FakeStr nameStr;
    memset(&nameStr, 0, sizeof(nameStr));
    const wchar_t* nm = L"史莱姆凝液";
    nameStr.len = (int)wcslen(nm);
    wcscpy_s(nameStr.chars, 32, nm);

    static void* itemFields[12];
    memset(itemFields, 0, sizeof(itemFields));
    itemFields[0x38 / 8] = &nameStr;

    static unsigned char selfBuf[0x200];
    memset(selfBuf, 0, sizeof(selfBuf));
    void* dummy = VirtualAlloc(nullptr, 0x1000, MEM_COMMIT | MEM_RESERVE, PAGE_READWRITE);
    *(void**)(selfBuf + 0x78) = dummy;
    *(int*)(selfBuf + 0xcc) = 7;

    // 4) 调用显示函数：应走 HookDisplay → 原显示函数 → 触发拾取
    g_pickupCalls = 0; g_countCalls = 0; g_displayCalls = 0;
    long r1 = fnDisplay(selfBuf, itemFields, nullptr);
    printf("  display() -> 0x%lx, displayCalls=%ld pickupCalls=%ld countCalls=%ld cc=%d\n",
           r1 & 0xffffffff, g_displayCalls, g_pickupCalls, g_countCalls, *(int*)(selfBuf + 0xcc));
    CHECK((r1 & 0xffffffff) == 0x1234, "hook should forward original return value, got 0x%lx", r1 & 0xffffffff);
    CHECK(g_displayCalls == 1, "original display should be called once");
    CHECK(g_pickupCalls == 1, "pickup should be triggered once, got %ld", g_pickupCalls);
    CHECK(g_countCalls == 1, "count fn should be called once, got %ld", g_countCalls);
    CHECK(*(int*)(selfBuf + 0xcc) == 7, "self->0xcc should be restored to 7, got %d", *(int*)(selfBuf + 0xcc));

    // 5) 连续调用 6 次（同一秒内）：
    //    原版逻辑 count+1 < 5 才拾取 → 每秒最多 4 次。上次调用已计 1 次，
    //    所以这里前 3 次拾取（count=2,3,4），第 4 次（count=5）触发上限：进入 300s 冷却并写 .black，后 2 次被挡下。
    g_pickupCalls = 0;
    for (int i = 0; i < 6; ++i) fnDisplay(selfBuf, itemFields, nullptr);
    printf("  6 calls -> pickupCalls=%ld (expect 3; 4/sec cap, 1 already used)\n", g_pickupCalls);
    CHECK(g_pickupCalls == 3, "pickup calls in 6 rapid calls = %ld, expect 3", g_pickupCalls);

    // 6) .black 应被追加 "史莱姆凝液"
    {
        FILE* f = nullptr;
        _wfopen_s(&f, L"build\\Release\\Autopickup.black", L"rb");
        std::string s;
        if (f) {
            char buf[4096];
            size_t n = fread(buf, 1, sizeof(buf), f);
            s.assign(buf, n);
            fclose(f);
        }
        printf("  .black content (%d bytes): %s\n", (int)s.size(), s.size() ? s.c_str() : "(empty)");
        CHECK(s.find("\xE5\x8F\xB2\xE8\x8E\xB1\xE5\xA7\x86\xE5\x87\x9D\xE6\xB6\xB2") != std::string::npos,
              ".black should contain UTF-8 name of 史莱姆凝液");
    }

    // 7) 卸载：钩子应被恢复
    FreeLibrary(mod);
    Sleep(100);
    CHECK(pDisplay[0] == 0x48, "display hook not restored after FreeLibrary (byte0=%02x)", pDisplay[0]);
    CHECK(pNeuterA[0] == 0x48 && pNeuterB[0] == 0x48, "neuter hooks not restored after FreeLibrary");
    long r2 = fnDisplay(nullptr, nullptr, nullptr);
    CHECK((r2 & 0xffffffff) == 0x1234, "display after unload should be original, got 0x%lx", r2 & 0xffffffff);

    printf("\n==== MOCK GAME RESULT: pass=%d fail=%d ====\n", g_pass, g_fail);
    return g_fail == 0 ? 0 : 1;
}
