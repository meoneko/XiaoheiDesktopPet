# Vendored KuroCat cluster

Upstream: <https://github.com/qianyiai/KuroCat> at commit
`b83b31b5febfc896e3abeb7834d82e9778f7d6a6` (v5.2.7), MIT, see `LICENSE`.

`src/` holds only the files the 3D cat, its keyboards, its wardrobe and its activities need, at their upstream
paths. Every other file of the cluster is upstream's, unchanged. Our own code, the cats'
configurations included, lives in `../src/`.
The import commit holds the untouched files and the next commit
the patches, so `git diff` between them is the patch set.

To move to a newer upstream commit: copy the same files, restore the stubs below, reapply the
patches, then run `npm test`, `npm run build` and `dotnet test`.

## Stubs: our files standing where an upstream module is not bundled

| File | Replaces | Why |
|---|---|---|
| `audio.ts` | The whole audio engine and its MP3 and sample files | Only the open activity makes sound, in code of its own, and these files have no known origin |
| `piano/pianoStubs.ts` | The second performer (`pianoNaiwa3d.ts`), the result posters and the translations of piece names, for the piano stage | Out of scope, and licensing |
| `i18n.ts` | Translation loader and ten locale catalogs | Interface text is Vietnamese only |
| `nightLamp3d.ts` | Night lamp | Out of scope; only its type is left |
| `catEngine.ts` | The 2D engine | Only three of its types are used |
| `plazaCharacter3d.ts` | Skins Plaza characters and `glbCharacter3d.ts` | Out of scope; GLB import was the Tauri import |
| `sprite2dCharacter3d.ts` | 2D sprite characters and the BigFish artwork | Out of scope, and licensing |
| `siameseHandover.ts` | The film between upstream cats and its artwork | Not offered: our two cats never start it |
| `fishing2dCrown.ts` | The crowns drawn on the 2D engine | The 2D engine is not bundled; only the type of the crown variant is left |
| `coopFishModelsB.ts` | Models of the online co-op catches, their crown among them | Out of scope |
| `aquariumTypes.ts` | The aquarium state, species, their 2D tank and picture files | Upstream states no source for its picture files, so the pictures of the fishing cards are drawn in code. It also holds what the 3D tank needs: the twelve species with the treat a duplicate becomes, the day, sunset and night hours, and the words of the crab board. Upstream's state, storage and window are not bundled; the page derives the tank from the catches |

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
| 7 | `knittingState.ts` | Loading gives the defaults and saving does nothing | No `localStorage`; the host owns persistence, and the page hands the engine the stored time |
| 8 | `catEngine3d.ts`, `furShader3d.ts` | Remove Chinese quotes from comments, most of them inside shader source strings | Those in shader strings ship in the bundle |
| 9 | `catEngine3d.ts` | A `hitTargets` getter gives the scene, the camera and the desk group | The window takes clicks only where the cat or the desk is drawn; the engine's own hit tests know neither the desk, the mouse nor the paws |
| 10 | `fishingDesktop.ts`, `fishingTypes.ts` | No `localStorage`: upstream's progress store, save and load are removed | The host owns persistence |
| 11 | `fishingDesktop.ts`, `fishingTypes.ts`, `fishingCatches3d.ts` | Remove the ten online co-op catches; the odds of the other fifteen are untouched | Out of scope |
| 12 | `fishingDesktop.ts` | Remove the toolbar, its styles, the crown prompt, the menu commands, the rod and crown switches, the test fish picker and the aquarium button; export the catch table | The activity draws its own controls, and the wardrobe decides what is worn |
| 13 | `fishingDesktop.ts` | No keyboard controls, and no window drag | Typing is never a game control, and the window of an activity does not move |
| 14 | `fishingDesktop.ts` | A `paused` flag freezes the game, `hasCastOnLine` and `stop` give back a cast at every stage before its end, `refreshSound` applies the volume to what is sounding | No cast is lost to a pause or a close; sound follows the effects channel |
| 15 | `fishingDesktop.ts`, `fishingCatches3d.ts` | The sail has no KuroCat logo; emoji and Chinese are removed; the crab's board says it in Vietnamese | No emoji or foreign text, and the logo is not ours to use |
| 16 | `fishingDesktop.ts` | The camera looks higher and from a little further | The window is smaller than upstream's: ears and hats left its top when the cat jumps at a catch |
| 17 | `fishingDesktop.ts` | A fish of the tank gives no treat when it is caught; its duplicates are traded in the tank | Upstream's rule with an aquarium |
| 18 | `aquariumStudio/school.ts` | Remove the nine co-op species, their routes and the two-body swimming of the paired ones; labels take the Vietnamese name | Out of scope |
| 19 | `aquariumStudio/school.ts`, `reef.ts`, `ribbon.ts`, `stars.ts` | Species ids are plain text and come from the stub; the default language is Vietnamese; no Chinese in comments | The stub holds only the bundled species |
| 20 | `aquariumStudio/engine.ts` | The shadow under the tank is narrower than the view | It ended in a hard line at the window's edges |
| 21 | `aquariumStudio/garden.ts` | The shadows of the plants stay inside the glass | Past it they showed as grey streaks to the window's edges |
| 22 | `catCafeTypes.ts`, `catCafe3d.ts` | No `localStorage`: the café is given its state and says when to keep it; the day starts over through one `rollCafeDay` | The host owns persistence |
| 23 | `catCafeTypes.ts`, `catCafe3d.ts`, `catCafeLatteArt.ts` | Drink names, notes, the counter sign and every message in Vietnamese; emoji removed, the floating marks are drawn | No emoji or foreign text |
| 24 | `catCafeLatteArt.ts` | The online co-op painting is left out, and the undo shortcut with it | Out of scope; typing is never a control |
| 25 | `catCafe3d.ts` | A `paused` flag stops the brewing; a cup is on the tray in the state from the moment it counts; a worn head item hides the barista's beret; the upstream preview switches of the page address are removed | A fullscreen app pauses; no cup is lost to a close; the wardrobe decides what is on the head |
| 26 | `catCafeAudio.ts` | An ambience chosen while muted starts when the sound comes back | Sound follows the effects channel |
| 27 | `aquariumStudio/engine.ts`, `aquariumStudio/frameGate.ts` (our file) | The tank in its window draws 30 frames a second on average, counted from when each was due | Waiting 33 ms after each frame gave 16-23 a second on a 32 Hz display and would give 25 at 75 Hz |
| 28 | `teaserWandBT.ts` | A `maxSulkSec` setting ends a sulk after that many seconds of waving | A sulk grows with every new one and had no limit |
| 29 | `piano/pianoStage3d.ts` | Imports the stubs; no KuroCat logo on the fallboard; the Chinese skin name, emoji and note signs are replaced, floating notes are drawn in code | No foreign text or emoji, and the logo is not ours to use |
| 30 | `piano/pianoAudio.ts` | Loads only the classical, lyrical, virtuoso and lively packs; status text without Chinese or emoji | `featured` and `time-machine` have no cleared licence |
| 31 | `piano/pianoPieceMeta.ts`, `piano/piano*Scores.ts` | Eighteen pieces with Vietnamese or original titles and no vocal stems. `bumblebee` (no source of its own), `chopin-waltz-aminor` (no licence), `moonlight-3rd` (fan arrangement), `featured` and `time-machine` are left out; the other exports of the pack files and their Chinese comments are dropped | Only scores whose source states public domain, CC0 or CC BY |

`piano/` is upstream's 3D concert grand and its sound. `assets/audio/piano/` holds the 19 Salamander samples and their
`ATTRIBUTION.txt`. `catPianoDesktop.ts`, upstream's window and toolbar, is not bundled: `../src/activities/piano.ts` draws its own.

`catCafeDesktop.ts`, upstream's toolbar and menu, is not bundled: the activity draws its own controls.

`aquariumStudio/` is upstream's 3D tank: `engine.ts`, `school.ts`, `water.ts`, `garden.ts`, `atlantisCastle.ts`,
`reef.ts`, `ribbon.ts`, `stars.ts` and `model.ts`. Its demo page `main.ts` and `studio.css` are not bundled.

The engine still compares skin ids with `naiwa` and `dafeiyu`. Our skin ids never equal either, and no model, picture, sound or code of those characters is bundled.

`teaserWandBT.ts`, `pounceTrajectories.ts` and `teaserWandVfx.ts` are upstream's teaser wand. Its controller, which moves the window and polls the
system pointer, and `src-tauri/src/teaser_wand.rs`, which replaces the pointer, are not bundled: `../src/activities/wand.ts` does the
same sums inside the page and asks the host to move the window; the host draws the wand in a window that lets clicks through.
