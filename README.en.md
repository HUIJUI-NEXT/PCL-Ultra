<div align="center">

<img src="docs/logo.png" width="120" alt="PCL Ultra logo" />

[![Organization](https://img.shields.io/badge/org-HuiJui--forge-2ea44f?logo=github&logoColor=white)](https://github.com/HuiJui-forge)
[![Telegram](https://img.shields.io/badge/Telegram-Group-26A5E4?logo=telegram&logoColor=white)](https://t.me/Huijui123)
[![Telegram](https://img.shields.io/badge/Telegram-Channel-26A5E4?logo=telegram&logoColor=white)](https://t.me/HuiJuiSU)
[![QQ](https://img.shields.io/badge/QQ%20Group-Join-12B7F5?logo=tencentqq&logoColor=white)](https://qm.qq.com/q/iEtfx0tE9W)
[![License](https://img.shields.io/badge/license-PCL%20Distribution%20License-orange)](LICENCE)
[![Release](https://img.shields.io/github/v/release/HuiJui-forge/PCL-Ultra?label=release&color=blue)](../../releases)
[![Platform](https://img.shields.io/badge/platform-Windows%2010%20%7C%2011-0078D6?logo=windows&logoColor=white)](#requirements)
[![.NET](https://img.shields.io/badge/.NET%20Framework-4.8-512BD4?logo=dotnet&logoColor=white)](#requirements)
[![VB.NET](https://img.shields.io/badge/VB.NET-WPF-512BD4?logo=visualstudio&logoColor=white)](https://learn.microsoft.com/dotnet/visual-basic/)
[![Docs](https://img.shields.io/badge/docs-5%20languages-8A2BE2)](#languages)
[![Last commit](https://img.shields.io/github/last-commit/HuiJui-forge/PCL-Ultra?label=last%20commit&color=green)](../../commits)

# PCL Ultra

**A Minecraft launcher rebuilt from the official PCL 2.14 source and deeply customized.**

Not a reskin — recompiled and modified at the source level.

[简体中文](README.md) · **English** · [日本語](README.ja.md) · [繁體中文](README.zh-TW.md) · [Русский](README.ru.md)

<a href="https://github.com/Meloong-Git/PCL">Upstream PCL</a> · <a href="../../issues">Report a bug</a> · <a href="../../issues/new">Request a feature</a> · <a href="../../releases">Changelog</a>

</div>

> **This translation is historical (2.0.0).** The current release is **2.1.9**; see [README.md](README.md) for the up-to-date project introduction and [docs/RELEASE-2.1.9.md](docs/RELEASE-2.1.9.md) for changes.

## Version 2.0.0

[Release and download](https://github.com/HuiJui-forge/PCL-Ultra/releases/tag/v2.0.0) · [Detailed notes](docs/RELEASE-2.0.0.md)

Local PNG/JPEG/GIF/MP4 wallpapers, persistent card/sidebar/title-bar opacity, material controls, embedded/system body fonts, portable appearance schemes, 160 searchable accent palettes, 120 entrance combinations, privacy-scoped diagnostics and hashed mod manifests. Modrinth batch downloads preview exact game/loader versions and required pinned dependencies, stage and verify hashes, then install without overwriting files.

The interface remains mainly Chinese. Full dark mode, live desktop blur, all-page redesign and complete game/login validation are not included. Screens below are historical; [current V2 control renders](docs/screenshots/v2) and [validation boundaries](docs/VALIDATION-2.0.md) take precedence.

![Glass dock — the text only turns dark where the slider covers it](docs/screenshots/screenshot-06-dock-cover.png)

---

## What is this

PCL Ultra is a deeply customized fork of [PCL](https://github.com/Meloong-Git/PCL) (Plain Craft Launcher):

- **All original features kept**: download, launch, instance management, mods, modpacks, resource packs, shaders…
- **Redesigned top-bar navigation**: a glass Dock — clickable, draggable, snap on release, pixel-accurate cover highlight
- **New Ultra panel**: theme, performance, proxy, custom background, account, network check, download boost
- **Global visual overhaul**: cards, lists, buttons, inputs, combo boxes, scrollbars
- **Theme system**: Default Blue / Cool Cyan / Warm Orange / Neutral

## Screenshots

| Launch page | Download page |
|---|---|
| ![Launch](docs/screenshots/screenshot-01-launch.png) | ![Download](docs/screenshots/screenshot-02-download.png) |

| Ultra panel | Settings |
|---|---|
| ![Ultra](docs/screenshots/screenshot-03-ultra.png) | ![Settings](docs/screenshots/screenshot-04-settings.png) |

| Dock (settled) | Dock (dragging · half covered) |
|---|---|
| ![Dock](docs/screenshots/screenshot-05-dock.png) | ![Dock cover](docs/screenshots/screenshot-06-dock-cover.png) |

## Features

### Glass Dock (top-bar navigation)

| Capability | Description |
|---|---|
| Glass capsule | A translucent glass bar embedded in the title bar, with outline, top highlight and cool shadow |
| Layered thumb | Gradient fill + top gloss + thin border + cool shadow; the background shows through |
| Pixel-accurate cover highlight | Text turns dark only where the thumb actually covers it — not whole-item pre-coloring |
| Click to switch | Click any item to navigate |
| Drag to follow | Hold the thumb and drag; it follows the pointer |
| Snap on release | Snaps to the nearest item and switches; works even past both ends of the Dock |
| Safe fallback | Everything is wrapped in `Try`; any failure restores the original navigation without crashing or blanking |
| Page sync | Navigating by back button or other means updates the thumb automatically |

Implementation: every item stacks two layers (white text + dark text); the dark layer is clipped by
the thumb's rectangle and updated every frame; the text layer sits above the thumb, so covered
parts turn dark while the rest stays white.

### Ultra panel

- Hexagon power radar + data band (instances / mods / Java / score)
- Four-way network check (Cloudflare / Modrinth / Mojang / BMCLAPI)
- Download boost (threads / source / rate limit)
- Theme switch, launcher proxy, account, custom background
- "Zako language" skin layer (reversible, persisted)

### Global visuals

- Cards: radius 12, subtle vertical gradient, 1px border, staggered fade-in
- List rows: height 70, 54px icon radius 10, inset hover capsule
- Buttons / inputs / combo boxes / scrollbars: radius 7 / 6 / 8 / 4
- Motion tokens: six durations + three easings

## Requirements

| Item | Requirement |
|---|---|
| OS | Windows 10 / 11 (x64) |
| Runtime | .NET Framework 4.8 (bundled with Win10/11) |
| Build | Visual Studio 2022/2026 (.NET desktop workload) + .NET SDK |

## Download

Get `PCL-Ultra-<version>.zip` from [Releases](../../releases), extract it and run `PCL Ultra.exe`.

## Build from source

```powershell
# 1. Restore PCLCS dependencies
dotnet restore PCLCS\PCLCS.csproj

# 2. Build the main project with MSBuild
msbuild "Plain Craft Launcher 2\Plain Craft Launcher 2.vbproj" -p:Configuration=Release

# 3. Output
# "Plain Craft Launcher 2\bin\PCL Ultra.exe"
```

> `MeloongCore` is a submodule (see `.gitmodules`); this repo already contains its source.
> To update it separately, clone https://github.com/Meloong-Git/MeloongCore .

## Project layout

```
├─ Plain Craft Launcher 2/     # main project (VB.NET / WPF)
│  ├─ Controls/                # custom controls (incl. UltraDock.vb)
│  ├─ Pages/                   # pages
│  ├─ Modules/                 # modules (incl. ModUltra*.vb)
│  └─ ...
├─ PCLCS/                      # C# helper library
├─ MeloongCore/                # upstream shared library
├─ patches/                    # upstream version patches
└─ docs/screenshots/           # screenshots
```

## Technical notes

- **Icons**: system `Segoe Fluent Icons` (fallback `Segoe MDL2 Assets`) vector glyphs — no hand-written paths.
- **About ModernWpf**: its `SymbolIcon` is exactly those system icon fonts; pulling in a 7.5 MB dll and
  merging its resource dictionaries would take over app-wide control styles. So we only adopt the
  system icon font + Fluent easing curves, with no runtime dependency.
- **Why a custom container**: no existing UI library offers a "capsule inside a 48px title bar" —
  HandyControl has no segmented control, Wpf.Ui requires net6+, and ModernWpf's NavigationView is sidebar-level.

## Known limitations

- No dark theme yet (requires rebuilding the semantic palette)
- Per-page layout rework is not fully complete
- Account manager is view-level; no add/edit/delete or instance binding
- Microsoft login needs your own Client ID; CurseForge needs your own API key (upstream open-source limits)
- The "hide features" setting does not hide Dock items (off by default)

## Community

- Telegram group: https://t.me/Huijui123
- Telegram channel: https://t.me/HuiJuiSU
- QQ group (beta feedback): https://qm.qq.com/q/iEtfx0tE9W
- GitHub Issues: [report here](../../issues)

## Languages

- [简体中文](README.md)
- [English](README.en.md)
- [日本語](README.ja.md)
- [繁體中文](README.zh-TW.md)
- [Русский](README.ru.md)

## Credits & license

- Upstream: [Meloong-Git/PCL](https://github.com/Meloong-Git/PCL) (see [LICENCE](LICENCE))
- Dependency: [Meloong-Git/MeloongCore](https://github.com/Meloong-Git/MeloongCore)
- Icon fonts: `Segoe Fluent Icons` / `Segoe MDL2 Assets` (Windows system fonts)
- This fork: [HuiJui-forge](https://github.com/HuiJui-forge)

Licensed under the upstream license (see [LICENCE](LICENCE)). PCL copyright belongs to its original authors.
