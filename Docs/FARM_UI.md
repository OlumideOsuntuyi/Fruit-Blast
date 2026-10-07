# Farm UI, characters and audio cues

> **Update (1 Oct 2026):** the default look is now the Fruit Stand. See [FruitStand/README.md](FruitStand/README.md). This page describes the original round-3 structure, which still applies. `FarmTheme.style = Classic` brings back this look.

This update replaces the menus and panels with a code-built farm UI on the LostOasis SDF shapes. It also adds farm-friend characters from the ArkPlay avatar service, an audio cue system, and a "no more moves" board reset with its own banner and cues.

Nothing in `Main.unity` needs to change: every new system boots itself when the scene loads.

## Look and feel

The structure follows the Lost Oasis / BCU "Firmament" style. It is re-skinned as a cartoony farm.

| Firmament rule | Farm version |
|---|---|
| One warm primary action per screen | A strawberry-red **Play / Next / Resume** button, with a slow "breath" |
| Soft rounded SDF surfaces | Cream cards with chunky barn-brown outlines, a pillow bevel and a soft brown shadow |
| Eyebrow label over a title | Small tracked caps ("AREA 3 · SUNNY FARM") over display text |
| Springy press feedback | Buttons squash (1.05 × 0.9), sink into their lip, and bounce back on a jelly spring |
| Staggered reveals | Popups spring in from 0.86 scale. Their pieces pop in header → body → footer, 35 ms apart |
| Tokens in one asset | `Resources/FarmUI/FarmTheme`: palette, fonts, sizes, motion |

**Fonts:**
- **fFeelingSoon** (chunky, rounded) is used for titles, numbers and buttons.
- **October Night** (hand-written) is used for tips and speech bubbles.

**Materials:**
- Every look is one shared SDF material. States never change SDF settings.
- Presses move and scale transforms, fades use CanvasGroups, and tints use the vertex colour.
- Pills and circles share one huge corner radius (`FarmUi.Pill`), so all of them batch together.

**Code map** (`Assets/Scripts/UI/Farm`):
- `FarmTheme` holds the design tokens. `FarmUi` builds shapes and widgets. `FarmIcons` draws SDF icons (heart, coin, star, gear, lock, paw, drop and so on).
- Widgets:
  - `FarmButton`, `FarmMeter`, `FarmToggle` and `FarmSlider`
  - `UiPunch`, which swells a counter when its value changes
  - `UiFloat`, which adds an idle bob
- Screens: `FarmUiRoot`, `MapScreen` and `HudScreen`.
- `FarmPopup` is the popup base; the popups themselves are in `FarmPopups.*.cs`.
- `FarmOverlays` holds the board reset banner and the toasts.
- `FarmProgress` splits the levels into areas and stores stars. `FarmPrefs` holds the settings.

To go back to the old UI, set `FruitBlast.UI.Farm.FarmUiRoot.Enabled = false` before the scene loads. The legacy canvas is only disabled, never deleted.

## Screens and flow

- **Map.** It shows one **area** (20 levels, one Level Agent chapter) at a time, on a winding path over that area's backdrop art (Sunny Farm, Tropical Beach, Fruit Orchard or Sunset Bay).
  - **Changing area:** use the arrows beside the sign, or swipe sideways over the path.
  - **The sign:** shows the area's own name ("Duck Pond"), its theme, levels cleared and stars.
  - **Nodes:**
    - Completed nodes show their stars.
    - The next level pulses, with your farm friend standing beside it.
    - Level 15 of each area is marked **HARD** (berry) and level 20 is the **finale** (gold, with a crown).
    - Every node has a mode badge: juice drop, snowflake, chain, crate and so on.
  - **Locked areas** show a card saying which area opens them.
  - **Top bar:** lives, with a regen timer (tap it for the Farm Stand), coins, total stars and settings.
  - **Bottom bar:** Friends, **PLAY n**, and the Farm Stand.
- **Level start.** It shows:
  - the level ribbon and the area name
  - a HARD or FINALE tag, and your best stars
  - the goal: mode badge, objective picture, a plain sentence and the moves
  - a tip from the area's host friend, specific to the mode
  - **Play**, which costs one life. With no lives left, Play is locked and opens the Farm Stand.
