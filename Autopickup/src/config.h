#pragma once
#include <windows.h>
#include <array>
#include <mutex>
#include <string>
#include <utility>
#include <vector>

// ============================================================================
// config.h —— 配置模型 + INI 读取 + 配置重载（对应原 0x1800038c0 ReloadConfig）
//
// 原版内存布局对照（重建后不再依赖具体地址）：
//   0x180041ca0 optEnableAll   [Option_1] 总开关
//   0x180041ca1 optDrops1      [Option_2]
//   0x180041ca2 optDrops2      [Option_3]
//   0x180041ca3 optDrops3      [Option_4]
//   0x180041ca4 optDrops4      [Option_5]
//   0x180041ca5 optRelics      [Option_6]
//   0x180041ca6 optGathers     [Option_8]
//   0x180041ca7 optWhitelist   [Option_9]
//   0x180041ca8 drops          vector<string>
//   0x180041cc0 relics         vector<string>
//   0x180041cd8 gathers        vector<string>
//   0x180041cf0 wlStars[0] / 0x180041d08 wlStars[1] / 0x180041d20 wlStars[2] / 0x180041d38 wlStars[3]
//   0x180041d50 wlRelics       vector<string>
//   0x180041d68 wlGathers      vector<string>
//   0x180041d80 blacklist      vector<string>
//   0x180041dc0 g_configMutex
// ============================================================================

// ClassifyForPickup 的返回分类
enum PickupClass : int {
    kPickupNone   = 0,  // 不拾取（黑名单 / 无匹配）
    kPickupDrop   = 1,  // 掉落物：拾取但计数限流（同一物品 5 次/秒，达到后冷却 300s 并写入 .black）
    kPickupRelic  = 2,  // 圣遗物：总是拾取
    kPickupGather = 3,  // 采集物：总是拾取（白名单模式下的 wlGathers）
};

struct Config {
    bool optEnableAll  = true;   // Option_1  总开关
    bool optDrops1     = true;   // Option_2  1 星掉落
    bool optDrops2     = true;   // Option_3  2 星掉落
    bool optDrops3     = true;   // Option_4  3 星掉落
    bool optDrops4     = true;   // Option_5  4 星掉落
    bool optRelics     = true;   // Option_6  圣遗物
    bool optGathers    = true;   // Option_8  采集物
    bool optWhitelist  = false;  // Option_9  0=黑名单模式（默认），1=白名单模式

    std::vector<std::string> drops;       // 黑名单模式下按“子串”匹配的掉落物名
    std::vector<std::string> relics;      // 黑名单模式下按“子串”匹配的圣遗物名
    std::vector<std::string> gathers;     // 黑名单模式下按“子串”匹配的采集物名

    std::array<std::vector<std::string>, 4> wlStars; // 白名单 1~4 星（前缀匹配）
    std::vector<std::string> wlRelics;               // 白名单圣遗物
    std::vector<std::string> wlGathers;              // 白名单采集物
    std::vector<std::string> blacklist;              // 黑名单条目（前缀匹配）

    // 白名单模式：是否填写了用户自定义 WhiteNames（留空时自动使用内置 BetterGI 默认白名单）
    bool hasCustomWhitelist = false;
    // 模糊白名单：pattern=物品名（pattern 里的 〇 / ? / * 匹配单个字符）
    std::vector<std::pair<std::string, std::string>> fuzzyWhitelist;

    bool operator==(const Config& o) const;
    bool operator!=(const Config& o) const { return !(*this == o); }
};

extern Config     g_config;
extern std::mutex g_configMutex;

// DllMain 中调用：根据 DLL 所在目录拼出 g_configPath / g_blackPath
void InitPaths(HMODULE selfModule);

// InitThread 中调用：若配置文件不存在，写出内置的默认模板（1426 字节）
void EnsureConfigFileExists();

// 重新读取 INI + .black 文件；与当前 g_config 不同时加锁替换
void ReloadConfig();

// 把一段文本按分隔符拆成名字列表（并去掉每项首尾空白）
void SplitNames(const std::string& src, std::vector<std::string>& out);

// 与原版一致的“宽松布尔”解析：
//   扫描字符串，遇 '1'/'T'/'Y'/'t'/'y' 返回 true，遇 '0'/'F'/'N'/'f'/'n' 返回 false，
//   其它字符跳过；全串无有效字符时返回 defaultIfNone。
//   （Option_1..6、Option_8 缺省为 true，Option_9 缺省为 false）
bool ParseBoolOption(const std::string& v, bool defaultIfNone);

// 从配置文件读一项（带 mtime 缓存）；section/key 不存在或值为空时返回 def
std::string IniGet(const char* section, const char* key, const char* def);
