@echo off
setlocal enabledelayedexpansion
cd /d "%~dp0"

set "MSBUILD="
set "VSTEST="
set "VSWHERE=%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe"
if not exist "%VSWHERE%" set "VSWHERE=%ProgramFiles%\Microsoft Visual Studio\Installer\vswhere.exe"
if exist "%VSWHERE%" (
    for /f "usebackq delims=" %%i in (`"%VSWHERE%" -latest -products * -requires Microsoft.Component.MSBuild -find MSBuild\**\Bin\MSBuild.exe 2^>nul`) do set "MSBUILD=%%i"
    for /f "usebackq delims=" %%i in (`"%VSWHERE%" -latest -products * -find **\TestWindow\vstest.console.exe 2^>nul`) do set "VSTEST=%%i"
)

if not defined MSBUILD for /d %%a in ("%ProgramFiles%\Microsoft Visual Studio\*") do for /d %%b in ("%%~a\*") do if exist "%%~b\MSBuild\Current\Bin\MSBuild.exe" set "MSBUILD=%%~b\MSBuild\Current\Bin\MSBuild.exe"
if not defined VSTEST for /d %%a in ("%ProgramFiles%\Microsoft Visual Studio\*") do for /d %%b in ("%%~a\*") do if exist "%%~b\Common7\IDE\CommonExtensions\Microsoft\TestWindow\vstest.console.exe" set "VSTEST=%%~b\Common7\IDE\CommonExtensions\Microsoft\TestWindow\vstest.console.exe"
if not defined VSTEST for /d %%a in ("%ProgramFiles(x86)%\Microsoft Visual Studio\*") do for /d %%b in ("%%~a\*") do if exist "%%~b\Common7\IDE\CommonExtensions\Microsoft\TestWindow\vstest.console.exe" set "VSTEST=%%~b\Common7\IDE\CommonExtensions\Microsoft\TestWindow\vstest.console.exe"

if not defined MSBUILD (
    echo [ERROR] MSBuild.exe not found.
    exit /b 1
)
if not defined VSTEST (
    echo [ERROR] vstest.console.exe not found.
    exit /b 1
)

echo [1/3] Building PCLLK.Tests...
"%MSBUILD%" "PCLLK.Tests\PCLLK.Tests.csproj" /t:Restore;Build /p:Configuration=Release /p:NuGetAudit=false /m
if errorlevel 1 exit /b 1

echo [2/3] Running unit tests...
"%VSTEST%" "PCLLK.Tests\bin\PCLLK.Tests.dll"
if errorlevel 1 exit /b 1

echo [3/3] Checking en-US localization coverage...
powershell -NoProfile -ExecutionPolicy Bypass -File "scripts\check-localization.ps1" -Strict
if errorlevel 1 exit /b 1

echo ALL TESTS AND CHECKS PASSED.
exit /b 0
