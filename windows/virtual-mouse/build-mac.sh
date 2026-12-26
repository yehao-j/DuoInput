#!/usr/bin/env bash
# Cross-build the optional x64 UMDF device from the Mac development host.
# See README.md for the WDK/SDK packages. No installer or signing on macOS.
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd)
out="$here/../../build/virtual-mouse"
root="${1:?Pass the directory containing the extracted NuGet packages}"
wdk="$root/microsoft.windows.wdk.x64/c"
sdk="$root/microsoft.windows.sdk.cpp/c"
libs="$root/microsoft.windows.sdk.cpp.x64/c/um/x64"
v=10.0.26100.0
mkdir -p "$out"
clang --target=x86_64-pc-windows-msvc -fms-compatibility-version=19.40 -fms-extensions \
    -D_WIN64 -D_AMD64_ -DWIN32_LEAN_AND_MEAN -DUNICODE -D_UNICODE \
    -D_WIN32_WINNT=0x0A00 -DNTDDI_VERSION=0x0A000008 \
    -DUMDF_VERSION_MAJOR=2 -DUMDF_VERSION_MINOR=15 -DUMDF_DRIVER=2 \
    -isystem "$wdk/Include/wdf/umdf/2.15" \
    -isystem "$sdk/Include/$v/shared" -isystem "$sdk/Include/$v/um" \
    -isystem "$wdk/Include/$v/shared" -isystem "$wdk/Include/$v/um" \
    -isystem "$wdk/Include/$v/km/crt" -isystem "$wdk/Include/$v/km" \
    -isystem "$sdk/Include/$v/ucrt" -O2 -c "$here/DuoMouse.c" -o "$out/DuoMouse.obj"
"${ZIG:-zig}" lld-link -dll -timestamp:0 -noentry -nodefaultlib -machine:x64 -subsystem:windows,10.0 \
    -dynamicbase -nxcompat -highentropyva -release -opt:ref -include:FxDriverEntryUm \
    "-out:$out/DuoMouse.dll" "$out/DuoMouse.obj" "$wdk/Lib/wdf/umdf/x64/2.15/WdfDriverStubUm.lib" \
    "-libpath:$libs" ntdll.lib kernel32.lib mincore.lib
cp "$here/DuoMouse.inf" "$out/"
