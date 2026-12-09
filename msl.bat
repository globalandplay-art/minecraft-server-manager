@echo off
setlocal
set "MSL_JAR=%~dp0MSL.jar"
if not exist "%MSL_JAR%" set "MSL_JAR=%~dp0app\build\libs\MSL.jar"
if defined JAVA_HOME (
    "%JAVA_HOME%\bin\java.exe" -jar "%MSL_JAR%" %*
) else (
    java -jar "%MSL_JAR%" %*
)
exit /b %ERRORLEVEL%
