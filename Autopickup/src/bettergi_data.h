#pragma once
#include <cstddef>

// ============================================================================
// bettergi_data.h
// 参考 BetterGI 2026 默认拾取名单整理：默认白名单 / OCR 模糊白名单 / 默认不拾取名单。
// 数据本体见 bettergi_data.cpp（由脚本生成，请勿手改）。
// ============================================================================
namespace bettergi {

struct FuzzyEntry {
    const char* pattern;    // 〇 / ? / * 匹配单个字符
    const char* canonical;  // 映射后的标准物品名
};

extern const char* const kDefaultWhitelist[685];
extern const FuzzyEntry kDefaultFuzzyWhitelist[27];
extern const char* const kDefaultBlacklist[4884];

// 默认黑名单（已剔除内置可拾取物品，仅精确匹配交互文本）
bool IsDefaultBlacklisted(const char* name);

} // namespace bettergi
