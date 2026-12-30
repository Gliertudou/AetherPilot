#pragma once
#include <windows.h>
#include <cstdint>

// ============================================================================
// hook_handler.h —— 钩子回调（拾取决策）与 64 槽“拾取计数表”
// 原函数地址：
//   0x180002b50  HookDisplay        —— 显示钩子的 detour
//   0x180002a70  TriggerPickup      —— 手动触发拾取
//   0x180002b40  NullGameFunc       —— 钩子 2/3 的 detour（一条 ret）
//   0x1800053f0  TickThread         —— 每秒检查到期的“计数表”槽，删除黑名单候选并重载配置
// ============================================================================

// 单槽（原布局 0x6c 字节：name[0x60], count@0x60, lastSecond@0x64, dueTick@0x68）
struct ItemSlot {
    char     name[0x60];
    int      count;       // 本秒内已拾取次数
    uint32_t lastSecond;  // GetTickCount()/1000
    uint32_t dueTick;     // 冷却到期时刻（GetTickCount 基准）。非 0 且在未来 → 不再拾取
};

// 显示函数钩子的 detour（最终安装到游戏 0xe4dea10 处）。参数/返回值与游戏原函数一致。
__int64 __fastcall HookDisplay(void* self, void* item, void* arg3);

// 手动触发一次“对 item 执行拾取”
void TriggerPickup(void* self, void* item);

// 钩子 2/3 的 detour：保持 __cdecl 无参，函数体为空 → 编译器生成 `ret`
void __cdecl NullGameFunc();

// 每秒运行的定时线程（原 TickThread）
DWORD WINAPI TickThread(LPVOID param);
