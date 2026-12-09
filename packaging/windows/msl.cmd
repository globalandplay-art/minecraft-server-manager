@echo off
"%~dp0runtime\bin\java.exe" -jar "%~dp0MSL.jar" %*
exit /b %ERRORLEVEL%
