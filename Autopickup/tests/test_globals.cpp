#include <windows.h>
#include <string>

// 测试程序用的全局变量定义（与 DLL 中的 dllmain.cpp 对应）
HMODULE g_moduleBase = nullptr;
void*   g_pickupTarget = nullptr;
void*   g_queryCountTarget = nullptr;
void*   g_origHookDisplay = nullptr;
void*   g_origHookNeuterA = nullptr;
void*   g_origHookNeuterB = nullptr;
void*   g_taskThread = nullptr;
volatile LONG g_exiting = 0;
std::wstring g_configPath;
std::wstring g_blackPath;
