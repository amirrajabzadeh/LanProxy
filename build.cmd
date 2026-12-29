@echo off
rem Builds the program and the installer with the C# compiler that ships with Windows. No downloads needed.
setlocal
cd /d "%~dp0"
if not exist dist mkdir dist
set CSC="%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /target:winexe /optimize+ /win32icon:assets\app.ico /win32manifest:app.manifest /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll

%CSC% /out:dist\LanProxy.exe /r:System.Security.dll /r:System.Web.Extensions.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll ^
  /resource:assets\fonts\Vazirmatn-Regular.ttf,Vazirmatn-Regular.ttf ^
  /resource:assets\fonts\Vazirmatn-Bold.ttf,Vazirmatn-Bold.ttf ^
  /resource:assets\app.ico,app.ico /resource:assets\photo.jpg,photo.jpg src\*.cs || exit /b 1

%CSC% /out:dist\LanProxy-Setup-2.0.0.exe ^
  /resource:dist\LanProxy.exe,LanProxy.exe /resource:assets\fonts\OFL.txt,OFL.txt setup\Setup.cs || exit /b 1
