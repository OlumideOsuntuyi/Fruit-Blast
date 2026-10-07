# Trailer capture pipeline

These scripts made `Marketing/Trailer`. They record real gameplay from a sandbox copy of the project,
rebuild its audio, render the motion graphics in Blender and assemble the cut. Nothing here is part of
the game build: the folder is outside `Assets`, so Unity never compiles it into the game.

**Needs:**
- Unity 6000.6
- Blender 5.2
- ffmpeg with NVENC
- Python 3 with numpy and Pillow
- Node 24, for the avatar scripts only

Set two environment variables before running anything:
- `WORK`: a work folder outside the repo, which holds every output.
- `FFMPEG`: the path to `ffmpeg.exe`.

## 1. Sandbox

`python prepare_sandbox.py %WORK%/sandbox` mirrors the project into a separate copy and adds the
capture harness and its shims. The real project is never touched.

| Shim | Why |
|---|---|
| Product name "Fruit Blast Capture" | Its PlayerPrefs and save files stay separate from the game's. |
| Candy Crush sound folders removed | Ripped sounds can't reach a recording. |
| Play and stop taps in `AudioSystem`, `AudioChannel`, `Sfx`, `MusicPlayer` | Every voice is logged (clip, frame, volume, pitch) for the offline mix. |
| `TrailerTime` / `TrailerWaitUnscaled` | Unscaled time and real-time waits follow the fixed 60 fps step, so UI motion stays frame-locked however slowly frames render. |
| Screen size and safe area | They report the phone (1290×2796, iPhone Pro Max insets) instead of the batch-mode window. |
| Goal-fruit flyer off | It mis-sizes under camera-space canvases. |

## 2. Capture

1. Make the cursor art: run `python capture/make_cursor.py` inside `%WORK%/capture/cursor`.
2. Run `WORK=... capture/run.sh record <take> [S01,S03,...]`. It plays every shot in `unity/TrailerShots.cs`, or only the shots with the listed prefixes.
3. Each shot writes `<shot>.video.mp4` (10-bit HEVC), `<shot>.audio.json` (the voice log) and cursor-free stills.

How it plays:
- `TrailerRig` drives the board through the game's own swap path (`MatchBoard.TrySwap`) with a finger cursor.
- It chooses moves by simulating every swap on a copy of the board.
- It can stage a special by recolouring a few fruit off camera.

Then process the takes:
- `capture/mixaudio.py <take> <sandbox> <out>` rebuilds each clip's game audio and writes music and SFX stems.
- `capture/flashscan.py` and `capture/giantscan.py` find render glitches.
- `capture/repair.py` holds the previous frame over single-frame glitches.

## 3. Motion graphics and the cut

1. `mg/edl.py` cuts the edit on the music's bar grid. It takes in-points from each take's recorded events (swaps, special combos, the bonus round), so a fresh take drops straight in. `--prep` writes the Blender textures and the SFX slices.
2. `blender -b -P mg/mg.py -- <segment> <out_dir> [--preview] [--frames a,b]` builds and renders one segment.
   - The segments are open, swipe, specials, combos, levels, climax, modes, obstacles, friends, win and end.
   - Render one segment at a time: two Blender instances thrash an 8 GB GPU.
3. `mg/assemble.py <deliver_dir> [--wide]` writes the segment clips, the audio mix and stems, and both masters. Add `--wide` (also to `mg.py`) for the 16:9 edition, whose layouts are in `segs_wide.py`.
   - `mg/compress.py <deliver_dir>` makes the H.264 and HEVC copies of every master and checks each with VMAF (97+).
4. `mg/deliver.py <deliver_dir>` packages the gameplay clips, stills (plain and framed), the device frame and the audio.
5. `mg/frame.py` renders the phone head-on for the device frame.

## Avatars

`avatars/restyle.mts` re-encodes the farm friends' share codes with a new ArkPlay style and renders their PNGs offline (local engine and resvg). Run it with `node restyle.mts` from a folder with a `png/` subfolder.
