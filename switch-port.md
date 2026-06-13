# Celeste 64 — Nintendo Switch (Homebrew) Port

A port of *Celeste 64: Fragments of the Mountain* to **Nintendo Switch homebrew**,
built with **.NET NativeAOT** and the **devkitPro** toolchain. It runs as an `.nro`
launched from the Homebrew Menu — no jailbreak of the runtime, no official SDK, and
**no FMOD** (see *Audio* below).

## Status

- ✅ Boots and runs on real hardware (Atmosphère / hbmenu), performance comparable to desktop.
- ✅ Rendering via OpenGL ES 3.2 (switch-mesa / Tegra X1).
- ✅ Full input, with Nintendo A/B/X/Y button layout.
- ✅ Display resolution (docked/handheld), app icon.
- ✅ Save/load (Switch-safe file IO).
- ✅ Music + sound effects (reconstructed from the FMOD banks — see *Audio*).

## How it works (overview)

Celeste 64 is a C#/.NET 8 game on the **Foster** framework (SDL2 + OpenGL) with **FMOD**
for audio. Switch homebrew runs on Horizon OS via **libnx/newlib** — there is no .NET
runtime and no dynamic linker. The port bridges that gap:

- **NativeAOT** compiles the whole game (C# → native ARM64 `.o`). No CoreCLR/Mono needed.
- **devkitA64** links that object with **libnx** + the static NativeAOT runtime libs into
  an ELF, which `elf2nro` turns into an `.nro`.
- A **glibc→libnx shim layer** (`Switch/native/*.c`) provides the POSIX/glibc surface the
  .NET PAL expects (mmap, TLS, stat/dirent, dlopen/dlsym, path translation to `sdmc:`, etc.).
- **Foster** is built from a patched fork (the `Foster` git submodule): it requests a GLES
  context, statically links SDL2, and exposes its callbacks as `[UnmanagedCallersOnly]`
  function pointers (NativeAOT delegate-marshalling thunks need executable memory, which
  Switch's W^X forbids).
- **Audio** is reimplemented on **OpenAL + NVorbis** (FMOD is not available — see below).

## Prerequisites

- **.NET SDK 8.0.4xx** (NativeAOT ILC + objwriter cross-compiling to `linux-arm64`).
- **devkitPro** with **devkitA64**, plus these packages:
  ```
  dkp-pacman -S switch-dev switch-sdl2 switch-mesa switch-libopenal
  ```
  (provides libnx, `aarch64-none-elf-gcc`, SDL2, Mesa GLES, OpenAL, and `elf2nro`/`nacptool`).
- A POSIX shell (the build scripts are `bash`; on Windows use the devkitPro **msys2** shell
  or Git Bash). `ffmpeg`/`vgmstream` are only needed if you re-extract audio (see below).

## Building

The Foster fork lives as a git submodule, so clone recursively:

```bash
git clone --recursive -b switch-port https://github.com/delsonazevedo/Celeste64-Switch
cd Celeste64-Switch/Switch
DEVKITPRO=/opt/devkitpro bash build-switch.sh      # adjust DEVKITPRO for your install
```

`build-switch.sh` runs the full pipeline:

1. **NativeAOT ILC** — `dotnet publish -r linux-arm64 -p:PublishAot=true` produces the game
   `.o`. (The clang link step *fails on a non-Linux host — that is expected*; only the `.o`
   is needed; devkitA64 does the real link.)
2. **Foster native** — `build-foster.sh` compiles the submodule's `Platform/*.c` against
   switch-sdl2/switch-mesa into `libFosterPlatform.a`.
3. **Shims** — compiles `Switch/native/*.c`.
4. **Link** — devkitA64 links everything (custom `AOT_switch.ld`/`.specs`) → ELF → `.nro`.
5. **Package** — assembles the SD-card layout under `Switch/bin/SwitchRelease/switch/`.

Overrides: `DEVKITPRO=...` and `FOSTER_SRC=...` (defaults to the `Switch/Foster` submodule).

## Deploying to the Switch

Copy the `switch` folder to the **root of your SD card**:

```
SD:/switch/celeste64/
    Celeste64.nro
    Content/            (game assets, incl. Content/Audio/{music,sfx} OGGs)
    portable.txt
```

Launch from the Homebrew Menu.

---

## Audio: why FMOD doesn't work here, and what we do instead

**FMOD is closed-source middleware shipped as precompiled dynamic libraries** (`fmod.dll`,
`libfmod.so`, `libfmod.dylib`) — one per platform. On desktop the game loads them at runtime
via the OS dynamic linker, against the platform's C runtime and audio backend (WASAPI / ALSA /
CoreAudio). On **Switch homebrew none of that exists**:

- **There is no FMOD build for Switch homebrew.** FMOD's official Switch port is gated behind
  Nintendo's NDA (licensed developers only); it is not among the libraries this game ships.
- **The Linux ARM64 `libfmod.so` cannot be loaded or run on Horizon OS**, even though the CPU
  is the same ARM64:
  - the `.nro` is **statically linked** — there is **no dynamic linker** (`dlopen`) to load a `.so`;
  - the library targets **glibc** and makes **Linux syscalls**, while homebrew uses **newlib**
    on **Horizon OS** (different libc, different syscalls, different audio path).

  It's the same reason a Windows `.exe` won't run on Linux on the same CPU: same processor,
  different operating system. (Projects that *do* run FMOD on a Switch — e.g. via L4T/Ubuntu
  Linux — work because that's a full Linux environment with glibc and a dynamic linker, which
  is a completely different target from this homebrew port.)

**What this port does instead.** FMOD is replaced with **OpenAL** (devkitPro's
`switch-libopenal`, statically linked) for playback and **NVorbis** (a managed Vorbis decoder,
NativeAOT-friendly) for decoding. The audio content was **extracted from the game's FMOD banks**
(`Content/Audio/*.bank`): the embedded FSB5 streams are Vorbis, decoded with `vgmstream` and
re-encoded to OGG under `Content/Audio/music/` and `Content/Audio/sfx/<event path>.ogg`. At
runtime the backend (`Switch/Stubs/Audio*.cs`) maps each FMOD **event path** (e.g.
`event:/sfx/madeline/jump`) to its OGG and plays it through OpenAL (a voice pool for SFX, a
looping source for music; per-VCA music/SFX volume is honored).

### Audio limitations (consequences of not having FMOD)

FMOD events are an authored graph (sample selection, layering, parameters, randomized takes,
buses, mixer snapshots, tempo/timeline markers). The compiled banks only contain the raw
samples + a proprietary event graph we can't read, so the reconstruction is **by event name**
and necessarily loses some of FMOD's runtime behavior:

- **Event → sample mapping is heuristic.** All ~83 gameplay/UI events that have a matching
  sample are mapped; a few sounds simply have no distinct sample in the bank.
- **Single take per event.** FMOD randomizes between multiple takes (e.g. several skid/car
  variations); this port plays one fixed take, so there's less variety.
- **No mixer snapshots / ducking / buses.** Relative levels are approximated; some sounds are
  manually attenuated (e.g. the mountain ambience).
- **Audio is 2D.** FMOD's 3D positioning/attenuation is not reproduced — sounds play centered.
- **Music timeline beats are emulated.** FMOD fires beat callbacks from the music timeline,
  which drive the **cassette blocks** (they toggle on the beat). Without FMOD there are no
  timeline callbacks, so the beat is generated on a fixed timer (`Game.cs`, `SwitchBeatInterval`)
  — the puzzle works, but it isn't sample-accurately synced to the song.
- **Dialogue voice "blips" are not wired up.** The per-NPC voice takes (`baddy_*`, `theo_*`,
  `granny_*`, `vo_sign_*`) are driven by the dialogue system per character/conversation and are
  not mapped yet.

Re-extracting/adjusting audio is a runtime-only change (no rebuild): drop OGGs under
`Content/Audio/...` matching the event path, or re-encode at a different volume.

---

## Notes

- Switch-specific game-code tweaks are guarded by `#if SWITCH` (save IO, no `Process.Start`,
  the timer-driven cassette beat). The desktop build is unaffected.
- The Foster changes live in the **`Foster`** submodule (branch `switch-port`).
- The Celeste IP and everything under `Content/` are owned by
  [Maddy Makes Games, Inc](https://www.maddymakesgames.com/); this port redistributes only what
  the upstream repository already includes (plus audio derived from those same assets).
