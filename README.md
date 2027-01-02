# AetherPilot

**原神帧率解锁 + 自动拾取一体化工具**（.NET 8 WinForms）

单个 `AetherPilot.exe` 集成帧率解锁、内置自动拾取插件注入，以及 HDR、省电模式、移动端界面、BetterGI 联动等开关。界面为纯黑白灰单色设计，底部「伸缩标签」四页签导航，支持窗口自由缩放与高 DPI。

![AetherPilot 主界面](docs/preview-main.png)

## ✨ 功能特性

### 帧率解锁
- 支持 **1–1000 FPS**，兼容国服 / 国际服。
- 自绘大号数字输入框：点击直接键入，键入时滑块与徽章实时预览，`Enter` / 失焦提交，`Esc` 取消，支持方向键、`PageUp` / `PageDown` 与滚轮步进。
- 配合黑白弹性滑块调节，注入 `UnlockerStub.dll` 生效。

### 自动拾取（内置插件）
内嵌重建的 `Autopickup.dll`，启动游戏时自动释放并注入，修改配置后约 1 秒热生效。

- **BetterGI 名单对齐**：合并其最新默认白名单（补充 194 种新物品，内置采集 / 怪物掉落库扩至 1276 项），内置 27 条 OCR 模糊纠错规则，以及剔除可拾取物品后的默认不拾取安全名单（4884 条），减少「观察甜甜花」「「风车菊」」等交互文本误触。
- **拾取名单编辑**：拾取页可直接编辑黑名单 3 组预设（`PresetNames1..3`）、白名单（`WhiteNames`）与模糊白名单（`FuzzyWhiteNames`，每行 `模式=物品名`，`〇` / `?` / `*` 匹配单个字符）。输入框为黑白圆角多行文本区，支持滚轮 / 拖拽滚动与原生输入法。
- **白名单规则**：白名单模式留空时自动使用内置 BetterGI 默认白名单；填写自定义白名单后仅使用自定义名单，黑名单仍作为排除项生效。
- **保存与提示**：切换预设或白名单模式时状态行提示保存；「保存名单」以 UTF-8 无 BOM 写回，保留配置文件内其余注释与设置，失败时明确提示文件占用或无权限。
- **配置识别**：存在 `Autopickup.ini` 时优先编辑它，否则编辑 `config.ini`。
- **临时黑名单**：提供项数预览与一键清空 `Autopickup.black`；名单有未保存修改时关闭会询问「保存 / 不保存 / 取消」。

### 首页功能开关
帧率设置与 8 个独立开关合并展示，改动即保存到 `aetherpilot.json`。

| 开关 | 配置字段 | 说明 |
|---|---|---|
| 解锁帧率 | `FpsUnlock` | 关掉后不注入 `UnlockerStub`，保持原生帧率（下次启动生效） |
| 自动拾取 | `AutoPickup` | 是否注入内置自动拾取插件（下次启动生效） |
| 启用 HDR | `UseHDR` | 后台监视注册表，游戏关闭 HDR 后自动重新打开（立即生效） |
| 省电模式 | `UsePowerSave` | 通过共享内存实时下发（运行中即时生效） |
| 使用移动端界面 | `UseMobileUI` | 通过共享内存实时下发（运行中即时生效） |
| 游戏关闭后彻底退出 | `AutoClose` | 默认开启。游戏退出后保存配置、移除托盘图标并彻底结束本程序 |
| 自动启动游戏 | `AutoStart` | 下次启动本程序时自动拉起游戏 |
| 联动启动 BetterGI | `LinkBetterGi` | 默认关闭。游戏启动 3 秒且游戏窗口就绪后通过 `bettergi://start` 启动 BetterGI；游戏关闭时立即结束 BetterGI 进程 |

