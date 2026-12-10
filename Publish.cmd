@echo off
chcp 65001 >nul
setlocal
pushd "%~dp0" || exit /b 1
call Build.cmd Release
if errorlevel 1 goto failed
if not exist "dist" mkdir "dist" || goto failed
for %%R in (主机端 客机端) do (
    copy /b /y "bin\Release\提示喝水小助手(轻量版)-%%R.exe" "dist\提示喝水小助手(轻量版)-%%R.tmp" >nul || goto failed
)
for %%R in (主机端 客机端) do (
    move /y "dist\提示喝水小助手(轻量版)-%%R.tmp" "dist\提示喝水小助手(轻量版)-%%R.exe" >nul || goto failed
    echo Published "%CD%\dist\提示喝水小助手(轻量版)-%%R.exe"
)
popd
exit /b 0
:failed
echo Publish failed. Exit any running copy in dist and retry.
popd
exit /b 1
