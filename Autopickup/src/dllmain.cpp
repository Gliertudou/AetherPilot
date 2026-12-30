#include <windows.h>
#include <cstring>
#include "globals.h"
#include "game_offsets.h"
#include "config.h"
#include "hook_engine.h"
#include "hook_handler.h"

// ============================================================================
// dllmain.cpp —— 全局变量定义 + DllMain + InitThread
// 原版：PDB 路径 E:\TP7.1\Autopickup-完整\build\x64\Release\Autopickup.pdb
//       x64 / MSVC / 静态 CRT (/MT)，无导出表，DllMain 自己创建线程干活
// ============================================================================

HMODULE g_moduleBase      = nullptr;
void*   g_pickupTarget    = nullptr;   // base + 0xe4e5f90
void*   g_queryCountTarget = nullptr;  // base + 0xb2b9bc0
void*   g_origHookDisplay = nullptr;
void*   g_origHookNeuterA = nullptr;
void*   g_origHookNeuterB = nullptr;
void*   g_taskThread      = nullptr;
volatile LONG g_exiting   = 0;

std::wstring g_configPath;
std::wstring g_blackPath;

// ---------------------------------------------------------------------------
// 初始化线程（原 0x180005590）
// ---------------------------------------------------------------------------
static DWORD WINAPI InitThread(LPVOID) {
    g_moduleBase = GetModuleHandleW(nullptr);
    uint8_t* base = (uint8_t*)g_moduleBase;

    // 1) 首次运行写出默认配置模板，然后加载配置
    EnsureConfigFileExists();
    ReloadConfig();

    // 2) 记录两个游戏内部函数
    g_pickupTarget     = base + game::kOffPickupItem;
    g_queryCountTarget = base + game::kOffQueryCount;

    HookEngine& he = HookEngine::Instance();

    // 3) 钩子 1：显示函数 -> HookDisplay，原函数地址保存到 g_origHookDisplay
    void* hookDisplay = base + game::kOffHookDisplay;
    if (he.Install(hookDisplay, (void*)&HookDisplay, &g_origHookDisplay)) {
        he.SetEnabled(hookDisplay, true);
    }

    // 4) 钩子 2：仅当函数开头是 48 83 EC 28（sub rsp, 28h）才下手，打成空函数
    void* hookA = base + game::kOffHookNeuterA;
    if (memcmp(hookA, game::kNeuterPrologue, 4) == 0) {
        if (he.Install(hookA, (void*)&NullGameFunc, &g_origHookNeuterA)) {
            he.SetEnabled(hookA, true);
        }
    }

    // 5) 钩子 3：同上
    void* hookB = base + game::kOffHookNeuterB;
    if (memcmp(hookB, game::kNeuterPrologue, 4) == 0) {
        if (he.Install(hookB, (void*)&NullGameFunc, &g_origHookNeuterB)) {
            he.SetEnabled(hookB, true);
        }
    }

    // 6) 启动每秒定时线程
    g_taskThread = CreateThread(nullptr, 0, TickThread, nullptr, 0, nullptr);
    return 0;
}

// ---------------------------------------------------------------------------
// DllMain（原 0x1800057f0）
// ---------------------------------------------------------------------------
extern "C" BOOL WINAPI DllMain(HMODULE hModule, DWORD reason, LPVOID reserved) {
    (void)reserved;
    if (reason == DLL_PROCESS_ATTACH) {
        DisableThreadLibraryCalls(hModule);

        InitPaths(hModule);   // dir\Autopickup.ini（不存在则 dir\config.ini）；dir\Autopickup.black
        CreateThread(nullptr, 0, InitThread, nullptr, 0, nullptr);
    } else if (reason == DLL_PROCESS_DETACH) {
        InterlockedExchange(&g_exiting, 1);
        if (g_taskThread) {
            WaitForSingleObject(g_taskThread, 3000);
            CloseHandle(g_taskThread);
            g_taskThread = nullptr;
        }
        HookEngine::Instance().SetAllEnabled(false);
        HookEngine::Instance().Shutdown();
    }
    return TRUE;
}
