#pragma once
#include <string>
#include <vector>

// ============================================================================
// blacklist_file.h —— .black 文件读写（原 0x180002390 / 0x180002850）
// ============================================================================

// 读取 g_blackPath 指向的文件，按行解析到 out（最多读 8191 字节）：
//   剥 UTF-8 BOM；按 '\n' 分段；去掉行尾 '\r' ' ' '\t'；去掉行首空白；
//   跳过空行、以 ';' 或 '#' 开头的行；其余原样保留（UTF-8 文本）。
void ReadBlackListLines(std::vector<std::string>& out);

// 从 .black 文件中删除名字恰为 name 的行（原 TickThread 冷却到期后调用）。
// 如果文件里没有该名字则什么也不做。
void RemoveNameFromBlackList(const std::string& name);

// 把候选名追加到 .black（原 HookDisplay 达到 5 次/秒上限后的内联代码）：
//   若文件中已存在同名行则跳过；否则以 FILE_APPEND_DATA 打开并写入 "name\r\n"。
void AppendCandidateNameToBlackList(const std::string& name);
