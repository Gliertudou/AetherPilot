@echo off
chcp 65001 >nul
rem ============================================================================
rem  Autopickup\run_tests.bat  ——  自动拾取插件的两套自测（不经过解锁器主工程）
rem    1) tests\test_main.cpp  离线单元测试（LDE / Hook 引擎 / 配置 / 分类 / 黑名单）
rem    2) tests\mock_game.cpp  “模拟游戏”端到端：加载 Autopickup.dll 验证钩子/拾取/限流/拉黑/卸载
rem ============================================================================
setlocal
cd /d "%~dp0"

call build.bat
if errorlevel 1 exit /b 1

set "VCVARS=C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\VC\Auxiliary\Build\vcvars64.bat"
if not exist "%VCVARS%" set "VCVARS=C:\Program Files\Microsoft Visual Studio\2022\Community\VC\Auxiliary\Build\vcvars64.bat"
if not exist "%VCVARS%" set "VCVARS=C:\Program Files\Microsoft Visual Studio\2022\Professional\VC\Auxiliary\Build\vcvars64.bat"
call "%VCVARS%" >nul
if errorlevel 1 exit /b 1

if not exist "build\tests" mkdir "build\tests"
set "SRC=src\config.cpp src\blacklist_file.cpp src\classifier.cpp src\hook_handler.cpp src\hook_engine.cpp src\x64_lde.cpp src\item_db_data.cpp src\bettergi_data.cpp"
set "FLAGS=/nologo /std:c++17 /utf-8 /MT /EHsc /W3 /DUNICODE /D_UNICODE /D_CRT_SECURE_NO_WARNINGS"

echo.
echo ===== [1/2] 离线单元测试 =====
cl %FLAGS% tests\test_main.cpp tests\test_globals.cpp %SRC% /Fo:build\tests\ /Fe:build\test_autopickup.exe /link /SUBSYSTEM:CONSOLE /NOLOGO
if errorlevel 1 exit /b 1
build\test_autopickup.exe
if errorlevel 1 exit /b 1

echo.
echo ===== [2/2] 模拟游戏端到端测试 =====
cl %FLAGS% tests\mock_game.cpp /Fo:build\tests\ /Fe:build\mock_game.exe /link /SUBSYSTEM:CONSOLE /NOLOGO
if errorlevel 1 exit /b 1
build\mock_game.exe
if errorlevel 1 exit /b 1
echo.
echo [全部通过]
endlocal