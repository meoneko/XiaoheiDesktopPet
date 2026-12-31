---
status: accepted
---

# Dual-Stage Host Architecture & Portable Distribution

We host the **Desktop Stage** (native 2D WPF) and the **Desk Stage** (3D Three.js via WebView2) in separate transparent windows backed by a single shared C# core, distributed as a portable folder (`XiaoheiDesktopPet.exe` + `Assets/`) rather than a single-file executable. The Desk Stage window is a **native window (a WinForms `Form` hosting a `CoreWebView2Controller`), not a WPF window**, and lives in its own project so the pet project keeps zero package references. The runtime moves to .NET 10 LTS before any local server ships, because .NET 8 support ended on 2026-11-10.

## Considered Options

- **Single WPF window with embedded WebView2**: Rejected because WPF `AllowsTransparency=true` breaks HWND airspace for WebView2 and forces WebView2 RAM overhead even when only the Desktop Stage is active.
- **Separate WPF window for the Desk Stage**: Rejected after a prototype on Windows 10. A plain WPF window strips `WS_EX_LAYERED`, so click-through fails; with `AllowsTransparency`, `WebView2` never receives clicks and `WebView2CompositionControl` cannot be dragged with `app-region`.
- **Full C# 3D rewrite (Silk.NET / MonoGame)**: Rejected due to prohibitive effort to replicate Three.js fur shaders, GLB rigs, and 3D desk/mini-game scenes.
- **Single-file `.exe` with runtime extraction**: Rejected because WebView2 requires real files on disk anyway, and a portable folder aligns with existing `custom_skins.json` and Character Packs.
- **Allowing the WebView2 package in the pet project**: Rejected because it weakens the existing architecture boundary test for every later dependency.

## Consequences

- Running **Desktop Only** (the default Stage Mode) never initializes WebView2, preserving low startup RAM.
- Switching to **Desk Only** or **Dual Stage** lazily creates the Desk Stage window and disposes it when turned off. Memory returns only after the browser process exits (0.5–2.6 s in the prototype), not instantly.
- Global input, the tray icon, and the runtime loop must move out of `MainWindow` first, or **Desk Only** cannot run without the Desktop Stage.
- Transparency uses `DwmEnableBlurBehindWindow` with an empty region plus a transparent `DefaultBackgroundColor`. Click-through toggles `WS_EX_TRANSPARENT | WS_EX_LAYERED`. "Only the pet receives clicks" needs the host to poll the cursor and ask the page for a hit test.
- One owner manages topmost order for both windows; the stages never raise themselves independently.
- Both stages share one C# host for global input, **Privacy Shield**, **Game Guard**, and **Companion Session** tracking.
- Verified on Windows 10 at 100% and 150%, on two monitors, beside the running Desktop Stage. The pet's process is system DPI aware, so the Desk Stage window must be created under a per-monitor (V2) thread context; otherwise it is blurred on a scaled monitor. Windows 11 was part of that gate until 2026-12-29; it was moved out because no machine was available. Windows 11 passed on 2026-12-31 at 100% and 125% on two monitors, transparency and click-through included.

Evidence: `docs/research/kurocat-dual-stage-migration-gaps.md`, sections A6, A7, B1, B2, B7, C4, C7.
