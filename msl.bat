@echo off
setlocal
set "ROOT=%~dp0"
set "MSL_JAR=%ROOT%MSL.jar"
if not exist "%MSL_JAR%" set "MSL_JAR=%ROOT%app\build\libs\MSL.jar"

set "MSL_EXE=%ROOT%MSL.Desktop.exe"
if not exist "%MSL_EXE%" set "MSL_EXE=%ROOT%app\build\libs\MSL.Desktop.exe"
if not exist "%MSL_EXE%" set "MSL_EXE=%ROOT%windows-ui\publish\MSL.Desktop.exe"
if not exist "%MSL_EXE%" set "MSL_EXE=%ROOT%windows-ui\bin\Release\net8.0-windows\MSL.Desktop.exe"

if "%~1"=="" goto :launch_desktop
if /I "%~1"=="desktop" goto :launch_desktop
if /I "%~1"=="--data" (
    if "%~3"=="" goto :launch_desktop
    if /I "%~3"=="desktop" goto :launch_desktop
)

:launch_cli
if defined JAVA_HOME (
    "%JAVA_HOME%\bin\java.exe" -jar "%MSL_JAR%" %*
) else (
    java -jar "%MSL_JAR%" %*
)
exit /b %ERRORLEVEL%

:launch_desktop
if exist "%MSL_EXE%" (
    if defined JAVA_HOME (
        start "" "%MSL_EXE%" --jar "%MSL_JAR%" --java "%JAVA_HOME%\bin\java.exe" %*
    ) else (
        start "" "%MSL_EXE%" --jar "%MSL_JAR%" %*
    )
    exit /b 0
)
goto :launch_cli
