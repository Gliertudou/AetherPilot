#include "config.h"
#include "globals.h"
#include "item_db.h"
#include "bettergi_data.h"
#include "blacklist_file.h"
#include "classifier.h"
#include <algorithm>
#include <cstdio>
#include <cstring>
#include <cstdlib>

#include "default_config.inc"   // static const char kDefaultConfigTemplate[]

// 模板必须与 DLL 中 0x1800396d0 处的 0x592 (1426) 字节逐字节一致
static_assert(sizeof(kDefaultConfigTemplate) - 1 == 0x592, "default config template size mismatch");

// ============================================================================
// config.cpp
// ============================================================================

Config     g_config;
std::mutex g_configMutex;

namespace {

// 配置里可能出现“列表”的 5 个 section，按原版顺序查找第一个非空值
const char* const kNameSections[] = { "General", "Blacklist", "Option_8", "Option_7", "Option_9" };

bool IsIniWs(char c) {
    return c == ' ' || c == '\t' || c == '\r';
}

// ---- INI 文件内容缓存（带 mtime，对应原 0x180041e10 / 0x180052be1 / 0x180052c20）----
struct IniCache {
    std::string content;
    bool        valid = false;
    FILETIME    mtime{};
};
IniCache g_ini;

void RefreshIniCache() {
    WIN32_FILE_ATTRIBUTE_DATA fad{};
    if (!GetFileAttributesExW(g_configPath.c_str(), GetFileExInfoStandard, &fad)) return;

    bool needRead = !g_ini.valid ||
                    CompareFileTime(&fad.ftLastWriteTime, &g_ini.mtime) != 0;
    if (!needRead) return;

    g_ini.mtime = fad.ftLastWriteTime;

    HANDLE h = CreateFileW(g_configPath.c_str(), GENERIC_READ, FILE_SHARE_READ | FILE_SHARE_WRITE,
                           nullptr, OPEN_EXISTING, FILE_ATTRIBUTE_NORMAL, nullptr);
    if (h == INVALID_HANDLE_VALUE) return;

    std::string buf(0x10000, '\0');
    DWORD got = 0;
    BOOL ok = ReadFile(h, &buf[0], 0xFFFF, &got, nullptr);
    CloseHandle(h);
    if (!ok) return;

    buf.resize(got);
    size_t off = 0;
    if (got > 3 && (unsigned char)buf[0] == 0xEF && (unsigned char)buf[1] == 0xBB && (unsigned char)buf[2] == 0xBF) {
        off = 3;
    }
    g_ini.content.assign(buf, off, got - off);
    g_ini.valid = true;
}

} // namespace

std::string IniGet(const char* section, const char* key, const char* def) {
    RefreshIniCache();
    if (g_ini.content.empty()) return def;

    const std::string& c = g_ini.content;
    const size_t len = c.size();
    const std::string header = std::string("[") + section + "]";
    const size_t keyLen = strlen(key);

    bool inSection = false;
    size_t pos = 0;
    while (pos < len) {
        size_t nl = c.find('\n', pos);
        size_t segEnd = (nl == std::string::npos) ? len : nl;

        size_t i = pos;
        while (i < segEnd && IsIniWs(c[i])) ++i;
        size_t j = segEnd;
        while (j > i && IsIniWs(c[j - 1])) --j;

        if (i < j) {
            if (c[i] == '[') {
                inSection = ((j - i) == header.size()) && (memcmp(c.data() + i, header.data(), header.size()) == 0);
            } else if (inSection && c[i] != ';' && c[i] != '#') {
                // 找 '='
                size_t k = i;
                while (k < j && c[k] != '=') ++k;
                if (k < j) {
                    // 键名去掉尾部空白后与 key 精确比较
                    size_t keyEnd = k;
                    while (keyEnd > i && IsIniWs(c[keyEnd - 1])) --keyEnd;
                    if (keyEnd - i == keyLen && memcmp(c.data() + i, key, keyLen) == 0) {
                        size_t vs = k + 1;
                        while (vs < j && IsIniWs(c[vs])) ++vs;
                        return c.substr(vs, j - vs);
                    }
                }
            }
        }

        if (nl == std::string::npos) break;
        pos = nl + 1;
    }
    return def;
}

bool ParseBoolOption(const std::string& v, bool defaultIfNone) {
    for (unsigned char ch : v) {
        if (ch == '1' || ch == 'T' || ch == 'Y' || ch == 't' || ch == 'y') return true;
        if (ch == '0' || ch == 'F' || ch == 'N' || ch == 'f' || ch == 'n') return false;
    }
    return defaultIfNone;
}

