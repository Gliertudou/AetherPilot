#include "x64_lde.h"

// ============================================================================
// x64_lde.cpp —— 简化的 x86-64 指令长度解码器（Inline Hook 用）
//
// 只关心三件事：
//   1) 这条指令有多长（前缀 + 操作码 + ModRM/SIB + 位移 + 立即数）
//   2) 有没有 RIP 相对寻址（mod=00, rm=101 → disp32 需要重定位）
//   3) 是不是相对跳转/调用（jcc rel8/rel32、jmp rel8/rel32、call rel32）→ 需要重写
// 覆盖 MSVC 生成的常见整数 / x87 / SSE(0F xx / 0F 38 / 0F 3A) 编码；
// 无法安全搬运的编码（VEX/EVEX、loop/jrcxz、bound、far call/jmp 等）直接返回 false 拒绝对该函数下钩。
// ============================================================================

namespace {

enum ImmKind : uint8_t { IMM_NONE = 0, IMM_8, IMM_16, IMM_32, IMM_16_8 /*enter*/ };

struct OpAttr {
    uint8_t hasModrm : 1;
    uint8_t imm : 3;          // ImmKind
    uint8_t br : 3;           // 0 无, 1 rel8(jcc), 2 rel32(jcc), 3 rel8(jmp), 4 rel32(jmp), 5 rel32(call)
    uint8_t immRegField : 1;  // 0xF6/0xF7：仅当 modrm.reg ∈ {0,1} 时才有立即数
};

constexpr OpAttr OA0(bool m, ImmKind i = IMM_NONE, uint8_t b = 0, bool rf = false) {
    OpAttr a{};
    a.hasModrm = m ? 1 : 0;
    a.imm = (uint8_t)i;
    a.br = b;
    a.immRegField = rf ? 1 : 0;
    return a;
}

// 一字节操作码表
OpAttr OneByteAttr(uint8_t op) {
    // 0x00-0x3F：经典 ALU 族，按 op&7 分组
    if (op < 0x40) {
        switch (op & 7) {
        case 0: case 1: case 2: case 3: return OA0(true);          // add/or/adc/sbb/and/sub/xor/cmp  r/m, r 或 r, r/m
        case 4: return OA0(false, IMM_8);                          // AL, imm8
        case 5: return OA0(false, IMM_32);                         // eAX, imm32 (66→imm16)
        default: return OA0(false);                                // 0x06/0x07/0x0E/0x16/... 段寄存器 push/pop 等
        }
    }
    if (op < 0x60) return OA0(false);                              // 0x40-0x4F REX（已在前面吃掉）/ 0x50-0x5F push/pop r64

    if (op >= 0x70 && op <= 0x7F) return OA0(false, IMM_NONE, 1);  // jcc rel8
    if (op >= 0x90 && op <= 0x9F) return OA0(false);               // nop / xchg eax / cbw / cwd / call far / wait pushf...
    if (op >= 0xA0 && op <= 0xA3) return OA0(false, IMM_32);       // mov AL/eAX, moffs (moffs 大小在外部特判)
    if (op >= 0xA4 && op <= 0xA7) return OA0(false);               // movs / cmps
    if (op >= 0xAA && op <= 0xAF) return OA0(false);               // stos / lods / scas
    if (op >= 0xB0 && op <= 0xB7) return OA0(false, IMM_8);        // mov r8, imm8
    if (op >= 0xB8 && op <= 0xBF) return OA0(false, IMM_32);       // mov r, imm (REX.W→8, 66→2)
    if (op >= 0xD0 && op <= 0xD3) return OA0(true);                // shift r/m, 1 / cl
    if (op >= 0xD8 && op <= 0xDF) return OA0(true);                // x87
    if (op >= 0xE4 && op <= 0xE7) return OA0(false, IMM_8);        // in/out imm8
    if (op >= 0xEC && op <= 0xEF) return OA0(false);               // in/out dx
    if (op >= 0xF8 && op <= 0xFD) return OA0(false);               // clc..std
    if (op >= 0x84 && op <= 0x8F) return OA0(true);                // test/xchg/mov/lea/pop
    if (op >= 0x50 && op <= 0x5F) return OA0(false);

    switch (op) {
    case 0x63: return OA0(true);                                   // movsxd
    case 0x68: return OA0(false, IMM_32);                          // push imm32
    case 0x69: return OA0(true, IMM_32);                           // imul r, r/m, imm32
    case 0x6A: return OA0(false, IMM_8);                           // push imm8
    case 0x6B: return OA0(true, IMM_8);                            // imul r, r/m, imm8
    case 0x6C: case 0x6D: case 0x6E: case 0x6F: return OA0(false); // ins / outs
    case 0x80: return OA0(true, IMM_8);
    case 0x81: return OA0(true, IMM_32);
    case 0x83: return OA0(true, IMM_8);
    case 0xA8: return OA0(false, IMM_8);
    case 0xA9: return OA0(false, IMM_32);
    case 0xC0: case 0xC1: return OA0(true, IMM_8);                 // shift r/m, imm8
    case 0xC2: return OA0(false, IMM_16);                          // ret imm16
    case 0xC3: return OA0(false);                                  // ret
    case 0xC6: return OA0(true, IMM_8);                            // mov r/m8, imm8
    case 0xC7: return OA0(true, IMM_32);                           // mov r/m, imm32
    case 0xC8: return OA0(false, IMM_16_8);                        // enter
    case 0xC9: return OA0(false);                                  // leave
    case 0xCA: return OA0(false, IMM_16);                          // retf imm16
    case 0xCB: return OA0(false);                                  // retf
    case 0xCC: return OA0(false);                                  // int3
    case 0xCD: return OA0(false, IMM_8);                           // int imm8
    case 0xCE: case 0xCF: return OA0(false);
    case 0xD4: case 0xD5: return OA0(false, IMM_8);                // aam / aad
    case 0xD6: case 0xD7: return OA0(false);
    case 0xE8: return OA0(false, IMM_NONE, 5);                     // call rel32
    case 0xE9: return OA0(false, IMM_NONE, 4);                     // jmp rel32
    case 0xEB: return OA0(false, IMM_NONE, 3);                     // jmp rel8
    case 0xF0: case 0xF1: case 0xF2: case 0xF3: case 0xF4: case 0xF5: return OA0(false);
    case 0xF6: return OA0(true, IMM_8, 0, true);                   // group3 byte: test/not/neg/mul/imul/div/idiv
    case 0xF7: return OA0(true, IMM_32, 0, true);                  // group3
    case 0xFE: case 0xFF: return OA0(true);                        // inc/dec/call/jmp/push r/m
    default: return OA0(false);
    }
}

// 两字节操作码（0F xx）属性
void TwoByteAttr(uint8_t op, bool& hasModrm, uint8_t& imm) {
    hasModrm = true;
    imm = IMM_NONE;

    if (op >= 0x80 && op <= 0x8F) { hasModrm = false; return; }     // jcc rel32（由调用方按 br=2 处理）
    switch (op) {
    // 无 ModRM
    case 0x05: case 0x06: case 0x07: case 0x08: case 0x09: case 0x0B:
    case 0x0E: case 0x30: case 0x31: case 0x32: case 0x33: case 0x34: case 0x35: case 0x37:
    case 0x77: case 0xA0: case 0xA1: case 0xA2: case 0xA8: case 0xA9: case 0xAA: case 0x0D:
        hasModrm = false; return;
    case 0x0F: hasModrm = true; imm = IMM_8; return;                 // 3DNow!
    // 带立即数的
    case 0x70: case 0x71: case 0x72: case 0x73:
    case 0xA4: case 0xAC: case 0xBA: case 0xC2: case 0xC4: case 0xC5: case 0xC6:
        hasModrm = true; imm = IMM_8; return;
    default:
        return;                                                      // 其余：modrm，无立即数（含 C8-CF bswap、movnti…）
    }
}

} // namespace

