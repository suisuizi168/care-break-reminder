@echo off
chcp 65001 >nul
setlocal
pushd "%~dp0" || exit /b 1
call Build.cmd Release
if errorlevel 1 goto failed
if not exist "dist" mkdir "dist" || goto failed
copy /b /y "bin\Release\友爱互助保养提醒小助手（关怀版）.exe" "dist\友爱互助保养提醒小助手（关怀版）.publish.tmp" >nul || goto failed
move /y "dist\友爱互助保养提醒小助手（关怀版）.publish.tmp" "dist\友爱互助保养提醒小助手（关怀版）.exe" >nul || goto failed
echo Published %CD%\dist\友爱互助保养提醒小助手（关怀版）.exe
popd
exit /b 0
:failed
echo Publish failed. If 友爱互助保养提醒小助手（关怀版）.exe is running, exit it from the tray before retrying.
popd
exit /b 1
