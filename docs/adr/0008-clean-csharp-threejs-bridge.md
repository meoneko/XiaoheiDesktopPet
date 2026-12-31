---
status: accepted
---

# Clean C# Host Bridge Over Tauri Shim

The **Desk Stage** uses a dedicated TypeScript entry point (`src/DeskStage.Web/src/deskMain.ts`) on top of the KuroCat engine and **Desk Activity** modules, communicating directly with C# via WebView2 `postMessage` and receiving all configuration from the C#-owned **Settings Store**. KuroCat source is vendored **as one cluster pinned to a single commit** (`b83b31b5febfc896e3abeb7834d82e9778f7d6a6`, v5.2.7), with our changes kept as a short, listed patch set.

## Considered Options

- **Tauri API shim wrapping upstream `main.ts`**: Rejected because upstream `main.ts` (513 KB) is heavily entangled with Tauri windowing, Android/Kylin branches, online plazas, and telemetry, creating unnecessary maintenance surface and split settings state.
- **Cherry-picking individual upstream modules**: Rejected because fishing, café, piano, and wardrobe reach into private fields of the engine, so mixing module versions breaks silently.

## Consequences

- Zero Rust or `@tauri-apps/*` packages anywhere in the repository. The core cat, keyboard, and wardrobe build without Tauri except for one dynamic import in `glbCharacter3d.ts` (GLB skin import), which the patch set removes. Piano and teaser wand carry more Tauri code and need their own patches.
- Modules that use `localStorage` (fishing, café, piano, knitting) are patched to use the **Progress Store** through the Host Bridge.
- Upstream updates move the whole pinned commit and reapply the patch set.
- Startup, shutdown, input forwarding, and synchronization from upstream `main.ts` are rewritten, not reused.
- BigFish and Naiwa are patched out of the bundle for licensing reasons; excluding them from the menu is not enough.
- The 3D cats are our own skin configurations kept outside the vendored source, so an upstream update does not touch them: `xiaohei` and `calico` are tuned by hand, and every other 2D skin is built from its colors.
- The page runs under a strict Content Security Policy whose only script exception is `'wasm-unsafe-eval'`, needed by the Meshopt model decoder.
- The page has no settings panel. Settings, menus, Companion Session badges, and audio stay native, so each exists once. The one exception, since 2026-12-31, is the sound of an open Desk Activity: upstream generates it in code, in step with the scene, so the page plays it at the effects channel's volume and mute.
- All Desk Activities are lazy-loaded chunks so initial Desk Stage boot stays fast.
- All UI controls use minimalist vector icons with a text label or shape, rather than Unicode emoji characters or color alone. This includes emoji hard-coded in vendored source.

Evidence: `docs/research/kurocat-dual-stage-migration-gaps.md`, sections A1, A2, A6, C4, C7.
