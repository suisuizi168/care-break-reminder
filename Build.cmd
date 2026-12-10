@echo off
chcp 65001 >nul
setlocal
pushd "%~dp0" || exit /b 1
set "config=%~1"
if "%config%"=="" set "config=Debug"
if /i "%config%"=="Debug" goto debug
if /i "%config%"=="Release" goto release
echo Usage: Build.cmd [Debug^|Release]
exit /b 2
:debug
set "config=Debug"
set "flags=/debug:full /optimize- /define:DEBUG;TRACE"
goto compile
:release
set "config=Release"
set "flags=/debug- /optimize+ /define:TRACE"
:compile
set "compiler=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%compiler%" set "compiler=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "bin\%config%" mkdir "bin\%config%"
"%compiler%" /nologo /codepage:65001 /target:winexe /platform:anycpu %flags% /out:"bin\%config%\友爱互助保养提醒小助手（关怀版）.exe" /win32icon:"src\Assets\LanBell.ico" /reference:System.dll,System.Core.dll,System.Drawing.dll,System.Windows.Forms.dll,System.Web.Extensions.dll,System.Xml.dll /recurse:"src\*.cs"
set "result=%errorlevel%"
if "%result%"=="0" echo Built bin\%config%\友爱互助保养提醒小助手（关怀版）.exe
popd
exit /b %result%
