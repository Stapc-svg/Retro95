#!/bin/sh
# Builds and runs the self test (Linux: needs Mono and Xvfb).
cd "$(dirname "$0")/.."
REF=/usr/lib/mono/4.5-api
mkdir -p build
mcs -langversion:5 -target:exe -nowarn:1690,219,414,108 -noconfig -nostdlib -sdk:4.5 -main:Retro95.SelfTest \
  -lib:$REF -r:$REF/mscorlib.dll -r:$REF/System.dll -r:$REF/System.Core.dll \
  -r:$REF/System.Windows.Forms.dll -r:$REF/System.Drawing.dll -r:$REF/Microsoft.VisualBasic.dll -r:$REF/System.Management.dll -r:$REF/System.Data.dll -r:$REF/System.IO.Compression.dll -r:$REF/System.IO.Compression.FileSystem.dll \
  -r:lib/webview2/Microsoft.Web.WebView2.Core.dll -r:lib/webview2/Microsoft.Web.WebView2.WinForms.dll \
  -resource:lib/webview2/Microsoft.Web.WebView2.Core.dll,WebView2.Core.dll -resource:lib/webview2/Microsoft.Web.WebView2.WinForms.dll,WebView2.WinForms.dll \
  -resource:lib/webview2/x64/WebView2Loader.dll,WebView2Loader.x64.dll -resource:lib/webview2/x86/WebView2Loader.dll,WebView2Loader.x86.dll -resource:lib/webview2/arm64/WebView2Loader.dll,WebView2Loader.arm64.dll \
  -out:build/SelfTest.exe src/*.cs tests/SelfTest.cs || exit 1
xvfb-run -a mono --debug build/SelfTest.exe
