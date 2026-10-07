# Fruit Blast trailer kit

A 60-second trailer in two editions (vertical 9:16 for phones and social, and widescreen 16:9 with more on-screen information), plus every piece it was cut from, so the trailer can be re-edited or
turned into other ads. All gameplay is the real game, played by a scripted player with an on-screen
finger, recorded with the game's own sound.

The media files are git-ignored (see `.gitignore`); only this README and `edit_list.csv` are tracked.

## What's here

| Path | What it is |
|---|---|
| `FruitBlast_Trailer_60s_1080x1920.mp4` | The finished trailer. H.264 High, 1080×1920, 60 fps, AAC 320k. Plays anywhere. |
| `FruitBlast_Trailer_60s_1080x1920_master_HEVC10.mp4` | The same cut as a 10-bit HEVC master, for re-encoding without banding. |
| `FruitBlast_Trailer_60s_16x9_1920x1080.mp4` | The widescreen edition: phones beside headlines and captions that explain each feature, the 8 modes and the obstacles. Same music and cut. |
| `FruitBlast_Trailer_60s_16x9_1920x1080_master_HEVC10.mp4` | Its 10-bit master. |
| `compressed/` | Small, high-quality copies of both trailers: H.264 for anywhere, 10-bit HEVC for modern players, each checked against its master with VMAF (scores in `COMPRESSION.md`). |
| `edit_list.csv` | The cut: each segment's timeline in/out, and which gameplay clip and source in/out it uses. |
| `01_gameplay/` | 26 raw gameplay clips (see `clips.csv`), with the game's audio mixed in. |
| `01_gameplay/stems/` | Each clip's game music and game sound effects as separate 24-bit WAVs. |
| `02_stills/` | Screenshots at 1290×2796, taken without the cursor. |
| `02_stills/framed/` | The same screenshots inside the phone frame, on a transparent background. |
| `03_motion_graphics/` | The vertical trailer's 11 segments as separate clips (1080×1920, 60 fps, 10-bit HEVC, with the trailer audio for that span). |
| `03_motion_graphics_16x9/` | The same 11 segments for the widescreen edition (1920×1080). |
| `04_audio/` | The trailer mix, its three stems (music, game SFX, trailer SFX), and the source music and SFX. |
| `05_device_frame/` | The phone frame PNG and its screen mask. |
| `06_logo/` | The game's logo (the fruit bowl on the purple sunburst): the original 500×500, and a 1500×1500 Lanczos upscale used in the trailer. |

## Specs

**Gameplay clips** are 1290×2796 at 60 fps: the native resolution of a 6.7" iPhone (15/16 Pro Max class),
which is also the App Store's 6.7" screenshot size, so they drop straight into device mockups.
- The game ran with that phone's real safe-area insets (59 pt top, 34 pt bottom), so the HUD clears the Dynamic Island exactly as it does on the device.
- Video is 10-bit HEVC (`hvc1`), rendered from a 16-bit float frame with triangular dither, so gradients don't band.
- Every frame is exact: the game ran on a fixed 1/60 s step and nothing was dropped.

**Audio** is the game's own: every sound the game played was logged with its clip, start frame, volume and pitch, then mixed offline at 48 kHz, so it is sample-locked to the picture. The original Candy Crush sound folders in the project were excluded from the capture, so none of those ripped sounds are in any clip.

**The cursor** is a cartoon glove with a jam-red cuff. It ripples on taps and leaves a short trail on swipes. The stills never show it.

## Re-cutting

- Each row of `edit_list.csv` names a gameplay clip with its source in and out points, so any editor can rebuild or alter the cut.
- The cut sits on the music's bar grid: 122.7 BPM, so one bar is 1.956 s, and the first beat is at 0.122 s.
- The title slams on the downbeat at 5.99 s, the climax lands at 31.42 s, and the final hit is at 58.49 s.
- Each edition's `03_motion_graphics` clips butt-join in number order to give the full trailer. Both editions share the timing, so the audio and the edit list fit either.

## Device frame

`05_device_frame/phone_frame_1500x2990.png` is the trailer's phone rendered head-on.
- The screen opening starts at **x 105, y 97** and is exactly **1290×2796**: place a still or clip there, under the frame.
- `screen_mask_1500x2990.png` is the rounded screen shape. Use it to trim a screenshot's square corners.
- The Dynamic Island is drawn on the frame itself.

## Logo and title

