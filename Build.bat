@echo off
setlocal
cd /d "%~dp0"

where dotnet >nul 2>&1
if errorlevel 1 (
    echo ERROR: .NET SDK 10 is required.
    set "BUILD_EXIT_CODE=1"
    goto :finish
)
for /f "tokens=1 delims=." %%V in ('dotnet --version') do set "SDK_MAJOR=%%V"
if not defined SDK_MAJOR (
    echo ERROR: Could not determine the installed .NET SDK version.
    set "BUILD_EXIT_CODE=1"
    goto :finish
)
if %SDK_MAJOR% LSS 10 (
    echo ERROR: .NET SDK 10 or newer is required.
    set "BUILD_EXIT_CODE=1"
    goto :finish
)

set "GAME_ROOT=..\.."
set "HARMONY_PATH=%GAME_ROOT%\..\..\workshop\content\294100\2009463077\1.7\Assemblies\0Harmony.dll"
set "FRAMEWORK_PATH=..\Lilly-Framework\Assemblies\Lilly.Framework.dll"

if not exist "%GAME_ROOT%\Assembly-CSharp.dll" (
    echo ERROR: Could not find "%GAME_ROOT%\Assembly-CSharp.dll".
    set "BUILD_EXIT_CODE=1"
    goto :finish
)
if not exist "%GAME_ROOT%\UnityStubs.dll" (
    echo ERROR: Could not find "%GAME_ROOT%\UnityStubs.dll".
    set "BUILD_EXIT_CODE=1"
    goto :finish
)
if not exist "%HARMONY_PATH%" (
    echo ERROR: Could not find "%HARMONY_PATH%".
    set "BUILD_EXIT_CODE=1"
    goto :finish
)
if not exist "%FRAMEWORK_PATH%" (
    echo ERROR: Could not find "%FRAMEWORK_PATH%". Clone Lilly-Framework beside this mod.
    set "BUILD_EXIT_CODE=1"
    goto :finish
)

for %%I in ("%FRAMEWORK_PATH%") do set "FRAMEWORK_ABSOLUTE=%%~fI"
dotnet build "Source\ScenarioEditorBulkSetup.csproj" --configuration Release --nologo "-p:FrameworkAssemblyPath=%FRAMEWORK_ABSOLUTE%"
set "BUILD_EXIT_CODE=%ERRORLEVEL%"
if "%BUILD_EXIT_CODE%"=="0" (
    if not exist "Assemblies\Lilly.ScenarioEditorBulkSetup.dll" (
        echo ERROR: Build succeeded but the expected DLL was not created.
        set "BUILD_EXIT_CODE=1"
    ) else (
        echo.
        echo Build succeeded: Assemblies\Lilly.ScenarioEditorBulkSetup.dll
    )
)

:finish
if not "%BUILD_EXIT_CODE%"=="0" echo Build failed with exit code %BUILD_EXIT_CODE%.
exit /b %BUILD_EXIT_CODE%