- **HUD.**
  - A cream band holds moves, the goal and the score with three star marks, plus pause.
  - The moves turn red and punch at 5 or fewer, and the goal gets a green tick when it is done.
  - Your farm friend sits in the corner and reacts:
    - cheers on big combos, and loves special+special swaps
    - is surprised by shuffles, the last 5 moves and the bonus round
    - gives a tip at the start of the level
- **Pause.** Resume, music and sound toggles, Settings, and Quit. Quit needs a second tap because it costs the life.
- **Results.**
  - **Win:** the friend dances, the score counts up, the stars stamp in with rising chimes, and the coins pay out one by one. Next moves on. At an area's last level, you go back to the map for the celebration instead.
  - **Loss:** it shows how close you got ("So close - just 3 to go!"), the friend is sad, and you can try again.
- **Area complete.** It appears on the map after you cross into a new area. It shows your stars for the area, the next area, and the friend who joins you.
- **Farm Friends.** It shows all 12 friends, which ones are unlocked (one per area), and who travels with you.
- **Farm Stand.** It sells an extra life for coins, which is the one item the economy implements.
- **Settings.** Music and sound volumes, vibration, calm motion (no bobbing, softer transitions), animated friends, and credits.

**Stars:** a win always keeps at least 1 star. The old history only stored scores, so a win under 50% of the target used to show 0 stars. Stars live in PlayerPrefs (`Farm_Stars`), and levels won before this update are imported once.

## Farm friends (ArkPlay creatures)

`Assets/Scripts/Characters`:
- `CharacterRoster` lists 12 non-humanoid creatures:
  - chick, piglet and bunny
  - duckling, bee and calf
  - frog, lamb and puppy
  - kitten, hedgehog and hen
- Each friend is an ArkPlay **share code** made with the avatar engine, plus a name, personality, catchphrase and unlock area. To restyle a friend, swap its code; to add one, add a row.
- **Pictures:** portrait and full-body PNGs are bundled in `Resources/Characters`. They are used offline, while downloading, and for small portraits.
- **Animation:** `CharacterStudio` downloads each friend's **rig** through the SDK. It uses the clips idle, hop, dance, love, surprise, cry, talk and sleep.
  - The rig is drawn by a small off-screen camera into a transparent RenderTexture, so overlay UI can show it.
  - Stages are shared and reference-counted, and cameras only render while visible.
  - If the service can't be reached, the picture is shown with a hand-made hop and squash instead.
- `CharacterView` is the UI element: `Show(friend)` and `React(mood)`.
- The service URL comes from the SDK defaults (`https://game-server.tsionark.com`). To change it, create **Assets ▸ Create ▸ ArkPlay ▸ Avatar Settings** in a `Resources` folder.

## Audio cues

A cue is a string id. The game calls `Sfx.Play(Cue.BoardSwap)`, and you decide which clips play in `Resources/Audio/FruitSoundBank`. That bank is created and filled when the editor opens.

See [AUDIO_CUES.md](AUDIO_CUES.md) for every cue and how to place clips. The Pixabay sounds and their sources are listed in `Assets/Content/Audio/Pixabay/SOURCES.md`.

## No more moves: shuffle or refill

After every move, once the board settles (and when a level starts), the board checks for a possible swap. When there is none:

1. `GameEvents.BoardResetStarted` fires.
   - The picnic-cloth banner swings in ("No more moves! Shuffling the fruit...").
   - The `board.no_moves` and `board.shuffle` cues play.
   - The friend reacts.
2. The pieces shrink away.
3. `GameBoard.MakePlayable` shuffles until a move exists. It prefers layouts without a ready-made match.
4. If no shuffle can work (too few movable pieces or too many colours), it **refills** the normal fruit from the level's colours instead.
5. The pieces pop back in with an overshoot.
6. `GameEvents.BoardResetFinished(Shuffle | Refill)` fires. The banner says what happened, and `board.reset` plays.

Input is held for the whole reset. A reset never costs a move.

## Before shipping

- **Tools ▸ Fruit Blast ▸ UI ▸ Bake SDF Materials** writes every farm-UI look into the LostOasis material library and refreshes its shader variant collection. The UI is built in code, and runtime-only materials would be stripped from a build and show magenta. The bake also runs automatically before every player build.
- **Legacy audio:** `Assets/Content/Candy Crush Audio` and the two "Mobile - Candy Crush ..." folders are ripped Candy Crush sounds. Once the sound bank has clips, the new cues replace them in play. Remove those folders, and the references to them on the MatchItems, before a store release.
