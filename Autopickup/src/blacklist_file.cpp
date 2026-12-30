#include "blacklist_file.h"
#include "globals.h"
#include <windows.h>
#include <cstdio>
#include <cstring>

// ============================================================================
// blacklist_file.cpp
// ============================================================================

namespace {

constexpr size_t kMaxRead = 0x1fff;   // 原版一次最多读 8191 字节

inline bool IsTrimSpace(char c) {
    return c == ' ' || c == '\t' || c == '\r' || c == '\n';
}

bool ReadBlackFileRaw(std::string& out) {
    out.clear();
    if (g_blackPath.empty()) return false;

    HANDLE h = CreateFileW(g_blackPath.c_str(), GENERIC_READ, FILE_SHARE_READ | FILE_SHARE_WRITE,
                           nullptr, OPEN_EXISTING, FILE_ATTRIBUTE_NORMAL, nullptr);
    if (h == INVALID_HANDLE_VALUE) return false;

    char buf[0x2000] = {};
    DWORD got = 0;
    BOOL ok = ReadFile(h, buf, (DWORD)kMaxRead, &got, nullptr);
    CloseHandle(h);
    if (!ok || got == 0) return false;

    const char* p = buf;
    size_t n = got;
    // 剥 UTF-8 BOM
    if (n > 3 && (unsigned char)p[0] == 0xEF && (unsigned char)p[1] == 0xBB && (unsigned char)p[2] == 0xBF) {
        p += 3;
        n -= 3;
    }
    out.assign(p, n);
    return true;
}

} // namespace

void ReadBlackListLines(std::vector<std::string>& out) {
    out.clear();
    std::string content;
    if (!ReadBlackFileRaw(content) || content.empty()) return;

    size_t pos = 0;
    const size_t len = content.size();
    while (pos < len) {
        size_t nl = content.find('\n', pos);
        size_t end = (nl == std::string::npos) ? len : nl;

        std::string line = content.substr(pos, end - pos);

        // 去行尾 '\r' ' ' '\t'
        while (!line.empty()) {
            char c = line.back();
            if (c == '\r' || c == ' ' || c == '\t') line.pop_back();
            else break;
        }
        // 去行首空白（空格 / 制表 / 回车 / 换行）
        size_t s = 0;
        while (s < line.size() && (line[s] == ' ' || line[s] == '\t' || line[s] == '\r' || line[s] == '\n')) ++s;
        if (s > 0) line.erase(0, s);

        if (!line.empty() && line[0] != ';' && line[0] != '#') {
            out.push_back(std::move(line));
        }

        if (nl == std::string::npos) break;
        pos = nl + 1;
    }
}

void RemoveNameFromBlackList(const std::string& name) {
    if (g_blackPath.empty() || name.empty()) return;

    std::vector<std::string> lines;
    ReadBlackListLines(lines);
    if (lines.empty()) return;

    bool found = false;
    std::string output;
    for (const auto& l : lines) {
        if (l == name) {
            found = true;
        } else {
            output += l;
            output += "\r\n";
        }
    }
    if (!found) return;

    HANDLE h = CreateFileW(g_blackPath.c_str(), GENERIC_WRITE, 0, nullptr, CREATE_ALWAYS,
                           FILE_ATTRIBUTE_NORMAL, nullptr);
    if (h == INVALID_HANDLE_VALUE) return;
    if (!output.empty()) {
        DWORD written = 0;
        WriteFile(h, output.data(), (DWORD)output.size(), &written, nullptr);
    }
    CloseHandle(h);
}

void AppendCandidateNameToBlackList(const std::string& name) {
    if (g_blackPath.empty() || name.empty()) return;

    // 已有同名行 → 跳过
    std::vector<std::string> lines;
    ReadBlackListLines(lines);
    for (const auto& l : lines) {
        if (l == name) return;
    }

    // 原版：FILE_APPEND_DATA、共享读写、OPEN_ALWAYS（文件不存在则创建）
    HANDLE h = CreateFileW(g_blackPath.c_str(), FILE_APPEND_DATA, FILE_SHARE_READ | FILE_SHARE_WRITE,
                           nullptr, OPEN_ALWAYS, FILE_ATTRIBUTE_NORMAL, nullptr);
    if (h == INVALID_HANDLE_VALUE) return;

    char buf[0x60];
    int n = _snprintf_s(buf, sizeof(buf), _TRUNCATE, "%s\r\n", name.c_str());
    if (n > 0) {
        DWORD written = 0;
        WriteFile(h, buf, (DWORD)n, &written, nullptr);
    }
    CloseHandle(h);
}
