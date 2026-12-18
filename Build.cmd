@echo off
chcp 65001 >nul
setlocal
pushd "%~dp0" || exit /b 1
set "config=%~1"
if "%config%"=="" set "config=Release"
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
call :role 主机端 /define:HOST
if errorlevel 1 goto failed
call :role 客机端
set "result=%errorlevel%"
popd
exit /b %result%

:failed
popd
exit /b 1

:role
set "toastRefs="
if "%2"=="" set "toastRefs=/reference:System.Security.dll,System.Runtime.dll,System.Runtime.InteropServices.WindowsRuntime.dll,%WINDIR%\System32\WinMetadata\Windows.UI.winmd,%WINDIR%\System32\WinMetadata\Windows.Data.winmd,%WINDIR%\System32\WinMetadata\Windows.Foundation.winmd"
"%compiler%" /nologo /codepage:65001 /target:winexe /platform:anycpu %flags% %2 %toastRefs% /out:"bin\%config%\提示喝水小助手(精简)-%1.exe" /win32icon:"src\Assets\LanBell.ico" /reference:System.dll,System.Core.dll,System.Drawing.dll,System.Windows.Forms.dll,System.Web.Extensions.dll,System.Xml.dll /recurse:"src\*.cs"
if errorlevel 1 exit /b 1
echo Built bin\%config%\提示喝水小助手(精简)-%1.exe
exit /b 0
