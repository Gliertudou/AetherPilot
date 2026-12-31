@echo off
chcp 65001 >nul
rem ============================================================================
rem  Autopickup\build.bat  ——  单独编译自动拾取插件（不经过解锁器主工程）
rem  产物：Autopickup\build\Release\Autopickup.dll
rem  说明：融合工程正式构建用根目录的 build_all.bat（走 MSBuild，直接输出到 AetherPilot\Resources\）
rem ============================================================================
setlocal
cd /d "%~dp0"

set "VCVARS=C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\VC\Auxiliary\Build\vcvars64.bat"
if not exist "%VCVARS%" set "VCVARS=C:\Program Files\Microsoft Visual Studio\2022\Community\VC\Auxiliary\Build\vcvars64.bat"
if not exist "%VCVARS%" set "VCVARS=C:\Program Files\Microsoft Visual Studio\2022\Professional\VC\Auxiliary\Build\vcvars64.bat"
if not exist "%VCVARS%" (
    echo [错误] 找不到 vcvars64.bat，请先安装 Visual Studio 2022 生成工具并勾选“使用 C++ 的桌面开发”。
    exit /b 1
)
call "%VCVARS%" >nul
if errorlevel 1 exit /b 1

if not exist "build\Release" mkdir "build\Release"
if not exist "build\obj\Release" mkdir "build\obj\Release"

cl /nologo /std:c++17 /utf-8 /MT /O2 /EHsc /W3 /DUNICODE /D_UNICODE /D_CRT_SECURE_NO_WARNINGS /LD ^
   src\dllmain.cpp src\config.cpp src\blacklist_file.cpp src\classifier.cpp ^
   src\hook_handler.cpp src\hook_engine.cpp src\x64_lde.cpp src\item_db_data.cpp src\bettergi_data.cpp ^
   /Fo:build\obj\Release\ /Fe:build\Release\Autopickup.dll ^
   /link /DLL /NOLOGO
if errorlevel 1 (
    echo [错误] 编译失败
    exit /b 1
)
echo [完成] 已生成 Autopickup\build\Release\Autopickup.dll
endlocal