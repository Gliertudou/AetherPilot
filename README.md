# AetherPilot

原神帧率解锁 + 自动拾取一体化工具（.NET 8 WinForms）。一个 `AetherPilot.exe`，启动游戏时自动完成帧率解锁、内置自动拾取插件注入，并提供 HDR 强制开启、省电模式、移动端界面等开关。界面采用纯黑白灰单色配色的单窗口四页签布局，底部为自绘 Canvas 风格「伸缩标签」导航；新版重新设计了黑白纸飞机 × 星轨应用图标，窗口默认尺寸与屏幕自适应，数字步进器改为自绘黑白圆角样式。

![主界面](docs/preview-main.png)

## 功能特性

- **帧率解锁**：1–1000 FPS 任意设置（自绘黑白大号数字输入框 `BigNumberInput`：无原生箭头列、点击直接键入、**键入数字时滑块与数值徽章实时预览，Enter / 失焦才正式提交并写入配置**、Esc 取消、↑↓ ±1、PageUp/PageDown ±10、Home/End 到极限、滚轮步进 + 黑白「橡皮筋」弹性滑块，参考 `33-slider-elastic` 移植：拖动越界时轨道绷细、白色拇指拉长压扁、数值徽章上浮转为白底描边并出现虚线极限线与极限标签，松手后 570/16.3 弹簧回位并带动轨道与徽章余振；支持拖出取消、方向键 / Shift 十连步进 / PageUp·Down / Home·End），注入 `UnlockerStub.dll` 写帧率，兼容国服/国际服。
- **自动拾取（内置插件）**：内嵌重建的 `Autopickup.dll`，启动游戏时释放到 `plugins\Autopickup\` 并自动注入；配置修改后约 1 秒热生效，临时拉黑清单写入同目录 `Autopickup.black`。**拾取页可直接编辑黑名单 3 组预设（`PresetNames1..3`）与白名单（`WhiteNames`）**：每行一个物品名（或逗号/分号/空格分隔），黑/白名单输入框为自绘黑白圆角多行文本区（`MonochromeTextArea`，圆角细描边 + 黑白细滚动条，支持滚轮与拖拽滚动，保留原生输入法与选择）；切换预设或白名单模式时状态行会显示「已切换…点击保存后生效」提示，点击「保存名单」后以 UTF-8 无 BOM 原子写回并保留文件内其余注释与设置；保存失败会明确区分「配置文件被其他程序占用」「没有写入权限」等原因。**自动识别插件实际读取的配置文件**：目录下存在 `Autopickup.ini` 时优先编辑它，否则编辑 `config.ini`，按钮与提示文字同步显示当前文件名；拾取页还提供「临时黑名单」项数预览与一键清空 `Autopickup.black`；名单有未保存修改时关闭或退出会询问「保存 / 不保存 / 取消」。
- **底部「伸缩标签」四入口导航**（首页 / 拾取 / 选项 / 关于，参考 `37-nav-label` 的 01 款实现）：白色胶囊底座横向占宽约八成，四个线描图标（房子 / 书签 / 指南针 / 人形）；点按图标后炭黑标签从图标右侧裁切窗展开，文字随标签宽度淡入，其余三个槽位与图标匀速分摊位置；落点前按 smoothstep 减速，停稳后黑色标签与图标带着阻尼余振轻微回弹（胶囊宽度呼吸、图标浮动、各图标细节跟随）。一次只保留一个选中项；按下即按可见图标位置预览选中，指针移出控件或拖动超过阈值后松手会回退取消；支持鼠标、触屏与键盘（←/→/↑/↓ 循环、Home/End、1–4、Enter/Space 脉冲、Esc 取消），重复点选当前入口同样有按压反馈与焦点光环。整个界面只用黑白灰，无任何彩色。

**首页合并了帧率设置与 7 个独立功能开关**（向下滚动即可看到全部开关）：

| 开关 | 配置字段 | 说明 |
|---|---|---|
| 解锁帧率 | `FpsUnlock` | 关掉后不注入 UnlockerStub，游戏保持原生帧率（下次启动生效） |
| 自动拾取 | `AutoPickup` | 是否注入内置自动拾取插件（下次启动生效） |
| 启用 HDR | `UseHDR` | 后台监视注册表，游戏把 HDR 关掉也会被重新打开（立即生效） |
| 省电模式 | `UsePowerSave` | 通过共享内存实时下发（运行中即时生效） |
| 使用移动端界面 | `UseMobileUI` | 同上 |
| 游戏关闭后彻底退出 | `AutoClose` | 默认开启。无论是本程序启动的游戏还是外部启动、被本程序跟踪到的游戏，退出后都会保存配置、移除托盘图标并彻底结束本程序进程，不残留托盘或后台进程 |
| 自动启动游戏 | `AutoStart` | 下次启动本程序时自动拉起游戏 |
- **自绘苹果式胶囊开关**（参考 `26-switch-apple`：按压时整体微缩、拇指沿锚定侧拉伸并泛起按压涟漪，松手后以高阻尼弹簧（刚度 380 / 阻尼 25）滑到对侧并带落地余振与扩散涟漪，轨道由浅灰渐变到墨黑，全程纯黑白灰；改动即保存到 `aetherpilot.json`）。拾取页的「启用自动拾取」是首页「自动拾取」的镜像开关（只保留单一配置绑定，不会出现状态打架）。
- **选项页**：无边框 / 全屏 / 独占全屏 / 自定义分辨率 / 显示器、进程优先级、启动时最小化、挂起加载、第三方 DLL 注入列表等。分辨率（宽 × 高）与显示器数字框全部换成自绘黑白圆角步进器（`NumberStepper`）：细分隔线 + 手绘圆角箭头，悬停/按压缩放反馈，支持长按连续步进、直接键入数字回车确认、↑/↓（±1）、PageUp/PageDown（±10）、Home/End、Esc 取消，聚焦时带墨黑描边与柔光；自定义分辨率关闭时自动置灰禁用。
- **关于页**：游戏路径显示与更改、关于窗口、GitHub 仓库、退出程序；游戏路径选择与关于窗口同样换用新主题。
- **界面尺寸自适应**：默认窗口由 420×660 调整为 420×704，页面容器与底部导航改为锚定/填充布局（首页滚动区、选项滚动区随窗口伸展，关于页脚注贴底）；启动时按当前屏幕工作区自动夹紧高度，小屏幕也不会超出桌面。响应式布局常量与自绘控件均按 `DeviceDpi` 缩放，已通过 125% / 150% 缩放与超窄窗口布局回归测试。
- **彻底退出**：游戏关闭后（或点击退出按钮/托盘退出）保存配置、隐藏并释放托盘图标、走 `Application.Exit()` 并以 `Environment.Exit(0)` 兜底结束进程，不在托盘或后台残留。所有开关改为显式事件同步（移除 WinForms DataBindings），修复了此前拖动帧率滑块可能误改其他开关状态的问题。
- **选项页**：无边框 / 全屏 / 独占全屏 / 自定义分辨率 / 显示器、进程优先级、启动时最小化、挂起加载、第三方 DLL 注入列表等。
- **关于页**：游戏路径显示与更改、关于窗口、GitHub 仓库、退出程序；游戏路径选择与关于窗口同样换用新主题。
- **7 种界面语言**：简体中文、繁體中文、English、日本語、한국어、Русский、Español（随系统 UI 语言切换）。
- 单文件发布，托盘最小化，自动请求管理员权限。

| 首页（目标帧率 + 弹性滑块） | 首页 · 功能开关（滚动） | 拾取名单编辑 |
|---|---|---|
| ![](docs/preview-main.png) | ![](docs/preview-switches.png) | ![](docs/preview-lists.png) |
| 选项 | 关于 | 切换动画（中间帧：旧标签收圆 + 新标签展开） |
| ![](docs/preview-options.png) | ![](docs/preview-more.png) | ![](docs/preview-transition.png) |
| 弹性滑块越界拉伸 | 选项页黑白数字步进器（键入中） | 新应用图标 |
|---|---|---|
| ![](docs/preview-slider.png) | ![](docs/preview-stepper.png) | ![](docs/app-icon.png) |
临时黑名单与清空（拾取页滚动到底部）：

![临时黑名单](docs/preview-temp-blacklist.png)

150% 高 DPI 缩放下拾取页布局：

![高 DPI 布局](docs/preview-dpi.png)

## 使用

1. 运行 `AetherPilot.exe`（会自动请求管理员权限；**不要**放在游戏目录里）。
2. 首次运行在底部 **关于** 页点 **更改路径** 指定游戏（通常会自动从注册表找到）。
3. 在 **首页** 调好目标帧率并点 **启动游戏**；首页向下滚动即可随时切换各功能开关。解锁器需保持运行（最小化到托盘即可）。
4. 自动拾取配置：**拾取** 页向下滚动到「拾取名单」，即可在软件内修改黑名单预设 1/2/3、切换白名单模式并编辑白名单物品，点「保存名单」约 1 秒内生效；页面会自动打开插件实际读取的配置文件（存在 `Autopickup.ini` 时优先它，否则为 `config.ini`）。下方的「临时黑名单」可查看被游戏临时屏蔽的物品数量并一键清空 `Autopickup.black`。

运行环境：Windows 10/11 x64，[.NET Desktop Runtime 8.0](https://dotnet.microsoft.com/download/dotnet/8.0)。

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

命令行：`AetherPilot.exe --extract-plugins` 只释放插件与默认配置后退出（成功 0 / 失败 1）。

## 从旧版本迁移

- 旧版配置文件 `fps_config.json` 会被自动读取（保存后写入 `aetherpilot.json`）。
- 旧版部署的 `Autopickup\config.ini` 可复制到 `plugins\Autopickup\config.ini` 以保留自定义配置；若目录里已有 `Autopickup.ini`（插件优先读取的文件），本程序也会自动改用它，不会误写 `config.ini`。
- 原版 `unlockfps_nc.exe` / `UnlockerStub.dll` 可删除，由本程序替代。

## 构建

要求：Visual Studio 2022 生成工具（勾选“使用 C++ 的桌面开发”）+ .NET SDK 8 或更新。

```bat
build_all.bat            :: Release：Autopickup → UnlockerStub → dotnet publish → dist\AetherPilot.exe
build_all.bat ReleaseMin :: 精简版（自动拾取等内置功能保留）
```

分步：

```bat
call "C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\VC\Auxiliary\Build\vcvars64.bat"
msbuild Autopickup\Autopickup.vcxproj /p:Configuration=Release /p:Platform=x64 /nr:false /nologo /v:m
msbuild UnlockerStub\UnlockerStub.vcxproj /p:Configuration=Release /p:Platform=x64 /nr:false /nologo /v:m
dotnet publish AetherPilot\AetherPilot.csproj -c Release -r win-x64 -f net8.0-windows --self-contained false -p:PublishSingleFile=true -p:PublishReadyToRun=false -o dist
```

插件自测：`Autopickup\run_tests.bat`（离线单元测试 90 项 + 模拟游戏端到端 18 项，含 UTF-8 中文名单、mtime 热重载与 `Autopickup.black` 清空重载验证）。

目录结构：

```
AetherPilot.sln
AetherPilot\        C# WinForms 主程序（Controls 自绘控件 / Service / Model / Utility / Resources 多语言资源）
UnlockerStub\       C++ 帧率 stub（共享内存 IPC + PatternScan hook）
Autopickup\         C++ 自动拾取插件源码与自测（src / tests / Autopickup.vcxproj / build.bat / run_tests.bat）
docs\               界面预览图
build_all.bat       一键构建脚本
README-FUSED.md     融合/逆向重建的详细工程说明
```

## 说明与限制

- 本工程的界面与自动拾取部分为**逆向重建**实现：`Autopickup` 的特征码/偏移仅对重建时对应的游戏版本有效，游戏更新后可能失效；尚未在真实游戏环境完整实测，请自行评估风险。
- 自动拾取属于第三方插件行为。原版仅承诺“只用 FPS 解锁”的低风险，开启自动拾取的风险由使用者自行承担。
- 文中的 “Genshin / 原神” 仅用于说明适用对象，本工具与米哈游无关。

## 致谢

- 帧率解锁核心来自 [34736384/genshin-fps-unlock](https://github.com/34736384/genshin-fps-unlock)（FPS Unlocker `unlockfps_nc` / UnlockerStub 的思路与实现）。
- 本仓库在其基础上融合了内置自动拾取插件、主界面开关与界面调整，并更名为 AetherPilot。

## 免责声明

1. 本项目为个人学习、技术研究与单机游戏体验优化用途的**开源、免费、非商业**项目，与米哈游 / HoYoverse、《原神》官方及其关联公司**没有任何关联、合作、授权或认可**。《原神》及相关名称、商标、版权归其权利人所有。
2. 本工具不提供游戏本体、不提供任何盗版或付费内容，不绕过游戏内购或付费机制；仅在本地向游戏进程注入帧率解锁模块与内置自动拾取插件，不收集、不上传任何用户数据。
3. 使用本工具可能违反游戏的服务条款（ToS），存在账号被警告、封禁或其他处罚的风险。**下载、安装或使用即表示你已了解并自愿承担全部风险与后果。**
4. 作者不对因使用或无法使用本工具而导致的任何直接或间接损失（包括但不限于账号处罚、数据丢失、设备或软件故障）承担责任。若不同意上述条款，请勿下载或使用。
5. 本仓库代码与二进制文件按“现状”提供，不作任何明示或暗示的担保。如权利人认为本项目侵犯其合法权益，请通过仓库 Issues 联系，作者将及时处理或删除相关内容。