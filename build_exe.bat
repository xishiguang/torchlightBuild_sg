@echo off
chcp 65001 >nul
setlocal enabledelayedexpansion
cd /d "%~dp0"

echo ============================================
echo  编译当前项目并输出 exe 到桌面
echo  TorchlightBuild_sg / Release / win-x64 单文件
echo ============================================
echo.

where dotnet >nul 2>nul
if errorlevel 1 (
    echo [错误] 未找到 dotnet 命令，请先安装 .NET 8 SDK 并确保已加入 PATH。
    goto :fail
)

set "PROJ=src\TorchlightBuild.App\TorchlightBuild.App.csproj"
if not exist "%PROJ%" (
    echo [错误] 当前目录不是项目根目录，缺少 %PROJ%
    goto :fail
)

set "PUBDIR=%~dp0publish\singlefile"
if exist "%PUBDIR%" rmdir /s /q "%PUBDIR%"

echo [1/3] 正在编译并发布单文件 exe...
dotnet publish "%PROJ%" -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:DebugType=none -o "%PUBDIR%" -v:minimal
if errorlevel 1 (
    echo [错误] 编译失败，请查看上方错误信息。
    goto :fail
)

if not exist "%PUBDIR%\TorchlightBuild.App.exe" (
    echo [错误] 未生成 TorchlightBuild.App.exe。
    goto :fail
)

echo [2/3] 正在定位桌面路径...
for /f "usebackq delims=" %%D in (`powershell -NoProfile -Command "[Environment]::GetFolderPath('Desktop')"`) do set "DESKTOP=%%D"
if not defined DESKTOP set "DESKTOP=%USERPROFILE%\Desktop"

echo [3/3] 正在复制到桌面...
set "COPIED=0"
for /l %%i in (1,1,5) do (
    if "!COPIED!"=="0" (
        copy /y "%PUBDIR%\TorchlightBuild.App.exe" "%DESKTOP%\TorchlightBuild.App.exe" >nul 2>nul
        if not errorlevel 1 set "COPIED=1"
        if "!COPIED!"=="0" ping -n 2 127.0.0.1 >nul
    )
)
if "!COPIED!"=="0" (
    echo [错误] 复制失败（目标 exe 可能正在运行，请先关闭程序后重试）：%DESKTOP%
    goto :fail
)

echo.
echo [完成] %DESKTOP%\TorchlightBuild.App.exe
pause
exit /b 0

:fail
echo.
echo 编译未完成，请修复后重试。
pause
exit /b 1