namespace {

bool IsNameDelimiter(char ch) {
    unsigned char c = (unsigned char)ch;
    return c == '\t' || c == '\n' || c == '\r' || c == ' ' || c == ',' || c == ';' || c == '|';
}

bool IsNameTrim(char ch) {
    return ch == ' ' || ch == '\t' || ch == '\r' || ch == '\n';
}

const itemdb::OverrideEntry* FindOverride(const std::string& name) {
    for (const auto& e : itemdb::kOverrideTable) {
        if (name == e.name) return &e;
    }
    return nullptr;
}

// 把一个名字按静态物品库归类并放入相应的白名单列表；无法识别则忽略
void AddNameToWhitelist(Config& cfg, const char* name) {
    int cat = StaticClassify(std::string(name));
    if (cat < 0) return;
    if (cat < 4) cfg.wlStars[cat].emplace_back(name);
    else if (cat == 4) cfg.wlRelics.emplace_back(name);
    else cfg.wlGathers.emplace_back(name);
}

void SortUnique(std::vector<std::string>& v) {
    std::sort(v.begin(), v.end());
    v.erase(std::unique(v.begin(), v.end()), v.end());
}

bool BoolIni(const char* option, const char* def, bool defaultIfNone) {
    return ParseBoolOption(IniGet(option, "Value", def), defaultIfNone);
}

// 把内置清单（跳过 NULL / 空串）追加到目标列表
void AppendBuiltinList(std::vector<std::string>& dst, const char* const* src, size_t n) {
    for (size_t i = 0; i < n; ++i) {
        if (src[i] && src[i][0]) dst.emplace_back(src[i]);
    }
}

} // namespace

void SplitNames(const std::string& src, std::vector<std::string>& out) {
    std::string cur;
    const size_t n = src.size();
    for (size_t i = 0; i <= n; ++i) {
        if (i == n || IsNameDelimiter(src[i])) {
            // 去首尾空白
            size_t a = 0, b = cur.size();
            while (a < b && IsNameTrim(cur[a])) ++a;
            while (b > a && IsNameTrim(cur[b - 1])) --b;
            if (b > a) out.emplace_back(cur, a, b - a);
            cur.clear();
        } else {
            cur.push_back(src[i]);
        }
    }
}

bool Config::operator==(const Config& o) const {
    return optEnableAll == o.optEnableAll && optDrops1 == o.optDrops1 && optDrops2 == o.optDrops2 &&
           optDrops3 == o.optDrops3 && optDrops4 == o.optDrops4 && optRelics == o.optRelics &&
           optGathers == o.optGathers && optWhitelist == o.optWhitelist &&
           blacklist == o.blacklist && drops == o.drops && relics == o.relics && gathers == o.gathers &&
           wlStars == o.wlStars && wlRelics == o.wlRelics && wlGathers == o.wlGathers &&
           hasCustomWhitelist == o.hasCustomWhitelist && fuzzyWhitelist == o.fuzzyWhitelist;
}

void InitPaths(HMODULE selfModule) {
    wchar_t buf[360] = {};
    GetModuleFileNameW(selfModule, buf, 360);
    std::wstring dir(buf);
    size_t p = dir.find_last_of(L'\\');
    if (p != std::wstring::npos && p != 0) dir.resize(p);

    g_configPath = dir + L"\\Autopickup.ini";
    if (GetFileAttributesW(g_configPath.c_str()) == INVALID_FILE_ATTRIBUTES) {
        g_configPath = dir + L"\\config.ini";
    }
    g_blackPath = dir + L"\\Autopickup.black";
}

void EnsureConfigFileExists() {
    if (g_configPath.empty()) return;
    if (GetFileAttributesW(g_configPath.c_str()) != INVALID_FILE_ATTRIBUTES) return;

    HANDLE h = CreateFileW(g_configPath.c_str(), GENERIC_WRITE, 0, nullptr, CREATE_NEW,
                           FILE_ATTRIBUTE_NORMAL, nullptr);
    if (h == INVALID_HANDLE_VALUE) return;
    DWORD written = 0;
    WriteFile(h, kDefaultConfigTemplate, (DWORD)(sizeof(kDefaultConfigTemplate) - 1), &written, nullptr);
    CloseHandle(h);
}

