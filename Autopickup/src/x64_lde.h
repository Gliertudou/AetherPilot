#pragma once
#include <cstdint>

// ============================================================================
// x64_lde.h  —— x86-64 指令长度解码器（Inline Hook 用）
// 只需要回答两个问题：这条指令多长？它有没有 RIP 相对寻址 / 相对跳转（搬运时需要修正）？
// 覆盖常见整数/SSE 指令；遇到无法识别的编码（VEX/EVEX 等）返回 false，拒绝对该函数下钩。
// ============================================================================
struct X64Insn {
    uint8_t  len = 0;          // 整条指令长度（含前缀）
    uint8_t  opcodeOffset = 0; // 主操作码所在偏移（用于取条件码）
    bool     hasModrm = false;
    bool     ripRel = false;   // mod=00 rm=101：RIP 相对寻址（disp32 需修正）
    uint8_t  dispOffset = 0;   // disp 字段偏移
    uint8_t  dispSize = 0;
    // 分支类型：
    //   0=无 1=jcc rel8 2=jcc rel32 3=jmp rel8 4=jmp rel32 5=call rel32
    uint8_t  brKind = 0;
    uint8_t  brOffset = 0;     // 相对位移字段偏移
};

// 解码 p 处的一条指令，成功返回 true
bool DecodeX64Insn(const uint8_t* p, X64Insn& out);
