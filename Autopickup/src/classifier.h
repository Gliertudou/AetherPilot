#pragma once
#include <string>

// ============================================================================
// classifier.h —— 物品名识别与拾取分类
//
// 原函数地址：
//   0x180001570  StaticClassify(name)   -> 内置物品库查询（-1 未知；0..3 一~四星掉落；4 圣遗物；5 采集物）
//   0x1800019b0  IsReadableMemory(ptr)  -> 指针是否指向可读的已提交内存（且非 NOACCESS/GUARD）
//   0x180001fc0  GetItemDisplayName(obj, out[192]) -> 从游戏物品对象里抠出 UTF-8 显示名
//   0x180001a40  ClassifyForPickup(name) -> 结合配置判断拾取分类（0 不拾取 / 1 掉落物 / 2 圣遗物 / 3 采集物）
// ============================================================================

// 查询内置物品库。返回：
//   -1 未收录；0..3 = 1~4 星掉落物；4 = 圣遗物；5 = 采集物/怪物掉落
int StaticClassify(const char* name);
inline int StaticClassify(const std::string& s) { return StaticClassify(s.c_str()); }

// 指针是否可读（范围检查 + VirtualQuery：State==MEM_COMMIT 且 Protect 不含 NOACCESS/GUARD）
bool IsReadableMemory(const void* p);

// 从游戏物品对象里提取显示名称（UTF-8，最多 191 字节）。obj 是游戏里“掉落物/提示条目”对象：
//   +0x38 : 主名称字段（宽字符串对象：长度@+0x10, 字符数据@+0x14）
//   +0x00..+0x58 : 每 8 字节一个字段，pass1 时找第一个“转换后含非 ASCII 字节且不以 UI_ 开头”的字段
void GetItemDisplayName(const void* obj, char outName[192]);

// 结合当前配置（g_config，加锁读取）判定名字的拾取分类（0 不拾取 / 1 掉落物 / 2 圣遗物 / 3 采集物）
int ClassifyForPickup(const char* name);