The logo is the game's own fruit-bowl icon (`Assets/Content/Image/Icon_ReImagined.png`).
- In the trailer it slams in on the 5.99 s downbeat as a glossy app-icon tile. The game's name follows in 3D below it, in the game's display font (fFeelingSoon).
- The end card shows the same tile and name.
- The original is only 500×500, and the trailer uses the 1500 px upscale. If a larger master of the logo exists, drop it in for a sharper title.

## Credits and licences

**Music:** "Adventure Time - Time Flies (60 sec)" by tape-echo, from [Pixabay](https://pixabay.com/music/orchestral-adventure-time-time-flies-60sec-567715/), under the Pixabay Content License. Free for commercial use, no attribution required. The track is not Content ID registered, so YouTube won't claim the trailer.

`04_audio/music/` also holds four alternative tracks, all under the same licence and none Content ID registered:
- [Happy Orchestral Adventure](https://pixabay.com/music/happy-childrens-tunes-happy-orchestral-adventure-567837/) (JorisVermeer)
- [Playful Brass Adventure](https://pixabay.com/music/orchestral-playful-brass-adventure-567878/) (JorisVermeer)
- [Whimsical Cartoon Adventure](https://pixabay.com/music/cartoons-whimsical-cartoon-adventure-608929/) (JorisVermeer)
- [Upbeat Happy Funky Pop](https://pixabay.com/music/funk-upbeat-happy-funky-pop-299259/) (AlexGuz)

**Trailer sound effects** (Pixabay Content License):

| File | Sound | Author |
|---|---|---|
| whoosh_cinematic_a | [Whoosh Cinematic](https://pixabay.com/sound-effects/film-special-effects-whoosh-cinematic-161021/) | LordSonny |
| whoosh_reverse | [Cinematic Whoosh Reverse](https://pixabay.com/sound-effects/film-special-effects-cinematic-whoosh-reverse-161307/) | LordSonny |
| whoosh_cinematic_b | [Whoosh Cinematic](https://pixabay.com/sound-effects/film-special-effects-whoosh-cinematic-376875/) | DRAGON-STUDIO |
| riser_cinematic | [Cinematic Riser 03](https://pixabay.com/sound-effects/film-special-effects-cinematic-riser-03-414575/) | DRAGON-STUDIO |
| riser_swoosh_reverb | [Swoosh Riser Reverb](https://pixabay.com/sound-effects/film-special-effects-swoosh-riser-reverb-390309/) | DRAGON-STUDIO |
| impact_boom | [Cinematic Impact Boom 03](https://pixabay.com/sound-effects/film-special-effects-cinematic-impact-boom-03-294435/) | Universfield |
| boom_cinematic | [Cinematic Boom 01](https://pixabay.com/sound-effects/film-special-effects-cinematic-boom-01-414572/) | DRAGON-STUDIO |
| sub_drop | [Deep Sub Drop](https://pixabay.com/sound-effects/musical-deep-sub-drop-450456/) | DRAGON-STUDIO |
| logo_reveal | [Logo Reveal Intro](https://pixabay.com/sound-effects/film-special-effects-logo-reveal-intro-352299/) | Universfield |
| magic_sparkle | [Magic sparkle](https://pixabay.com/sound-effects/film-special-effects-magic-sparkle-190030/) | Liecio |
| whoosh_pop | [Modern Whoosh Pop Transition](https://pixabay.com/sound-effects/musical-modern-whoosh-pop-transition-576227/) | Emand_Edroff |
| swipe_whoosh | [Movement Swipe Whoosh 3](https://pixabay.com/sound-effects/film-special-effects-movement-swipe-whoosh-3-186577/) | floraphonic |

**Game audio** in the clips comes from `Assets/Content/Audio/Pixabay` (credited in its `SOURCES.md`) and from the synthesized Fruit Stand set.

**UI icons:** some game icons are now Icons8 "3D Fluency" art (see `Assets/Resources/FarmUI/Icons8/README.md`). The free Icons8 licence needs an "Icons by Icons8" link in the credits or store listing.

## Known issues seen while recording

- **Level 6 never finishes.** Level 6 (Corners, Collect 10, honey) never counted its goal down, and after the honey broke two columns stopped refilling. It is kept out of the trailer. A follow-up task was suggested to fix it.
- **The goal-fruit flyer misbehaves under the capture's camera-space canvases.** It was drawn huge for its whole flight (it's the fruit that flies from the board to the Collect tag). It was switched off for recording. On a phone the canvases are overlays, which is the setup it was written for, but give a Collect level a look on a device to be sure.
