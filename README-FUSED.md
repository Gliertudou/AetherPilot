# AetherPilot —— 工程说明（融合 + 逆向重建）

把原版 **Genshin Impact FPS Unlocker (`AetherPilot`)** 与反编译重建的 **Autopickup.dll（自动拾取插件）** 合成一个程序：
对外仍只有一个 `AetherPilot.exe`，启动游戏时除原有 FPS 解锁流程外，会自动把内置的 `Autopickup.dll` 一起注入游戏进程。
原桌面仓库 `genshin-fps-unlock-netcore` 未被改动；项目已更名为 **AetherPilot**（原 `unlockfps_nc`），程序名、命名空间、可执行文件名同步更新为 AetherPilot。

---

## 1. 目录结构

```
AetherPilot\
├─ build_all.bat                  一键构建（Autopickup → UnlockerStub → dotnet publish → dist\）
├─ AetherPilot.sln               解决方案（已加入 Autopickup 项目与依赖）
├─ dist\AetherPilot.exe          发布产物（单文件，需 .NET 8 Desktop Runtime）
├─ AetherPilot\                  C# WinForms 解锁器（.NET 8）
│   ├─ Controls\                      新增自绘控件：Theme.cs（配色/圆角）、CardPanel.cs（圆角卡片）、ToggleSwitch.cs（胶囊开关）
│   ├─ Service\AutopickupService.cs   新增：解出/注入/打开插件配置
│   ├─ Program.cs                     新增 --extract-plugins 开关
│   ├─ Model\Config.cs                新增 AutoPickup（默认 true）
│   ├─ Service\ProcessService.cs      StartGame 中按开关注入插件
│   ├─ SettingsForm(.Designer).cs     新增第 4 个页签“自动拾取”
│   ├─ SettingsForm.*.resx / Resources\Strings*.resx   7 语言译文
│   └─ Resources\
│       ├─ Autopickup.dll             内嵌插件（由 Autopickup 工程编译产出，283 KB）
│       ├─ Autopickup.default.ini     config.ini 默认模板（由 Autopickup-reverse\dump\default_config_template.bin 复制）
│       └─ UnlockerStub.dll           内嵌 stub（由 UnlockerStub 工程编译产出）
├─ UnlockerStub\                  C++ stub（dllmain + PatternScan hook），vcxproj 已调整工具集/输出目录
└─ Autopickup\                    自动拾取插件 C++ 源码工程
    ├─ src\  tests\  Autopickup.vcxproj
    ├─ build.bat                  单独用 cl 编译到 Autopickup\build\Release\Autopickup.dll
    └─ run_tests.bat              跑两套自测（离线单测 79 项 + 模拟游戏 18 项）
```

## 2. 融合改动清单

### C# 侧（AetherPilot）
| 文件 | 改动 |
|---|---|
| `Service\AutopickupService.cs`（新增） | 静态类。`PluginDirectory = <exe目录>\plugins\Autopickup`；`EnsureExtracted()` 解出内嵌 `Autopickup.dll`（内容不同才覆盖）与 `config.ini`（不存在才写模板，不覆盖用户配置）；`Inject(hProcess)` = EnsureExtracted + `CreateRemoteThread(LoadLibraryW)`；`OpenConfig()` 用记事本打开 `config.ini` |
| `Model\Config.cs` | 新增 `public bool AutoPickup { get; set; } = true;`（写入 `aetherpilot.json` 的 `AutoPickup`，旧配置缺该字段时仍为 true） |
| `Service\ProcessService.cs` | `StartGame`：在第三方 `DllList` 注入之后、`SuspendLoad` 恢复线程之前，`if (_config.AutoPickup && !AutopickupService.Inject(...)) ShowError(...)`。不受 `#if !RELEASEMIN` 限制（ReleaseMin 也带自动拾取） |
| `Program.cs` | `Main` 支持 `--extract-plugins`：只解出插件与模板后退出（成功 0 / 失败 1，不弹窗、不检查管理员） |
| `SettingsForm.Designer.cs` | 新增页签 `TabPickup`（“自动拾取”）：`CBAutoPickup` 复选框、说明标签、`BtnOpenPickupConfig` 按钮 |
| `SettingsForm.cs` | `CBAutoPickup` 绑定到 `Config.AutoPickup`（改动即保存）；按钮点击 → `AutopickupService.OpenConfig()` |
| `Resources\Strings.cs` + `Resources\Strings*.resx` | 新增 `AutoPickupInjectionFailedFormat`、`AutoPickupConfigOpenFailedFormat` 及 7 种语言译文 |
| `SettingsForm.*.resx`（es/ja/ko/ru/zh-Hans/zh-Hant） | 新增页签/复选框/提示/说明/按钮的译文（英文默认在 Designer 中） |
| `AetherPilot.csproj` | 增加两项 `EmbeddedResource`：`Resources\Autopickup.dll`（LogicalName `Autopickup.dll`）、`Resources\Autopickup.default.ini`（LogicalName `Autopickup.default.ini`） |
| `AetherPilot.sln` | 加入 `Autopickup` C++ 项目与其对 `AetherPilot` 的工程依赖 |

