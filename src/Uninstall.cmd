@echo off
setlocal
set "root=%LOCALAPPDATA%\MipaoPet"
if not exist "%root%\Mipao.exe" exit /b 1
start "" /wait "%root%\Mipao.exe" --remove
if errorlevel 1 exit /b 1
cd /d "%LOCALAPPDATA%"
del /q "%root%\Mipao.exe"
if exist "%root%\Mipao.exe" (echo Please exit Mipao and retry. & pause & exit /b 2)
if exist "%root%\Tasks" rd "%root%\Tasks" 2>nul
(
 del /q "%root%\Uninstall.cmd"
 rd "%root%" 2>nul
 exit /b 0
)
