@echo off
chcp 65001 >nul
rem ============================================================================
rem  build_all.bat —— 一键构建融合工程
rem    1) Autopickup\Autopickup.vcxproj   -> AetherPilot\Resources\Autopickup.dll
rem    2) UnlockerStub\UnlockerStub.vcxproj -> AetherPilot\Resources\UnlockerStub.dll
rem    3) dotnet publish AetherPilot     -> dist\AetherPilot.exe（单文件，需 .NET 8 Desktop Runtime）
rem  用法：直接双击，或在命令行执行  build_all.bat  [Release|ReleaseMin]
rem  依赖：Visual Studio 2022 生成工具（使用 C++ 的桌面开发）+ .NET SDK 8 或更新
rem ============================================================================
setlocal
cd /d "%~dp0"

set "CONFIG=%~1"
if "%CONFIG%"=="" set "CONFIG=Release"

rem ---- 定位 vcvars64.bat ----
set "VCVARS="
for %%P in (
    "C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\VC\Auxiliary\Build\vcvars64.bat"
    "C:\Program Files\Microsoft Visual Studio\2022\Community\VC\Auxiliary\Build\vcvars64.bat"
    "C:\Program Files\Microsoft Visual Studio\2022\Professional\VC\Auxiliary\Build\vcvars64.bat"
    "C:\Program Files\Microsoft Visual Studio\2022\Enterprise\VC\Auxiliary\Build\vcvars64.bat"
) do if not defined VCVARS if exist %%P set "VCVARS=%%~P"
if not defined VCVARS (
    echo [错误] 找不到 vcvars64.bat，请先安装 Visual Studio 2022 生成工具并勾选“使用 C++ 的桌面开发”。
    exit /b 1
)

echo [1/3] 编译 Autopickup.dll ...
call "%VCVARS%" >nul
if errorlevel 1 exit /b 1
where msbuild >nul 2>nul
if errorlevel 1 (
    echo [错误] 找不到 msbuild.exe
    exit /b 1
)
msbuild Autopickup\Autopickup.vcxproj /p:Configuration=Release /p:Platform=x64 /nr:false /nologo /v:m
if errorlevel 1 (
    echo [错误] Autopickup 编译失败
    exit /b 1
)

echo.
echo [2/3] 编译 UnlockerStub.dll ...
msbuild UnlockerStub\UnlockerStub.vcxproj /p:Configuration=%CONFIG% /p:Platform=x64 /nr:false /nologo /v:m
if errorlevel 1 (
    echo [错误] UnlockerStub 编译失败
    exit /b 1
)
del /q AetherPilot\Resources\UnlockerStub.exp AetherPilot\Resources\UnlockerStub.lib 2>nul

echo.
echo [3/3] 发布 AetherPilot.exe ...
dotnet publish AetherPilot\AetherPilot.csproj -c %CONFIG% -r win-x64 -f net8.0-windows --self-contained false -p:PublishSingleFile=true -p:PublishReadyToRun=false -o dist
if errorlevel 1 (
    echo [错误] dotnet publish 失败
    exit /b 1
)
if not exist dist\AetherPilot.exe (
    echo [错误] 未生成 dist\AetherPilot.exe
    exit /b 1
)

echo.
echo [完成] 产物：dist\AetherPilot.exe（内置 Autopickup.dll 与默认 config.ini）
echo        如需预先解出插件，可运行： dist\AetherPilot.exe --extract-plugins
endlocal
