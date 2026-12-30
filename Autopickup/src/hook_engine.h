#pragma once
#include <windows.h>
#include <cstdint>
#include <vector>
#include <mutex>

// ============================================================================
// hook_engine.h  —— x64 Inline Hook 引擎（对应原 DLL 中 0x180009720 ~ 0x18000ad10 的钩子库）
//
// 原版接口（还原自反编译）：
//   FUN_18000a8f0(target, detour, &origOut)  -> 0 成功。分配 trampoline、改写 target 开头 5 字节为 jmp。
//   FUN_18000abb0(target_or_null, enable)    -> 启用/停用单个钩子；target=0 表示全部。
//   FUN_18000a790(enable)                    -> 批量启用/停用全部。
// 本文件用等价的自实现替代原库里那套带堆管理/自旋锁的完整框架，对外语义保持一致。
// ============================================================================
class HookEngine {
public:
    static HookEngine& Instance();

    // 安装钩子：把 target 开头改写为 jmp detour（并自动处理距离过远的情况）。
    // origOut 非空时返回 trampoline 地址（可直接当原函数调用）。成功返回 true。
    bool Install(void* target, void* detour, void** origOut);

    // 启用/停用指定目标地址上的钩子。成功返回 true。
    bool SetEnabled(void* target, bool enable);

    // 启用/停用全部钩子。成功返回 true。
    bool SetAllEnabled(bool enable);

    // 停用全部钩子并释放分配的可执行内存（DllMain 卸载时调用）
    void Shutdown();

    HookEngine(const HookEngine&) = delete;
    HookEngine& operator=(const HookEngine&) = delete;

private:
    HookEngine() = default;
    ~HookEngine() = default;

    struct Record;
    Record* Find(void* target);

    std::mutex mutex_;
    std::vector<Record*> records_;
};
