#pragma once
#include <windows.h>
#include <cstdint>
#include <string>

// ============================================================================
// globals.h —— 全局状态（对应原 DLL 中 .data/.bss 上的一组全局变量）
// 原地址对照：
//   g_moduleBase       <- DAT_180052bf8  (GetModuleHandleW(nullptr))
//   g_gamePickup       <- DAT_180052be8  (base + 0x39397e4)
//   g_gameQueryCount   <- DAT_180052c00  (base + 0x2cae6f0)
//   g_origHookDisplay  <- DAT_180052c08
//   g_origHookNeuterA  <- DAT_180052bf0
//   g_origHookNeuterB  <- DAT_180052c18
//   g_configPath       <- 0x180041e80 (std::wstring)
//   g_blackPath        <- 0x180041ea0 (std::wstring)
//   g_exiting          <- 0x180052be0
// ============================================================================
extern HMODULE    g_moduleBase;
extern void*      g_pickupTarget;      // 游戏拾取函数（已加模块基址）
extern void*      g_queryCountTarget;  // 游戏“可拾取数量”查询函数（已加模块基址）
extern void*      g_origHookDisplay;   // 钩子 1（显示函数）的 trampoline 地址 -> 可当原函数调用
extern void*      g_origHookNeuterA;   // 钩子 2 的 trampoline（原版保存了但未使用）
extern void*      g_origHookNeuterB;   // 钩子 3 的 trampoline（原版保存了但未使用）
extern void*      g_taskThread;        // 定时线程句柄（原 DAT_180052c10）
extern volatile LONG g_exiting;        // 退出标志

extern std::wstring g_configPath;      // 配置 INI 的完整路径
extern std::wstring g_blackPath;       // 黑名单文件完整路径
