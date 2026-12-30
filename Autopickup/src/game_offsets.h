#pragma once
#include <cstdint>

// ============================================================================
// game_offsets.h
// 原插件用 GetModuleHandleW(nullptr)（主模块，即游戏 YuanShen.exe）的基址 +
// 固定偏移来定位游戏内部函数。以下偏移与游戏版本 7.3 对应，取自 InitThread 的汇编：
//
//   1800056d0: lea rax, [rcx + 0xe4e5f90]   -> g_fnPickup
//   1800056de: lea rbx, [rcx + 0xe4dea10]   -> 钩子 1 目标（显示物品名/掉落提示）
//   1800056e5: lea rax, [rcx + 0xb2b9bc0]   -> g_fnQueryCount
//   180005710: add rbx, 0xf7c7780           -> 钩子 2 目标（检查 48 83 EC 28 后打成空函数）
//   180005759: add rbx, 0xf7d0c50           -> 钩子 3 目标（同上）
// ============================================================================
namespace game {

constexpr uintptr_t kOffPickupItem   = 0xe4e5f90;  // void func(void* self)   —— 对 this 执行拾取
constexpr uintptr_t kOffQueryCount   = 0xb2b9bc0;  // int  func(void)         —— 查询“可拾取数量”
constexpr uintptr_t kOffHookDisplay  = 0xe4dea10;  // 钩子 1：显示物品的函数 (this, item, arg3)
constexpr uintptr_t kOffHookNeuterA  = 0xf7c7780;  // 钩子 2：被打成空函数 (ret)
constexpr uintptr_t kOffHookNeuterB  = 0xf7d0c50;  // 钩子 3：被打成空函数 (ret)

// 钩子 2/3 目标函数的前 4 字节（用于确认偏移和游戏版本对得上）
constexpr uint8_t kNeuterPrologue[4] = { 0x48, 0x83, 0xEC, 0x28 }; // sub rsp, 28h

} // namespace game
