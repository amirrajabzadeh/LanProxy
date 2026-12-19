@echo off
setlocal
cd /d "%~dp0\.."
if not exist bin mkdir bin
"%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /out:bin\MakeIcon.exe /r:System.Drawing.dll src\Logo.cs tools\MakeIcon.cs || exit /b 1
bin\MakeIcon.exe
