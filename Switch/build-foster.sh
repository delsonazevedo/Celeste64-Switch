#!/usr/bin/env bash
# Build Foster's native platform layer (FosterPlatform) as a static aarch64 archive
# for Nintendo Switch homebrew, using devkitA64 + devkitPro's switch-sdl2 / switch-mesa.
#
# Requires the Foster source checked out at the commit that matches the FosterFramework
# 0.1.18-alpha nuget: 351d20640cb6d6323a1490fa5f5254b8269f783c
#   git clone https://github.com/FosterFramework/Foster && git checkout 351d206...
set -e

DEVKITPRO=${DEVKITPRO:-/c/devkitpro}
# Defaults to the 'Foster' git submodule next to this script; override with FOSTER_SRC=...
FOSTER_SRC=${FOSTER_SRC:-$(cd "$(dirname "$0")" && pwd)/Foster/Platform}
GCC="$DEVKITPRO/devkitA64/bin/aarch64-none-elf-gcc.exe"
AR="$DEVKITPRO/devkitA64/bin/aarch64-none-elf-ar.exe"
ARCH="-march=armv8-a+crc+crypto -mtune=cortex-a57 -mtp=soft -ftls-model=local-exec"

OUT="$(cd "$(dirname "$0")" && pwd)/native"
OBJ="$OUT/foster-obj"
mkdir -p "$OBJ"

INC="-I$FOSTER_SRC/include -I$FOSTER_SRC/src \
  -isystem $DEVKITPRO/libnx/include \
  -I$DEVKITPRO/portlibs/switch/include \
  -I$DEVKITPRO/portlibs/switch/include/SDL2"
DEF="-DFOSTER_OPENGL_ENABLED -D__SWITCH__ -DSDL_MAIN_HANDLED"   # OpenGL backend, no D3D11

# D3D11 source is Windows-only (#ifdef _WIN32) so it compiles empty; we skip it.
for f in foster_platform foster_image foster_renderer foster_renderer_opengl; do
  echo "  CC $f.c"
  "$GCC" $ARCH -c -O2 $DEF $INC -o "$OBJ/$f.o" "$FOSTER_SRC/src/$f.c"
done

rm -f "$OUT/libFosterPlatform.a"
"$AR" rcs "$OUT/libFosterPlatform.a" "$OBJ"/*.o
echo "Built $OUT/libFosterPlatform.a"
