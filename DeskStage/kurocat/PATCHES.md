# Vendored KuroCat cluster

Upstream: <https://github.com/qianyiai/KuroCat> at commit
`b83b31b5febfc896e3abeb7834d82e9778f7d6a6` (v5.2.7), MIT, see `LICENSE`.

`src/` holds only the files the 3D cat, its keyboards and its wardrobe need, at their upstream
paths. Every other file of the cluster is upstream's, unchanged. Our own code, the cats'
configurations included, lives in `../src/`.
Nothing imports `wardrobeAccessories.ts` yet, so `../tsconfig.json` names it to keep it type-checked. The import commit holds the untouched files and the
next commit the patches, so `git diff` between them is the patch set.

To move to a newer upstream commit: copy the same files, restore the stubs below, reapply the
patches, then run `npm test`, `npm run build` and `dotnet test`.

## Stubs: our files standing where an upstream module is not bundled

| File | Replaces | Why |
|---|---|---|
| `audio.ts` | The whole audio engine and its MP3 and sample files | The page is silent (ADR-0008) and the sounds have no known origin |
| `i18n.ts` | Translation loader and ten locale catalogs | Interface text is Vietnamese only |
| `nightLamp3d.ts` | Night lamp | Out of scope; only its type is left |
| `catEngine.ts` | The 2D engine | Only three of its types are used |
| `plazaCharacter3d.ts` | Skins Plaza characters and `glbCharacter3d.ts` | Out of scope; GLB import was the Tauri import |
| `sprite2dCharacter3d.ts` | 2D sprite characters and the BigFish artwork | Out of scope, and licensing |
| `siameseHandover.ts` | The film between upstream cats and its artwork | Not offered: our two cats never start it |
| `fishing2dCrown.ts`, `fishingCatches3d.ts`, `coopFishModelsB.ts` | Fishing crowns | Fishing is a later milestone |

A tail poked three times still makes the cat cross, without the upstream mouth movement, which
followed the missing yowl.

## Patches

| # | Files | Change | Why |
|---|---|---|---|
| 1 | `catEngine3d.ts` | Remove the Naiwa loader and factory; `ensureCustomAdapterLoaded` does nothing | Licensing: the Naiwa module and assets are not bundled |
| 2 | `catEngine3d.ts` | Always use the engine's own no-op night lamp, import its type only | Out of scope |
| 3 | `catSkins.ts` | Remove `DEFAULT_BUILTIN_CATS` | Holds BigFish and Naiwa, Chinese names and emoji; nothing reads it |
| 4 | `catEngine3d.ts`, `catNameTag.ts`, `tailKeyTypes.ts`, `treatTypes.ts`, `wardrobeAccessories.ts` | Chinese and English interface text in Vietnamese; upstream authors, descriptions and tags emptied | Interface text is Vietnamese only |
| 5 | `catEngine3d.ts`, `treatTypes.ts`, `wardrobeAccessories.ts` | Remove emoji, also from comments | No emoji anywhere |
| 6 | `keyboardLayout.ts`, `macbookLayout.ts`, `macbookLegend.ts` | Key symbols the app counts as emoji become words (`ctrl`, `alt`, `opt`, `cmd`, `caps`, `delete`, `menu`) or a plain arrow, also in comments; the variation selector after the return arrow and the MacBook legend's symbol table are emptied out | No emoji anywhere (story 35) |
| 7 | `knittingState.ts` | Loading gives the defaults and saving does nothing | No `localStorage`; the host owns persistence, and knitting arrives with a later milestone |
| 8 | `catEngine3d.ts`, `furShader3d.ts` | Remove Chinese quotes from comments, most of them inside shader source strings | Those in shader strings ship in the bundle |
| 9 | `catEngine3d.ts` | A `hitTargets` getter gives the scene, the camera and the desk group | The window takes clicks only where the cat or the desk is drawn; the engine's own hit tests know neither the desk, the mouse nor the paws |

The engine still compares skin ids with `naiwa` and `dafeiyu`. Our skin ids never equal either, and no model, picture, sound or code of those characters is bundled.
