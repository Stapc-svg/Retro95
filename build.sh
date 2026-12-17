#!/bin/sh
# Builds Retro95.exe on Linux/macOS with Mono's C# compiler, against the real .NET Framework 4.5
# reference assemblies (the same APIs Windows has). On Windows, use build.bat instead.
cd "$(dirname "$0")"
REF=/usr/lib/mono/4.5-api
mkdir -p build
mcs -langversion:5 -target:winexe -optimize+ -noconfig -nostdlib -sdk:4.5 \
  -lib:$REF -r:$REF/mscorlib.dll -r:$REF/System.dll -r:$REF/System.Core.dll \
  -r:$REF/System.Windows.Forms.dll -r:$REF/System.Drawing.dll -r:$REF/Microsoft.VisualBasic.dll -r:$REF/System.Management.dll -r:$REF/System.Data.dll -r:$REF/System.IO.Compression.dll -r:$REF/System.IO.Compression.FileSystem.dll \
  -r:lib/webview2/Microsoft.Web.WebView2.Core.dll -r:lib/webview2/Microsoft.Web.WebView2.WinForms.dll \
  -resource:lib/webview2/Microsoft.Web.WebView2.Core.dll,WebView2.Core.dll -resource:lib/webview2/Microsoft.Web.WebView2.WinForms.dll,WebView2.WinForms.dll \
  -resource:lib/webview2/x64/WebView2Loader.dll,WebView2Loader.x64.dll -resource:lib/webview2/x86/WebView2Loader.dll,WebView2Loader.x86.dll -resource:lib/webview2/arm64/WebView2Loader.dll,WebView2Loader.arm64.dll \
  -win32icon:retro95.ico -out:build/Retro95.exe src/*.cs

# The installer: Retro95-Setup.exe, with Retro95.exe and the README packed inside it.
python3 setup/makeres.py retro95.ico setup/setup.manifest build/setup.res
mcs -langversion:5 -target:winexe -optimize+ -noconfig -nostdlib -sdk:4.5 \
  -lib:$REF -r:$REF/mscorlib.dll -r:$REF/System.dll -r:$REF/System.Core.dll \
  -r:$REF/System.Windows.Forms.dll -r:$REF/System.Drawing.dll \
  -win32res:build/setup.res -resource:build/Retro95.exe,Retro95.exe -resource:README.md,README.md -resource:setup/logo.png,logo.png \
  -out:build/Retro95-Setup.exe setup/Setup.cs
