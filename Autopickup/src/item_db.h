#pragma once
#include <cstddef>

// ============================================================================
// item_db.h
// 从原版 Autopickup.dll 的只读数据段还原出来的内置物品名清单。
// 数据本体见 item_db_data.cpp（自动生成，请勿手改）。
// ============================================================================
namespace itemdb {

extern const char* const kDrops1Star[19];    // 1星掉落物（Option_2）
extern const char* const kDrops2Star[53];    // 2星掉落物（Option_3）
extern const char* const kDrops3Star[56];    // 3星掉落物（Option_4）
extern const char* const kDrops4Star[34];    // 4星掉落物（Option_5）
extern const char* const kRelicNames[299];   // 圣遗物（Option_6）
extern const char* const kGatherNames[1082]; // 采集物品 / 怪物掉落（Option_8）

// 9 条“来源名 -> 掉落物名”的特殊映射。
// 例：击杀“流沙鳗鳗”会掉“鳗肉”，所以名字叫“鳗肉”，但游戏提示里出现的是“流沙鳗鳗”。
struct OverrideEntry {
    const char* name;                  // 背包里的名字（掉落物名）
    const char* const* prefixes;       // 会掉落该物品的来源名列表
    size_t count;
};
extern const OverrideEntry kOverrideTable[9];

} // namespace itemdb
