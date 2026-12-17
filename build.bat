@echo off
rem Builds Retro95.exe and its installer Retro95-Setup.exe with the C# compiler that is already part of Windows (.NET Framework 4.x).
rem No downloads or installs needed.
cd /d "%~dp0"
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
if not exist "%CSC%" (
  echo Could not find the .NET Framework C# compiler.
  pause
  exit /b 1
)
if not exist build mkdir build
"%CSC%" /nologo /target:winexe /optimize+ /win32icon:retro95.ico /out:build\Retro95.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:Microsoft.VisualBasic.dll /r:System.Management.dll /r:System.Data.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /r:lib\webview2\Microsoft.Web.WebView2.Core.dll /r:lib\webview2\Microsoft.Web.WebView2.WinForms.dll /resource:lib\webview2\Microsoft.Web.WebView2.Core.dll,WebView2.Core.dll /resource:lib\webview2\Microsoft.Web.WebView2.WinForms.dll,WebView2.WinForms.dll /resource:lib\webview2\x64\WebView2Loader.dll,WebView2Loader.x64.dll /resource:lib\webview2\x86\WebView2Loader.dll,WebView2Loader.x86.dll /resource:lib\webview2\arm64\WebView2Loader.dll,WebView2Loader.arm64.dll src\*.cs
if errorlevel 1 (
  echo.
  echo Build failed.
  pause
  exit /b 1
)
echo Built build\Retro95.exe

rem The installer: Retro95-Setup.exe, with Retro95.exe and the README packed inside it.
"%CSC%" /nologo /target:winexe /optimize+ /win32icon:retro95.ico /win32manifest:setup\setup.manifest /out:build\Retro95-Setup.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll /resource:build\Retro95.exe,Retro95.exe /resource:README.md,README.md /resource:setup\logo.png,logo.png setup\Setup.cs
if errorlevel 1 (
  echo.
  echo Building the installer failed.
  pause
  exit /b 1
)
echo Built build\Retro95-Setup.exe
