#!/usr/bin/env bash
# Celeste64 -> Nintendo Switch homebrew build pipeline (NativeAOT + devkitA64).
# Adapted from the ProjectZ.Switch (Zelda LADXHD) recipe for Foster Framework.
#
# Stages:
#   1. NativeAOT ILC: C# -> ARM64 object (link step fails on Windows, expected)
#   1b. Compile Foster native (FosterPlatform) -> libFosterPlatform.a   (run build-foster.sh)
#   2. Compile the glibc->libnx shims
#   3. Link everything with devkitA64 + custom specs/linker script -> ELF
#   4. elf2nro -> .nro
#   5. Assemble SD card package
set -e

DEVKITPRO=${DEVKITPRO:-/c/devkitpro}
GCC="$DEVKITPRO/devkitA64/bin/aarch64-none-elf-gcc.exe"
AR="$DEVKITPRO/devkitA64/bin/aarch64-none-elf-ar.exe"
TOOLS="$DEVKITPRO/tools/bin"
ARCH="-march=armv8-a+crc+crypto -mtune=cortex-a57 -mtp=soft -ftls-model=local-exec"

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
PROJ="$ROOT/Switch"
NATIVE="$PROJ/native"
NATIVE_DIR="$PROJ/obj/Release/net8.0/linux-arm64/native"
OUT="$PROJ/bin/SwitchRelease"
PKG="$OUT/switch/celeste64"

ILC="$HOME/.nuget/packages/runtime.linux-arm64.microsoft.dotnet.ilcompiler/8.0.25"
ILC_SDK="$ILC/sdk"
ILC_FW="$ILC/framework"

APP_NAME="Celeste 64"
APP_AUTHOR="Maddy Makes Games"
APP_VERSION="1.1.1"

mkdir -p "$OUT" "$NATIVE/obj"

echo "=== Stage 1: NativeAOT ILC (C# -> ARM64 .o) ==="
dotnet publish "$PROJ/Celeste64.Switch.csproj" -c Release -r linux-arm64 -p:PublishAot=true --nologo \
  || true   # the Windows clang link step is expected to fail; we only need the .o
[ -f "$NATIVE_DIR/Celeste64.Switch.o" ] || { echo "ERROR: ILC produced no object"; exit 1; }
echo "ILC ok: $NATIVE_DIR/Celeste64.Switch.o"

echo "=== Stage 1b: Foster native -> libFosterPlatform.a ==="
[ -f "$NATIVE/libFosterPlatform.a" ] || bash "$PROJ/build-foster.sh"

echo "=== Stage 2: compile shims ==="
INC="-isystem $DEVKITPRO/libnx/include -I$DEVKITPRO/portlibs/switch/include -D__SWITCH__"
"$GCC" $ARCH -c -O2 $INC -o "$NATIVE/obj/nativeaot_shims.o" "$NATIVE/nativeaot_shims.c"
"$GCC" $ARCH -c -O2        -o "$NATIVE/obj/crypto_stubs.o"   "$NATIVE/crypto_stubs.c"
"$GCC" $ARCH -c -O2 $INC   -o "$NATIVE/obj/dlsym_table.o"    "$NATIVE/dlsym_table.c"
echo "shims compiled"

echo "=== Stage 2b: compile compat stubs ==="
"$GCC" $ARCH -c -O2 -o "$NATIVE/obj/switch_compat_stubs.o" "$NATIVE/switch_compat_stubs.c"

echo "=== Stage 3: link with devkitA64 ==="
# Object order mirrors the proven Zelda recipe: shims first, then the game object.
"$GCC" $ARCH \
  -specs="$NATIVE/AOT_switch.specs" \
  -T "$NATIVE/AOT_switch.ld" \
  -Wl,--wrap=write -Wl,--wrap=main -Wl,--wrap=malloc -Wl,--wrap=calloc -Wl,--wrap=realloc \
  -Wl,--wrap=pthread_create -Wl,--wrap=RaiseFailFastException -Wl,--wrap=abort \
  -Wl,--wrap=glGetString -Wl,--wrap=SDL_GL_GetProcAddress \
  -Wl,--wrap=opendir -Wl,--wrap=SDL_PollEvent -Wl,--wrap=PalHijack \
  -o "$OUT/Celeste64.Switch.elf" \
  "$NATIVE/obj/nativeaot_shims.o" \
  "$NATIVE/obj/crypto_stubs.o" \
  "$NATIVE/obj/dlsym_table.o" \
  "$NATIVE/obj/switch_compat_stubs.o" \
  "$NATIVE_DIR/Celeste64.Switch.o" \
  "$NATIVE/libFosterPlatform.a" \
  "$ILC_SDK/libbootstrapper.o" \
  "$ILC_SDK/libRuntime.WorkstationGC.a" \
  "$ILC_SDK/libeventpipe-disabled.a" \
  "$ILC_SDK/libstdc++compat.a" \
  "$ILC_FW/libSystem.Native.a" \
  "$ILC_FW/libSystem.IO.Compression.Native.a" \
  -L"$DEVKITPRO/portlibs/switch/lib" \
  -L"$DEVKITPRO/libnx/lib" \
  -lSDL2 -lopenal -lEGL -lglapi -lGLESv2 -ldrm_nouveau \
  -lnx -lpthread -lstdc++ -lm -lz \
  -Wl,--allow-multiple-definition \
  -pie -Wl,--gc-sections -Wl,-z,norelro -Wl,--eh-frame-hdr
echo "linked: $OUT/Celeste64.Switch.elf"

echo "=== Stage 4: ELF -> NRO ==="
"$TOOLS/nacptool.exe" --create "$APP_NAME" "$APP_AUTHOR" "$APP_VERSION" "$OUT/game.nacp"
ICON=""
[ -f "$ROOT/icon.jpg" ] && ICON="--icon=$ROOT/icon.jpg"
[ -f "$PROJ/icon.jpg" ] && ICON="--icon=$PROJ/icon.jpg"
"$TOOLS/elf2nro.exe" "$OUT/Celeste64.Switch.elf" "$OUT/Celeste64.nro" --nacp="$OUT/game.nacp" $ICON
echo "created: $OUT/Celeste64.nro"

echo "=== Stage 5: assemble SD card package ==="
mkdir -p "$PKG"
cp -f "$OUT/Celeste64.nro" "$PKG/"
cp -rf "$ROOT/Content" "$PKG/Content"
: > "$PKG/portable.txt"
echo "DONE -> copy $OUT/switch/ to the SD card root"