### C++ 侧
| 文件 | 改动 |
|---|---|
| `UnlockerStub\UnlockerStub.vcxproj` | `PlatformToolset v145 → v143`（VS2022）；OutDir 改为 `$(ProjectDir)..\AetherPilot\Resources\`；Release/ReleaseMin/MinSizeRel 的 `GenerateDebugInformation` 改为 `false`（本机 `link.exe /DEBUG` 会卡死，且不再产生 pdb） |
| `Autopickup\Autopickup.vcxproj`（新增/拷贝自 Autopickup-reverse） | OutDir `$(ProjectDir)..\AetherPilot\Resources\`，IntDir `$(ProjectDir)..\build\obj\Autopickup\$(Configuration)\`；`tests\test_main.cpp` 的 include 改为 `../src/` |
| `Autopickup\src\`、`Autopickup\tests\` | 取自 `Autopickup-reverse` 的源码与自测（LDE、hook 引擎、配置、物品分类/数据库、黑名单文件、mock_game） |

## 3. 使用方式

1. 运行 `dist\AetherPilot.exe`（会自动请求管理员权限，解锁器必须管理员运行）。
2. 点 **开始游戏**：解锁器按原有流程启动游戏并写入 FPS，然后自动把 `plugins\Autopickup\Autopickup.dll` 注入游戏进程。
3. 主界面即有一组独立开关（解锁帧率 / 自动拾取 / 启用 HDR / 省电模式 / 使用移动端界面 / 自动关闭 / 自动启动游戏），右下角主题色按钮仍是“启动游戏”；更多选项在顶部 选项 → 设置。
4. 设置窗口第 4 个页签 **自动拾取**：
   - “启用自动拾取”：对应 `aetherpilot.json` 的 `AutoPickup`，关掉后不再提取/注入插件；
   - “打开 config.ini”：用记事本打开 `plugins\Autopickup\config.ini`（修改后约 1 秒内热生效）；
   - 页签里也注明插件目录与 `Autopickup.black` 临时黑名单的位置。
4. 首次启动（或 `--extract-plugins`）时会在 exe 同目录生成：

   ```
   <解锁器目录>\plugins\Autopickup\
   ├─ Autopickup.dll      每次按内置内容比对，版本变了才覆盖
   ├─ config.ini          仅不存在时写入默认模板，已有配置不会被覆盖
   └─ Autopickup.black    运行时生成的临时拉黑清单（可选）
   ```

   命令行预解压：`AetherPilot.exe --extract-plugins`（退出码 0 成功 / 1 失败）。

### 从旧部署迁移
你原来部署在 `D:\miHoYo Launcher\unlock\` 的 `Autopickup\config.ini` 是自定义过的（含自定义选项/预设名/白名单等）。融合版用的是新目录 `plugins\Autopickup\`，如需保留原配置，把旧 `config.ini` 复制为：

```
D:\miHoYo Launcher\unlock\plugins\Autopickup\config.ini
```

再把 `dist\AetherPilot.exe` 覆盖到 `D:\miHoYo Launcher\unlock\AetherPilot.exe` 即可（`aetherpilot.json` 无需手动改，新增的 `AutoPickup` 默认启用；旧文件里的 `FpsClamp`/`Language` 等字段不受影响）。
旧的 `Autopickup\` 目录与旧 `Autopickup.dll` 不再被使用，可自行保留或删除（本项目未动它们）。

## 4. 构建

### 一键构建
```
build_all.bat              :: Release（默认）
build_all.bat ReleaseMin   :: 无第三方 DLL 页签的版本（自动拾取仍保留）
```
依赖：Visual Studio 2022 生成工具（勾选“使用 C++ 的桌面开发”）+ .NET SDK 8 或更新。
产物：`dist\AetherPilot.exe`（约 3.7 MB，单文件，framework-dependent，需要 .NET Desktop Runtime 8.0，与原版要求一致）+ `dist\AetherPilot.pdb`。

### 分步命令（在 fused 根目录的 cmd 中）
```
call "C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\VC\Auxiliary\Build\vcvars64.bat"
msbuild Autopickup\Autopickup.vcxproj /p:Configuration=Release /p:Platform=x64 /nr:false /nologo /v:m
msbuild UnlockerStub\UnlockerStub.vcxproj /p:Configuration=Release /p:Platform=x64 /nr:false /nologo /v:m
dotnet publish AetherPilot\AetherPilot.csproj -c Release -r win-x64 -f net8.0-windows --self-contained false -p:PublishSingleFile=true -p:PublishReadyToRun=false -o dist
```

### 插件单独编译 / 自测
```
Autopickup\build.bat       :: cl 编译 -> Autopickup\build\Release\Autopickup.dll
Autopickup\run_tests.bat   :: 离线单测 79/79 + 模拟游戏端到端 18/18
```

> 注意：本机 `link.exe /DEBUG` 会无限自旋，因此 UnlockerStub 的 Release/ReleaseMin 关闭了调试信息（`UnlockerStub.dll` 931,840 B；原仓库带调试版约 967 KB，功能不受影响）。在正常机器上如需调试符号，把 `UnlockerStub.vcxproj` 里对应的 `GenerateDebugInformation` 改回 `DebugFull` 即可。

## 5. 主页面开关与界面美化（第一版之后的更新）

主页（`MainForm`）从“FPS 输入 + 自动启动勾选框 + 开始按钮”改成了卡片式布局，并加了一组**胶囊开关**，每项功能都能在主界面独立开关，改动即写入 `aetherpilot.json`（`ConfigService.Save()`，同时与设置窗口共用同一份配置，关掉设置窗口后主页开关会自动同步）：

| 开关 | 配置字段（aetherpilot.json） | 作用与生效时机 |
|---|---|---|
| 解锁帧率 | `FpsUnlock`（新增，默认 `true`） | 关闭后游戏启动时**不再加载 UnlockerStub**、不写帧率，游戏保持原生帧率；自动拾取仍可单独注入。下次启动游戏生效 |
| 自动拾取 | `AutoPickup`（默认 `true`） | 启动游戏时是否注入内置的 `plugins\Autopickup\Autopickup.dll`。下次启动游戏生效 |
| 启用 HDR | `UseHDR` | 后台 HDR 监视器立即刷新，运行中即时生效 |
| 省电模式 | `UsePowerSave` | 通过共享内存实时下发，游戏运行中即时生效；否则下次启动生效 |
| 使用移动端界面 | `UseMobileUI` | 同上（stub 按此安装 UI hook） |
| 自动关闭 | `AutoClose` | 游戏进程退出后按当前值判断是否退出解锁器 |
| 自动启动游戏 | `AutoStart` | 解锁器下次启动时生效（ToolTip 已注明） |

> 同一批开关在 设置 页签里仍保留（常规 / 启动选项 / 自动拾取），两处编辑的是同一份 `Config`。

**“轻微美化”的具体内容**（仅 WinForms 自绘，无第三方依赖、无新 NuGet 包）：
- 新增 `Controls\ToggleSwitch.cs`：iOS 风格胶囊开关（继承 `CheckBox`，`Checked` / `CheckedChanged` / 数据绑定 / 空格键全部照旧可用；悬停变色、禁用变浅、聚焦虚线框）。
- 新增 `Controls\CardPanel.cs`：圆角白色卡片面板（细边框 + 抗锯齿圆角裁剪），主页面“目标帧率”“功能开关”两块内容各放一张卡片，卡片内行间有 1px 分隔线。
- 新增 `Controls\Theme.cs`：统一配色（浅灰蓝底 `#F3F6FB`、白色卡片、主色 `#407AFF`、悬停/按下色）与圆角 Region 辅助方法。
- 主窗口：`ClientSize 348×476`，顶部“选项”菜单保留；目标帧率输入框改为右对齐并加粗标题；7 行开关（标签左 / 开关右）；“启动游戏”改为通栏圆角主题色按钮（白字加粗、悬停/按下变色）；底部一行灰色提示“更多选项：选项 → 设置”。
- 设置窗口：底部“打开 config.ini”按钮改为同款圆角主题色按钮，其余页签布局不动。
- 新文案已补进 `MainForm.{zh-Hans,zh-Hant,ja,ko,ru,es}.resx`（`LabelFpsTarget.Text`、`LabelSwitches.Text`、`LabelRow*.Text`、`LabelHint.Text`），英文默认值仍写在 Designer 中；原来的 `CBAutoStart.Text` / `ToolTip` 键被复用（`CBAutoStart` 现在是该行的标签控件）。
- 预览图：`docs\preview-main.png`、`docs\preview-settings.png`（实际渲染后截屏，中文界面）。

