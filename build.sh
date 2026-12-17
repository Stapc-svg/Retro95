#!/bin/sh
# Builds Retro95.exe on Linux/macOS with Mono's C# compiler, against the real .NET Framework 4.5
# reference assemblies (the same APIs Windows has). On Windows, use build.bat instead.
cd "$(dirname "$0")"
REF=/usr/lib/mono/4.5-api
mkdir -p build
mcs -langversion:5 -target:winexe -optimize+ -noconfig -nostdlib -sdk:4.5 \
  -lib:$REF -r:$REF/mscorlib.dll -r:$REF/System.dll -r:$REF/System.Core.dll \
  -r:$REF/System.Windows.Forms.dll -r:$REF/System.Drawing.dll -r:$REF/Microsoft.VisualBasic.dll \
  -win32icon:retro95.ico -out:build/Retro95.exe src/*.cs