> **BetterGI 联动**：需本机已安装 BetterGI 并至少运行过一次以注册 `bettergi://` 协议（参考 [BetterGI 命令行文档](https://www.bettergi.com/feats/command/introduce.html)）。协议未注册时程序会通过托盘气泡提示失败原因。开关开启后对通过本程序或启动器启动的游戏都生效。
>
> 联动启动前会自动关闭 BetterGI 的「同时启动原神 / 联动启动」选项，避免其再次启动原神导致 `(3,0,0) 检测到多个游戏`；启动游戏前也会检查是否已有游戏进程，自动启动不会重复拉起第二个客户端。

### 插件管理（选项页）
- **游戏版本校验**：读取游戏目录 `config.ini` 的 `game_version`，按插件 `config.ini` 的版本规则（`GameVersion` / `SupportedGameVersions` / `GameVersions` / `游戏版本` / `支持游戏版本`）在启动前跳过不兼容的插件，并在启动后弹窗提示。
- **插件配置编辑器**：根据插件 `config.ini` 自动生成黑白配置界面，支持布尔、数字、文本、按键与枚举选项，支持搜索和「只看已开启」筛选；保存时写回原文件并保留注释、编码与换行格式。
- **第三方 DLL 信任与冲突检测**：按插件文件夹代码计算 SHA-256 指纹并记录到本地 `plugin-trust.json`，未受信任或内容变更的 DLL 需要手动确认，可随时撤销信任；同时检测 `General.File` 声明与 DLL 列表中的同名冲突，冲突、未信任或版本不匹配的 DLL 会被跳过。

### 游戏内修改（选项页，游戏运行中实时生效）
- **解帧防弹窗**：将上报给游戏的帧率归一到 60 / 45 / 30，避免高帧率触发检测弹窗（默认开启）。
- **禁用垂直同步**：将 Unity 垂直同步次数保持为 0（默认开启）。
- **渲染精度调节**：10%–300% 覆盖内部渲染分辨率比例。
- **FOV / 广角修改**：20°–120° 覆盖相机视野，瞄准时保持原视野。
- **自定义窗口标题**：实时替换游戏窗口标题，关闭开关或退出程序后恢复原标题。

### 界面与体验
- **底部导航**：首页 / 拾取 / 选项 / 关于四入口自绘伸缩标签，支持鼠标、触屏与键盘操作。
- **交互细节**：页面滚轮为平滑缓动滚动；开关为黑白胶囊样式；选项页分辨率与显示器输入框为自绘黑白圆角步进器。
- **选项页**：无边框 / 全屏 / 独占全屏 / 自定义分辨率 / 显示器、进程优先级、启动时最小化、挂起加载、第三方 DLL 注入列表等。
- **关于页**：游戏路径显示与更改、软件更新（检查 / 下载 / 安装并重启）、关于窗口、GitHub 仓库、退出程序。

### 软件更新
- **检查更新**：通过 GitHub Releases API 获取最新正式版本并与当前版本比较，显示「已是最新版本」或「发现新版本 vX.Y.Z」。
- **下载更新**：提供下载进度显示，下载到系统临时目录 `%TEMP%\AetherPilotUpdate\AetherPilot.exe`（沿用原程序名，不改变程序文件夹内容；先写 `.part` 再原子替换），并校验文件大小与 PE 头。
- **自动安装并重启**：点击下载后进度完成即自动退出、由后台 PowerShell 脚本等待进程结束并直接用原文件名覆盖原程序 `AetherPilot.exe`，随后自动重启新版本（替换失败会重试或回退启动旧版，安装完成后自动清理临时目录），无需二次点击或确认。
- 仅支持 Release 中附带 `AetherPilot.exe` 资产的单文件版本；更新检查与下载均支持 7 种界面语言。
- **自适应与高 DPI**：默认窗口 420×704，可自由调整大小；页面与底部导航自适应布局，启动时按屏幕工作区夹紧高度；自绘控件与布局按 `DeviceDpi` 缩放，已通过 125% / 150% 缩放与超窄窗口测试。
- **其他**：7 种界面语言（简中、繁中、English、日本語、한국어、Русский、Español）、单文件发布、托盘最小化、自动请求管理员权限。

## 🚀 使用

1. 运行 `AetherPilot.exe`（会自动请求管理员权限；**不要**放在游戏目录里）。
2. 首次运行在底部 **关于** 页点 **更改路径** 指定游戏（通常会自动从注册表找到）。
3. 在 **首页** 调好目标帧率并点 **启动游戏**；首页向下滚动可切换各功能开关。解锁器需保持运行（最小化到托盘即可）。
4. 自动拾取配置：**拾取** 页向下滚动到「拾取名单」，修改名单后点「保存名单」约 1 秒内生效；下方「临时黑名单」可查看数量并一键清空。
5. 检查更新：**关于** 页的「软件更新」卡片点 **检查更新**；发现新版本后点 **下载 vX.Y.Z**，下载完成后会自动安装替换并重启，无需再次操作。

**运行环境**：Windows 10/11 x64，[.NET Desktop Runtime 8.0](https://dotnet.microsoft.com/download/dotnet/8.0)。

### 文件位置（均在 exe 同目录）

```
AetherPilot.exe            主程序（内嵌 UnlockerStub.dll / Autopickup.dll / 默认 config.ini）
aetherpilot.json           程序配置（首次保存后生成；没有该文件时会尝试读取旧名 fps_config.json）
UnlockerStub.dll           运行时从 exe 释放的帧率 stub
plugins\Autopickup\
  ├─ Autopickup.dll        自动拾取插件（每次按内嵌内容比对更新）
  ├─ config.ini            插件配置（仅不存在时写入默认模板，不覆盖已有配置）
  └─ Autopickup.black      临时拉黑清单（运行时生成）
```

更新时的临时文件位于 `%TEMP%\AetherPilotUpdate\AetherPilot.exe`，安装完成后自动删除，不会在程序目录产生额外文件或改变主程序名称。

**命令行**：`AetherPilot.exe --extract-plugins` 只释放插件与默认配置后退出（成功 0 / 失败 1）。

## 🔄 从旧版本迁移

- 旧版配置文件 `fps_config.json` 会被自动读取（保存后写入 `aetherpilot.json`）。
- 旧版部署的 `Autopickup\config.ini` 可复制到 `plugins\Autopickup\config.ini` 以保留自定义配置；若目录里已有 `Autopickup.ini`，本程序会自动改用它，不会误写 `config.ini`。
- 原版 `unlockfps_nc.exe` / `UnlockerStub.dll` 可删除，由本程序替代。

## 📝 更新日志

### v3.15.2
- **保持原程序名直接替换**：更新包改为下载到系统临时目录 `%TEMP%\AetherPilotUpdate\AetherPilot.exe`，不再在程序目录生成 `AetherPilot.update.exe`；下载完成后直接用相同文件名 `AetherPilot.exe` 覆盖原程序并重启，主程序名称与路径保持不变。
- 安装完成后自动清理临时更新目录；替换失败时仍会重试或回退启动原程序。

### v3.15.1
- **下载后自动更新**：点击「下载 vX.Y.Z」后，下载完成会自动关闭程序、替换 `AetherPilot.exe` 并重启到新版本，无需再点「安装并重启」或手动确认。
- 安装成功后自动清理临时更新文件；若启动更新脚本失败或存在未保存的拾取名单，仍保留「安装并重启」按钮供手动重试。

### v3.15.0
- **软件更新功能**：关于页新增「软件更新」卡片，支持从 GitHub Releases 检查最新版本、显示新版本号、下载 `AetherPilot.exe` 并展示下载进度；下载完成后可一键「安装并重启」自动替换主程序（替换失败自动回退并重启旧版）。
- **界面优化**：重新压缩关于页更新卡片与按钮间距，默认 420×704 窗口下完整展示全部内容且不再出现滚动条；关于窗口版本号改用统一版本格式化逻辑（修正 4 位版本号解析）。
- 下载采用 `.part` 临时文件 + 原子替换，并校验文件大小与 PE 头（`MZ`）；下载与检查均带超时保护，支持 7 种界面语言。

### v3.14.0
- **参考 BetterGI 三份默认拾取名单优化自动拾取**：
  - 合并 BetterGI 默认白名单中新版本物品（新增 194 种，内置采集 / 怪物掉落库扩至 1276 项），并内置默认白名单：白名单模式留空时直接使用该名单，填写自定义白名单时仍仅使用自定义名单。
  - 新增 27 条内置模糊白名单（如 `星〇` → `星蕈`），支持在拾取页编辑自定义 `模式=物品名` 规则（`〇` / `?` / `*` 通配单字符），`FuzzyWhiteNames` 写入配置并热生效。
  - 内置 BetterGI 默认不拾取安全名单（剔除可拾取物品后 4884 条），黑名单模式下精确拦截「观察甜甜花」「「风车菊」」等交互文本被内置物品名子串误判；用户黑名单 / 白名单逻辑保持不变。
  - 自动拾取自测扩充至 107 项离线单元测试 + 18 项模拟游戏端到端测试，全部通过。

### v3.13.0
- **插件版本校验**：启动前读取游戏 `game_version` 与插件配置的版本规则，不兼容或规则异常的插件会跳过并在启动后提示。
- **插件配置编辑器**：在选项页按插件 `config.ini` 自动生成黑白配置编辑器，支持布尔、整数、小数、文本、按键、枚举选项、搜索与「只看已开启」筛选；写回时保留注释、编码与换行。
- **第三方 DLL 信任与同名冲突检测**：按文件夹代码计算 SHA-256 指纹并保存到 `plugin-trust.json`，未信任或变更的 DLL 需确认、可撤销；自动检测与 `plugins` 配置声明同名的 DLL 冲突，启动时跳过冲突 / 未信任 / 版本不匹配项。
- **BetterGI 联动修复**：启动 BetterGI 前自动关闭其「同时启动原神」选项，并等待游戏窗口就绪后再触发，避免 BetterGI 再次启动原神导致 `(3,0,0) 检测到多个游戏`。
- **重复启动保护**：自动启动游戏前先检测已运行的游戏并直接接管；重复点击启动或检测到多个游戏进程时给出清晰提示与托盘气泡。

### v3.12.1
- **页面平滑滚动**：页面滚轮改为临界阻尼缓动，滚轮格数与连续滚动平滑累积并自然停下；多行名单文本框与列表等内部滚动区域保留各自的独立滚动方式。
- **游戏内修改**：选项页新增「游戏内修改」卡片（游戏运行中实时生效）——解帧防弹窗、禁用垂直同步（两项默认开启）、渲染精度调节（10%–300%）、FOV / 广角修改（20°–120°）、自定义窗口标题（关闭开关或退出程序后恢复原标题）。
- 相关新增配置项：`PreventFpsPopup`、`DisableVSync`、`RenderScaleEnabled`、`RenderScalePercent`、`FovEnabled`、`FovValue`、`CustomTitleEnabled`、`CustomTitle`。
- 同步更新 7 种界面语言与 README。

### v3.11.0
- 联动启动 BetterGI：游戏启动 3 秒后通过 `bettergi://start` 启动，游戏关闭后立即结束 BetterGI 进程。

## 🔨 构建

要求：Visual Studio 2022 生成工具（勾选「使用 C++ 的桌面开发」）+ .NET SDK 8 或更新。

```bat
build_all.bat            :: Release：Autopickup → UnlockerStub → dotnet publish → dist\AetherPilot.exe
build_all.bat ReleaseMin :: 精简版（自动拾取等内置功能保留）
```

分步构建：

```bat
call "C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\VC\Auxiliary\Build\vcvars64.bat"
msbuild Autopickup\Autopickup.vcxproj /p:Configuration=Release /p:Platform=x64 /nr:false /nologo /v:m
msbuild UnlockerStub\UnlockerStub.vcxproj /p:Configuration=Release /p:Platform=x64 /nr:false /nologo /v:m
dotnet publish AetherPilot\AetherPilot.csproj -c Release -r win-x64 -f net8.0-windows --self-contained false -p:PublishSingleFile=true -p:PublishReadyToRun=false -o dist
```

插件自测：`Autopickup\run_tests.bat`（离线单元测试 107 项 + 模拟游戏端到端 18 项）。

### 目录结构

```
AetherPilot.sln
AetherPilot\        C# WinForms 主程序（Controls 自绘控件 / Service / Model / Utility / Resources 多语言资源）
UnlockerStub\       C++ 帧率 stub（共享内存 IPC + PatternScan hook）
Autopickup\         C++ 自动拾取插件源码与自测（src / tests / Autopickup.vcxproj / build.bat / run_tests.bat）
docs\               界面预览图
build_all.bat       一键构建脚本
README-FUSED.md     融合 / 逆向重建的详细工程说明
```

## ⚠️ 说明与限制

- 本工程的界面与自动拾取部分为**逆向重建**实现：`Autopickup` 的特征码 / 偏移仅对重建时对应的游戏版本有效，游戏更新后可能失效；解帧防弹窗、禁用垂直同步、渲染精度与 FOV 修改依赖 7.3 版特征码与偏移，游戏更新后对应开关可能失效（不影响帧率解锁）；尚未在真实游戏环境完整实测，请自行评估风险。
- 自动拾取属于第三方插件行为。原版仅承诺「只用 FPS 解锁」的低风险，开启自动拾取的风险由使用者自行承担。
- BetterGI 是独立的第三方工具（[babalae/better-genshin-impact](https://github.com/babalae/better-genshin-impact)），本项目仅通过其公开的 `bettergi://start` 协议联动启动 / 关闭，不包含 BetterGI 本体，也不对其行为负责。
- 文中的 “Genshin / 原神” 仅用于说明适用对象，本工具与米哈游无关。

## 🙏 致谢

- 帧率解锁核心来自 [34736384/genshin-fps-unlock](https://github.com/34736384/genshin-fps-unlock)（FPS Unlocker `unlockfps_nc` / UnlockerStub 的思路与实现）。
- 本仓库在其基础上融合了内置自动拾取插件、主界面开关与界面调整，并更名为 AetherPilot。

## 📄 免责声明

1. 本项目为个人学习、技术研究与单机游戏体验优化用途的**开源、免费、非商业**项目，与米哈游 / HoYoverse、《原神》官方及其关联公司**没有任何关联、合作、授权或认可**。《原神》及相关名称、商标、版权归其权利人所有。
2. 本工具不提供游戏本体、不提供任何盗版或付费内容，不绕过游戏内购或付费机制；仅在本地向游戏进程注入帧率解锁模块与内置自动拾取插件，不收集、不上传任何用户数据。
3. 使用本工具可能违反游戏的服务条款（ToS），存在账号被警告、封禁或其他处罚的风险。**下载、安装或使用即表示你已了解并自愿承担全部风险与后果。**
4. 作者不对因使用或无法使用本工具而导致的任何直接或间接损失（包括但不限于账号处罚、数据丢失、设备或软件故障）承担责任。若不同意上述条款，请勿下载或使用。
5. 本仓库代码与二进制文件按「现状」提供，不作任何明示或暗示的担保。如权利人认为本项目侵犯其合法权益，请通过仓库 Issues 联系，作者将及时处理或删除相关内容。