void ReloadConfig() {
    Config nc{};   // 默认 8 个开关：前 7 个 true，optWhitelist=false

    nc.optEnableAll = BoolIni("Option_1", "True", true);
    nc.optDrops1    = BoolIni("Option_2", "True", true);
    nc.optDrops2    = BoolIni("Option_3", "True", true);
    nc.optDrops3    = BoolIni("Option_4", "True", true);
    nc.optDrops4    = BoolIni("Option_5", "True", true);
    nc.optRelics    = BoolIni("Option_6", "True", true);
    nc.optGathers   = BoolIni("Option_8", "True", true);
    nc.optWhitelist = BoolIni("Option_9", "0", false);

    // ---- 按开关把内置物品清单装进 drops / relics / gathers ----
    // （原版无论黑白名单模式都会装填；只有“开启”的分类才装。黑名单模式下匹配方式为子串 strstr）
    if (nc.optDrops1) AppendBuiltinList(nc.drops, itemdb::kDrops1Star, 19);
    if (nc.optDrops2) AppendBuiltinList(nc.drops, itemdb::kDrops2Star, 53);
    if (nc.optDrops3) AppendBuiltinList(nc.drops, itemdb::kDrops3Star, 56);
    if (nc.optDrops4) AppendBuiltinList(nc.drops, itemdb::kDrops4Star, 34);
    if (nc.optRelics) AppendBuiltinList(nc.relics, itemdb::kRelicNames, 299);
    if (nc.optGathers) AppendBuiltinList(nc.gathers, itemdb::kGatherNames, sizeof(itemdb::kGatherNames) / sizeof(itemdb::kGatherNames[0]));

    if (!nc.optWhitelist) {
        // ---- 黑名单模式：选 PresetNames1..3 ----
        int preset = atoi(IniGet("Option_7", "Value", "1").c_str());
        if (preset < 1) preset = 1;
        if (preset > 3) preset = 3;

        char key[24];
        _snprintf_s(key, sizeof(key), _TRUNCATE, "PresetNames%d", preset);

        std::string val;
        for (const char* sec : kNameSections) {
            val = IniGet(sec, key, "");
            if (!val.empty()) break;
        }
        SplitNames(val, nc.blacklist);
    } else {
        // ---- 白名单模式：读 WhiteNames 展开成 6 张白名单 ----
        std::string val;
        for (const char* sec : kNameSections) {
            val = IniGet(sec, "WhiteNames", "");
            if (!val.empty()) break;
        }
        std::vector<std::string> tokens;
        SplitNames(val, tokens);
        nc.hasCustomWhitelist = !tokens.empty();

        if (tokens.empty()) {
            // 参考 BetterGI 白名单模式：未填写自定义白名单时使用内置默认拾取名单（始终生效）
            for (size_t i = 0; i < sizeof(bettergi::kDefaultWhitelist) / sizeof(bettergi::kDefaultWhitelist[0]); ++i) {
                AddNameToWhitelist(nc, bettergi::kDefaultWhitelist[i]);
            }
        } else {
            for (const auto& tok : tokens) {
                const itemdb::OverrideEntry* ov = FindOverride(tok);
                if (ov) {
                    for (size_t i = 0; i < ov->count; ++i) {
                        AddNameToWhitelist(nc, ov->prefixes[i]);
                    }
                } else {
                    AddNameToWhitelist(nc, tok.c_str());
                }
            }
        }
        for (auto& v : nc.wlStars) SortUnique(v);
        SortUnique(nc.wlRelics);
        SortUnique(nc.wlGathers);
    }

    // ---- 模糊白名单（白名单模式）：pattern=物品名，空格分隔 ----
    {
        std::string fuzzyVal;
        for (const char* sec : kNameSections) {
            fuzzyVal = IniGet(sec, "FuzzyWhiteNames", "");
            if (!fuzzyVal.empty()) break;
        }
        std::vector<std::string> fuzzyTokens;
        SplitNames(fuzzyVal, fuzzyTokens);
        for (const auto& tok : fuzzyTokens) {
            size_t eq = tok.find('=');
            if (eq == std::string::npos || eq == 0 || eq + 1 >= tok.size()) continue;
            std::string pattern = tok.substr(0, eq);
            std::string target = tok.substr(eq + 1);
            while (!pattern.empty() && IsNameTrim(pattern.back())) pattern.pop_back();
            while (!target.empty() && IsNameTrim(target.front())) target.erase(target.begin());
            if (pattern.empty() || target.empty()) continue;
            nc.fuzzyWhitelist.emplace_back(pattern, target);
        }
    }

    // ---- .black 文件中的条目追加到黑名单（静态分类为圣遗物/采集物的除外）----
    std::vector<std::string> lines;
    ReadBlackListLines(lines);
    for (const auto& l : lines) {
        int cat = StaticClassify(l);
        if (cat != 4 && cat != 5) nc.blacklist.push_back(l);
    }

    // ---- 有变化才替换 ----
    std::lock_guard<std::mutex> lk(g_configMutex);
    if (nc != g_config) {
        g_config = std::move(nc);
    }
}