bool DecodeX64Insn(const uint8_t* p, X64Insn& out) {
    out = X64Insn{};
    int i = 0;
    bool p66 = false, p67 = false, rexW = false;

    // 1) 传统前缀
    for (int guard = 0; guard < 15; ++guard) {
        uint8_t b = p[i];
        if (b == 0x66) { p66 = true; ++i; }
        else if (b == 0x67) { p67 = true; ++i; }
        else if (b == 0xF0 || b == 0xF2 || b == 0xF3 || b == 0x2E || b == 0x36 || b == 0x3E ||
                 b == 0x26 || b == 0x64 || b == 0x65) { ++i; }
        else break;
    }

    // 2) REX（0x40-0x4F）
    if ((p[i] & 0xF0) == 0x40) {
        rexW = (p[i] & 0x08) != 0;
        ++i;
    }

    uint8_t op = p[i];
    if (op == 0xC4 || op == 0xC5 || op == 0x62) return false;   // VEX / EVEX：不支持
    if (op >= 0xE0 && op <= 0xE3) return false;                 // loop/loope/loopne/jrcxz：无等价 rel32 形态，拒绝
    if (op == 0x9A || op == 0xEA) return false;                 // 远调用/远跳转（64 位下非法）
    if (op == 0xA0 || op == 0xA1 || op == 0xA2 || op == 0xA3) {
        // moffs 形式：在 64 位下比较罕见，这里简单拒绝以免算错长度
        return false;
    }

    bool hasModrm = false;
    uint8_t imm = IMM_NONE;
    uint8_t brKind = 0;
    uint8_t opcodeOffset = 0;
    bool immFromModrmReg = false;
    bool movImmR = false;
    bool isF7 = false;

    if (op == 0x0F) {
        uint8_t op2 = p[i + 1];
        if (op2 == 0x38) {
            opcodeOffset = (uint8_t)(i + 2);
            i += 3;
            hasModrm = true;
        } else if (op2 == 0x3A) {
            opcodeOffset = (uint8_t)(i + 2);
            i += 3;
            hasModrm = true;
            imm = IMM_8;
        } else if (op2 >= 0x80 && op2 <= 0x8F) {
            opcodeOffset = (uint8_t)(i + 1);
            i += 2;
            brKind = 2;                                         // jcc rel32
        } else {
            opcodeOffset = (uint8_t)(i + 1);
            i += 2;
            TwoByteAttr(op2, hasModrm, imm);
        }
    } else {
        opcodeOffset = (uint8_t)i;
        ++i;
        OpAttr a = OneByteAttr(op);
        hasModrm = a.hasModrm != 0;
        imm = a.imm;
        brKind = a.br;
        immFromModrmReg = a.immRegField != 0;
        movImmR = (op >= 0xB8 && op <= 0xBF);
        isF7 = (op == 0xF7);
    }

    out.opcodeOffset = opcodeOffset;
    out.brKind = brKind;
    if (brKind != 0) {
        out.brOffset = (uint8_t)i;
        i += (brKind == 1 || brKind == 3) ? 1 : 4;
        out.len = (uint8_t)i;
        return true;
    }

    // 3) ModRM / SIB / 位移
    if (hasModrm) {
        out.hasModrm = true;
        uint8_t modrm = p[i];
        ++i;
        uint8_t mod = modrm >> 6;
        uint8_t rm = modrm & 7;
        uint8_t reg = (modrm >> 3) & 7;

        if (mod != 3) {
            bool dispDone = false;
            if (rm == 4) {
                // 有 SIB
                uint8_t sib = p[i];
                ++i;
                if (mod == 0 && (sib & 7) == 5) {
                    out.dispOffset = (uint8_t)i; out.dispSize = 4;
                    i += 4; dispDone = true;
                }
            } else if (mod == 0 && rm == 5) {
                // RIP 相对（若有 67 前缀则是 EIP 相对，同样占 4 字节；按 rip 处理）
                out.ripRel = true;
                out.dispOffset = (uint8_t)i; out.dispSize = 4;
                i += 4; dispDone = true;
            }
            if (!dispDone) {
                if (mod == 1) { out.dispOffset = (uint8_t)i; out.dispSize = 1; i += 1; }
                else if (mod == 2) { out.dispOffset = (uint8_t)i; out.dispSize = 4; i += 4; }
            }
        }
        if (immFromModrmReg) {
            // F6/F7 group3：仅 reg=0/1（test）带立即数；F6 是 imm8，F7 是 imm32（66 前缀下 imm16）
            if (reg == 0 || reg == 1) imm = isF7 ? IMM_32 : IMM_8;
            else imm = IMM_NONE;
        }
    }

    // 4) 立即数
    if (movImmR) {
        i += rexW ? 8 : (p66 ? 2 : 4);      // mov r64, imm64 / mov r16, imm16 / mov r32, imm32
    } else if (imm != IMM_NONE) {
        switch (imm) {
        case IMM_8: i += 1; break;
        case IMM_16: i += 2; break;
        case IMM_32: i += (p66 && !rexW) ? 2 : 4; break;
        case IMM_16_8: i += 3; break;       // enter imm16, imm8
        default: break;
        }
    }

    out.len = (uint8_t)i;
    return out.len > 0 && out.len <= 15;
}
