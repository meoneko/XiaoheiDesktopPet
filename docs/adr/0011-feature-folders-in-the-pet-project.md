---
status: accepted
---

# Feature Folders in the Pet Project

The pet project had grown a `Services/` folder of 102 files, sorted by kind of class rather than by what the code is for, and its sources sat at the repository root among the other projects. We move every project under `src/` or `tests/`, and split the pet project into folders by feature, each with its own namespace: `Runtime`, `World`, `Characters`, `Companion`, `Connectors`, `Input`, `Desk`, `Audio`, `Tray`, `Settings`, `SettingsUi`, `Theme` and `Platform`.

The work lands in steps: the move under `src/` and `tests/` first, then the feature folders, the test folders, and last the rules below with the test that checks them.

Four rules hold between the folders, and a test checks them:

- `Platform` uses no other folder.
- `World` uses only `Platform`, `Characters`, `Audio` and `Settings`.
- Only `Runtime` uses `SettingsUi`.
- Only `Characters` and `Runtime` create or look up the character pack manager; everything else is handed it.

## Considered Options

- **Keep `Models`, `Services` and `UI`, with subfolders**: Rejected because one feature stays spread over three trees.
- **Each feature owns its settings page**: Rejected because `Settings` and nearly every feature would then depend on each other.
- **No dependency cycles at all**: Rejected because it needs interfaces that serve only the diagram.
- **One project per feature**: Rejected because folders and one test give the same guidance without more build files.

## Consequences

- Adding an option to a feature usually touches three folders: the feature, `Settings` and `SettingsUi`.
- `Settings` holds the value types of several features and the shared Vietnamese labels, so some cycles with it remain.
- Tests mirror the folders but keep the single namespace `XiaoheiDesktopPet.Tests`, because `XiaoheiDesktopPet.Tests.Companion` would hide `XiaoheiDesktopPet.Companion`.
- The web page of the Desk Stage lives in `src/DeskStage.Web/`. Its folder in the published app is still `DeskStage`.
- `Assets/`, `docs/` and the solution file stay at the root, where the pet and the Studio look for them in a development build.
