# Fruit Stand sounds

Every clip in this folder is synthesized by `Tools/SoundSynth/fruit_stand_sfx.py` (filtered noise,
sine sweeps and bubble models). There are no third-party samples, so no licence or credit applies.

File names follow the sound bank convention (the cue id with dots as underscores, extra takes and
steps as `_2`, `_3`), so **Tools > Fruit Blast > Audio > Auto-assign Clips** fills the cues:

| File | Cue | Sound |
| --- | --- | --- |
| `ui_paper_in` (3 takes) | `ui.paper_in` | A sheet slapped down |
| `ui_paper_out` | `ui.paper_out` | A sheet lifted away |
| `ui_stamp` (2 takes) | `ui.stamp` | Ink stamp thunk |
| `ui_tag_swing` | `ui.tag_swing` | Tag creaking on its twine |
| `ui_peg` | `ui.peg` | Clothes-peg click |
| `ui_sticker_peel` | `ui.sticker_peel` | Sticker or label peeling |
| `ui_jar_fill` | `ui.jar_fill` | Bubbles glugging into a jar |
| `ui_rosette` / `_2` / `_3` | `ui.rosette` (steps 1-3) | Pin and chime, rising with the prize |
| `fx_pour` | `fx.pour` | The juice-pour transition |
| `fx_slosh` | `fx.slosh` | Jam sloshing in a button or jar |
| `board_seam_unzip` | `board.seam_unzip` | The stitched fruit's seam unzipping |
| `board_jar_pop` | `board.jar_pop` | The jam jar's cork pop and splash |
| `board_bee` | `board.bee` | The bee taking off |
| `board_basket` | `board.basket` | Fruit tumbling into the harvest basket |

To tweak a sound, edit the matching function in the script and run it again.
