[![GitHub Release](https://img.shields.io/github/v/release/ConConner/MAGE-Themes?style=flat-square&label=Version)](https://github.com/ConConner/MAGE-Themes/releases/latest) [![GitHub Downloads (all assets, all releases)](https://img.shields.io/github/downloads/ConConner/MAGE-Themes/total?style=flat-square&color=%25232ea043&label=Downloads)](https://github.com/ConConner/MAGE-Themes/releases/latest) [![Discord](https://img.shields.io/discord/675716572156788776?color=%2347a6ff&label=Dev.%20Discord&logo=Discord&logoColor=%23FFFFFF&style=flat-square)](https://discord.gg/YT6M2rAqqS) [![](https://img.shields.io/badge/Community-Metroid%20Construction-eb7f00?style=flat-square)](https://metroidconstruction.com/)

 # <img src="src/Mage.Desktop/Assets/Icons/mage.png" width="30"> MAGE Themes

<h1> 
 <p align=center> 
  <a href="https://github.com/ConConner/MAGE-Themes/releases/latest">
   Download
  </a>
 </p> 
</h1> 

**Metroid Advance Game Editor Themes**

Metroid Advance Game Editor (MAGE) is a comprehensive hacking utility for Metroid Fusion and Metroid Zero Mission originally created by [biosp4rk](https://github.com/biosp4rk). It is a .NET 3.0 application written in C#.  
MAGE Themes is a modification of the original MAGE 1.4 source code started by [ConConner](https://github.com/ConConner), introducing several bug fixes, quality of life improvements and entirely new features. It is a .NET 10.0 application.

Currently both versions are only compatible with the North American (U) version of each game.

MAGE (the original) is no longer being worked on. Issues should only be directed at MAGE Themes.

> **Cross-platform port.** This repository contains the cross-platform version of MAGE Themes: the Windows-only WinForms
> UI was ported to [Avalonia](https://avaloniaui.net/) so that the same editor now runs on **Windows, Linux and macOS**.
> File formats (ROM edits, `.proj` project files, bookmarks, themes, settings) are unchanged and compatible with the
> Windows version. Upstream links (releases, wiki, badges) below still point to the upstream project.

## Supported platforms

| OS | Architectures | Download |
|---|---|---|
| Windows 10 / 11 | x64, arm64 | `MAGEThemes-v<version>-win-x64.zip`, `-win-arm64.zip` |
| Linux (glibc, X11 or XWayland) | x64, arm64 | `MAGEThemes-v<version>-linux-x64.tar.gz`, `-linux-arm64.tar.gz` |
| macOS 12 or newer | Intel (x64), Apple Silicon (arm64) | `MAGEThemes-v<version>-osx-x64.app.zip`, `-osx-arm64.app.zip` |

The releases are **self-contained single-file builds**: you do **not** need to install the .NET runtime any more.

## Releases
Releases are created automatically when new features are available on the main branch.  
**[Download the latest version](https://github.com/ConConner/MAGE-Themes/releases/latest)** and pick the file for your system
(each release also has a `SHA256SUMS.txt`).

### Windows
Extract the zip and run `MAGE.exe`. If SmartScreen shows a warning, click *More info* → *Run anyway* (the executable is not signed).

### Linux
```sh
tar xzf MAGEThemes-v<version>-linux-x64.tar.gz
cd MAGEThemes-v<version>-linux-x64
chmod +x MAGE      # only needed if the executable bit got lost, e.g. when extracting with a file manager
./MAGE
```
MAGE needs a graphical session (X11, or Wayland through XWayland). On minimal installations a few common libraries may
be missing. If MAGE fails to start, install them with your package manager:

* Debian / Ubuntu: `sudo apt install libice6 libsm6 libx11-6 libfontconfig1 libicu-dev` (the ICU package may be called `libicu74`, `libicu72`, ...)
* Fedora: `sudo dnf install libICE libSM libX11 fontconfig libicu`
* Arch: `sudo pacman -S libice libsm libx11 fontconfig icu`

Optional: `paplay` or `aplay` (sound packs), `xdg-open` (opens the help in your browser). If you can not install ICU, run
MAGE with `DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1 ./MAGE`.

### macOS
Unzip `MAGEThemes-v<version>-osx-arm64.app.zip` (Apple Silicon) or `...-osx-x64.app.zip` (Intel) and move `MAGE.app` to
*Applications*. The app is **not notarized** (it is only ad-hoc signed), so Gatekeeper blocks it the first time with a
message like *"MAGE can't be opened because Apple cannot check it for malicious software"* or *"MAGE is damaged"*. Either

* remove the quarantine flag (works on every macOS version): `xattr -cr /Applications/MAGE.app`, then open it normally, or
* right-click (Control-click) `MAGE.app` → *Open* → *Open*, or on macOS 15 and newer: *System Settings* → *Privacy & Security* → *Open Anyway*.

The `...-osx-*.zip` files without `.app` in the name are the bare executable with its libraries for people who want to run
`./MAGE` from a terminal.

### Settings and data
Settings are stored in `%APPDATA%\MAGE-Themes` on Windows, `~/.config/MAGE-Themes` on Linux and
`~/Library/Application Support/MAGE-Themes` on macOS (older builds: `~/.config/MAGE-Themes`, read once). Set `MAGE_CONFIG_DIR` to use another folder.

## Popular Projects made with MAGE
Over the years, several large scale ROM-Hacks have been released that were created with MAGE.

### [Scrolls 6](https://metroidconstruction.com/hack.php?id=635)
Metroid: Scrolls 6 is an overhauled, open-ended hack of Metroid Zero Mission, featuring full graphical changes, an original soundtrack, and seven explorable areas. It includes unique content not typically found in other hacks.

<img src="https://metroidconstruction.com//files/hacks/635/LnV7rv3.png" alt="drawing" width="240"/> <img src="https://metroidconstruction.com//files/hacks/635/5Tb0roy.png" alt="drawing" width="240"/> <img src="https://metroidconstruction.com//files/hacks/635/yiyQHQn.png" alt="drawing" width="240"/>

### [Spooky Mission 2](https://metroidconstruction.com/hack.php?id=667)
This Metroid Zero Mission hack features an expansive, interconnected world with custom graphics, music, and boss encounters. It offers varied level design, challenging puzzles, and numerous secrets to discover, providing a significant amount of content beyond the original game.

<img src="https://metroidconstruction.com//files/hacks/667/spider.png" alt="drawing" width="240"/> <img src="https://metroidconstruction.com//files/hacks/667/bone.png" alt="drawing" width="240"/> <img src="https://metroidconstruction.com//files/hacks/667/frozen.png" alt="drawing" width="240"/>

### [Desolation](https://metroidconstruction.com/hack.php?id=732)
This Metroid Zero Mission hack boasts a massive, visually stunning world that blends diverse graphical assets. It features new upgrades, multiple endings, and a unique "True Ending" mode that drastically alters the progression path and item locations for subsequent playthroughs, offering significant replayability.

<img src="https://metroidconstruction.com//files/hacks/732/Ozo2c7HTpGE4fbu.png" alt="drawing" width="240"/> <img src="https://metroidconstruction.com//files/hacks/732/2sBvrgSMYU5ciXE.png" alt="drawing" width="240"/> <img src="https://metroidconstruction.com//files/hacks/732/AIfY5W2kXKezC8i.png" alt="drawing" width="240"/>

## Build instructions
You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) on Windows, Linux or macOS. From the repository root:
```sh
dotnet build MAGE.Crossplatform.sln -c Release   # build everything
dotnet run --project src/Mage.Desktop            # start MAGE from source
```

Publish a self-contained single-file build for one platform (`win-x64`, `win-arm64`, `linux-x64`, `linux-arm64`, `osx-x64`, `osx-arm64`;
any platform can be published from any host):
```sh
dotnet publish src/Mage.Desktop -c Release -r linux-x64 --self-contained -p:PublishSingleFile=true -o publish/linux-x64
```

To build the same archives that are attached to a release (zip / tar.gz, plus the macOS `.app` bundle) use the packaging
script (needs `bash`, `zip`, `tar` and the .NET SDK; run it with git-bash on Windows). The results end up in `artifacts/`:
```sh
build/package.sh 1.27.0                    # all platforms
build/package.sh 1.27.0 linux-x64 osx-arm64
```

### Running the tests
```sh
dotnet test MAGE.Crossplatform.sln -c Release
```
The UI tests use Avalonia.Headless and need no display on any platform. Tests that need a ROM skip themselves unless
`MAGE_TEST_ROM_ZM` points to a Metroid Zero Mission (USA) ROM (the tests work on a copy, the ROM itself is never modified):
```sh
MAGE_TEST_ROM_ZM="/path/to/Metroid - Zero Mission (USA).gba" dotnet test MAGE.Crossplatform.sln -c Release   # Linux / macOS
$env:MAGE_TEST_ROM_ZM = "C:\roms\Metroid - Zero Mission (USA).gba"; dotnet test MAGE.Crossplatform.sln -c Release   # PowerShell
```
Never commit ROMs or anything derived from them.

### Project structure
```
MAGE.Crossplatform.sln
src/Mage.Drawing    managed replacement for System.Drawing (Bitmap, Graphics, image codecs)
src/Mage.Core       ROM, game data, rooms, actions, compiling, settings ... everything without UI
src/Mage.Desktop    Avalonia UI (assembly name MAGE): windows, dialogs, controls, theming
tests/              xUnit tests (Drawing, Core, Desktop with Avalonia.Headless)
tools/Mage.Cli      small console tool for verification (load a ROM, render a room ...)
build/              packaging: package.sh, prepare-release.sh, macOS Info.plist + icon
docs/               PORTING.md (architecture and rules), PORT-STATUS.md, UI-API.md, WINDOW-PORTING.md
```
Read [docs/PORTING.md](docs/PORTING.md) before contributing to the code; it describes the architecture and conventions of the port.

### Releasing
Commits to `main` follow [Conventional Commits](https://www.conventionalcommits.org/). The *Semantic Release* workflow derives the next
version, updates `CHANGELOG.md` and the `<Version>` in `Directory.Build.props`, tags it, builds all packages and publishes the GitHub release.

## Known limitations
* Only **Metroid Zero Mission (U)** has been tested with the cross-platform build. Metroid Fusion (U) support is ported
  as is, but could not be tested.
* *Test room* / *Demo* / *Credits* start the emulator configured in *Options → Tools*. On Windows and Linux the emulator
  executable is started with the ROM as its argument, on macOS an `.app` bundle is started with `open -a <emulator>.app --args <rom>`.
  Starting emulators has only been exercised with test doubles on Linux and macOS so far; please report problems with your emulator and OS.
* The help is shown in your **system browser** (the documents are extracted to a folder in your local application
  data and opened from there), Avalonia has no embedded web view.
* Sound packs use `winmm` on Windows, `paplay` / `aplay` on Linux and `afplay` on macOS.
* The macOS and Windows builds are **not code signed / notarized**, see the first-run notes above.
* On Linux, native file dialogs and the look of the window depend on your desktop environment and display server
  (X11 / XWayland).
* The automatic update check only notifies you about new versions, it does not install them.

## Related Projects
- [MAGE](https://github.com/biosp4rk/mage-old) - The original source code of MAGE 1.4
- [Metroid - Zero Mission Decomp](https://github.com/metroidret/mzm) - A decompilation of Metroid Zero Mission
- [Metroid - Fusion Decomp](https://github.com/metroidret/mf) - A decompilation of Metroid Fusion
- [MZMR](https://github.com/biosp4rk/mzmr) - The Metroid Zero Mission Randomizer
- [MARS](https://github.com/MetroidAdvRandomizerSystem) - A Metroid Fusion Randomizer

## Credits
MAGE was created by [biosp4rk](https://github.com/biosp4rk). MAGE Themes is developed by [ConConner](https://github.com/ConConner)
and contributors. The cross-platform port is built on [Avalonia](https://avaloniaui.net/). MAGE Themes is released under the MIT [License](LICENSE).

#

For assistance and help regarding the ROM-Hack development using MAGE Themes, refer to the builtin help menu, [MAGE Themes Wiki](https://github.com/ConConner/MAGE-Themes/wiki), [MAGE 1.4 Docs](https://labk.org/mage/doc.html) or join the [Metroid Construction Community](https://metroidconstruction.com/) and [Discord](https://discord.gg/xDwaaqa)
