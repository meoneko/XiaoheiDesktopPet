---
status: accepted
---

# C#-Owned Portable Persistence Over WebView2 Storage

Both the **Settings Store** (`Data/settings.json`) and **Progress Store** (`Data/progress.json`) are owned and persisted by the C# runtime core in a portable `Data/` directory next to the executable (falling back to `%LocalAppData%\XiaoheiDesktopPet\` if the app directory is read-only), rather than using WebView2 `localStorage` or IndexedDB. The Progress Store is split into **sections with exactly one writer each**, so the host counting keystrokes and an activity spending casts can never overwrite each other.

## Considered Options

- **WebView2 `localStorage` for Desk Activities**: Rejected because clearing WebView2 cache or moving the portable folder to another machine would wipe fishing inventory, aquarium state, piano history, and wardrobe unlocks.
- **Whole-file `save_progress` from the page**: Rejected because the host increments typing counts while the page spends casts, so the last writer would erase the other's change.

## Consequences

- Desk Activities read and persist state exclusively through the **Host Bridge** (`load_progress` / `save_progress`), one section at a time with a revision number. A save based on an old revision is rejected and answered with the current section.
- Balances are derived, not shared: the host owns casts earned, the fishing section owns casts spent.
- Files carry a schema version, are written to a temporary file and swapped in atomically, and keep one `.bak`. An unreadable file is set aside and the backup is loaded; a file from a newer version is never overwritten.
- The WebView2 user data folder is set explicitly under the same data root, because its default location beside the executable fails when that folder is read-only. It holds only disposable cache.
- One running instance per data root. The `--hook` relay is exempt.
- Copying the portable folder preserves all user settings, custom skins, Character Packs, and activity progress together. When the read-only fallback is in use, the settings window shows the real data location.

Evidence: `docs/research/kurocat-dual-stage-migration-gaps.md`, sections B10, C3.