## 6. 已验证内容
- `Autopickup.dll`（MSBuild Release|x64，283,136 B）与 `UnlockerStub.dll`（931,840 B）编译通过；`Autopickup` 的 79 项单测 + 18 项 mock_game 端到端全部通过。
- `dotnet publish` 0 错误 0 警告；`--extract-plugins` 在发布版 exe 上实测退出码 0，解出 `plugins\Autopickup\Autopickup.dll`（与内嵌文件哈希一致）和 `config.ini`（与默认模板哈希一致）。
- 新界面：用与主程序相同的 `MainForm` / `SettingsForm` 在中文界面实际渲染并截屏核对（见 `docs\preview-main.png`、`docs\preview-settings.png`），布局无重叠、无截断；运行时把“启用 HDR”开关打开，`Config.UseHDR` 立即变为 `true` 并写出含 `"UseHDR": true`、`"FpsUnlock": true`、`"AutoPickup": true` 的 `aetherpilot.json`。
- 未在真实游戏内联机实测（本机无法安全验证反检测/拾取行为），首次使用请自行观察。

## 7. 已知限制
- **偏移/特征码只对原 `Autopickup.dll` 所面向的游戏版本有效**：重建自单个 DLL，物品表/函数偏移随游戏版本变化会失效，届时需重新逆向更新（见 `Autopickup-reverse\README.md`）。
- 自动拾取属于第三方插件行为，解锁器原 README 只保证“仅 FPS 解锁”安全；是否使用请自担风险（游戏内拾取频率已有限流，见 `Autopickup` 源码与 `config.ini` 说明）。
- `dist\AetherPilot.exe` 为 framework-dependent 单文件：目标机器需要 .NET Desktop Runtime 8.0（与原版一致）；若需免运行时版本，把 `--self-contained false` 改为 `true` 重新 publish。
- 本机测试环境以非管理员运行时直接 `Start-Process` 单文件 exe 曾报“拒绝访问”（单文件 apphost 需要真正启动）；以管理员/双击方式运行不受影响，如遇异常请用资源管理器“以管理员身份运行”。
- 中文界面译文在 `zh-Hans` 资源中（日/韩/俄/西/繁体同样已补），发布版的 `zh-Hans\AetherPilot.resources.dll` 等卫星程序集包含新键。
