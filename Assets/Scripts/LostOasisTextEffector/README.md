# LostOasis.TextEffector

Text effects for **TextMeshPro** on **Unity 6 + URP**, built for mobile. Works with
`TextMeshProUGUI` (Canvas) and `TextMeshPro` (world space), and everything previews live in
edit mode without entering play mode.

No assembly definitions are included, so it compiles straight into `Assembly-CSharp` /
`Assembly-CSharp-Editor`.

---

## Install

1. Copy the whole `LostOasis.TextEffector` folder into your project's `Assets/` folder.
   The `Editor` folder **must keep that exact name** — that is what puts the inspector code
   into the editor assembly.
2. Requires the TextMeshPro package (included with Unity 6 via `com.unity.ugui`) and
   Universal RP.
3. Select any TMP text → **Add Component ▸ Lost Oasis ▸ Text Effector**.
   Or right-click the TMP component header → **Add Text Effector**.
   Or **GameObject ▸ Lost Oasis ▸ Text Effector (UI / 3D)** for a pre-seeded example.

> **Upgrading from 1.0?** Layer sizes are now expressed in **em** by default and the outline
> field `directions` became `quality`, so re-check the Layers tab on existing objects once.

---

## The two halves

**Vertex side** — the effect stack. Works with *any* TMP material, including the stock mobile
SDF shaders. Wave, distortion, perspective, randomisation, reveals and vertex colour work.

**Pixel side** — the optional `Lost Oasis/TMP/SDF Effects` shader. Per-pixel outline (now two
rings), bevel, cel shading, three specular lights, rim, glint, gradient and an underlay. Every
feature is behind a `shader_feature_local` toggle, so a material using only Outline compiles to
roughly the cost of TMP's own mobile shader.

Open the **Shader Style** tab and press *Create + Assign a Lost Oasis Material* to switch over.
You never have to — the effect stack does not care what material you use.

---

## Quick start

Add Effect ▸ `Animate/Wave`, then `Color/Gradient`, then `Color/Glint`. Open the **Layers** tab,
enable Layers, tick **3D Extrude** and **Drop Shadow**. That is the poster look in about
fifteen seconds.

From script:

```csharp
var fx = text.gameObject.AddComponent<TextEffector>();

var wave = fx.AddModule<WaveEffect>();
wave.amplitude = new Vector2(0f, 14f);
wave.timing.speed = 1.2f;

var typer = fx.AddModule<TypewriterEffect>();
typer.autoPlaySpeed = 1f;
typer.charactersPerSecond = 30f;

fx.Layers.enabled = true;
fx.Layers.extrude.enabled = true;
fx.Layers.extrude.length = 0.4f;   // em, so it tracks the font size
fx.SetDirty();
```

Reveal modules are all driven by a single `progress` field, so you can scrub them from a
timeline, a coroutine or a tween without any extra plumbing.

---

## What is in the box

### Animate
`Wave` · `Jitter` · `Wiggle` · `Swing` · `Pulse` · `Bounce` · `Float` · `Marquee`

### Transform
`Rotate` · `Scale` · `Offset` · `Skew`

### Distort
`Wave Distort` (per-vertex, glyphs actually bend) · `Ripple` · `Twist` · `Arc` ·
`Bulge` (fisheye / pinch / magnifier) · `Noise Distort` (incl. curl mode) · `Taper`
(trapezoid + bow) · `Glitch` (band tearing + channel split + dropout) · `Shatter` ·
`Fold` (accordion with back-face shading) · `Liquid` (curl flow + drip) · `Squeeze`

Every distortion module has a spread mask with feathering, so you can restrict it to a range
of characters, a line, a word, or a random subset.

### Warp
`Perspective` — two modes and two projections:
- **Corner Pin**: drag four corners; solves a real projective homography, so it foreshortens
  correctly rather than just shearing.
- **Rotate 3D**: yaw / pitch / roll the text plane with a real field of view.
  - *Virtual* projection fakes the divide and writes flat XY — works on Screen Space Overlay.
  - *True Z* writes real depth and lets the scene camera project it — the right choice for
    world-space text and perspective canvases.

Also `Path` (cubic bezier warp with tangent alignment), `Radial` (wrap around a circle) and
`Depth` (real Z offsets).

### Color
`Gradient` (whole text / per character / by spread, with tiling, scroll and six blend modes) ·
`Rainbow` · `Glint` (sweeping specular band, multi-band, with interval gaps) ·
`Specular Points` (multiple soft highlights placed anywhere over the text, each with its own
colour, radius, falloff and orbit) · `Flash` · `Color Noise` · `Corner Tint` · `Alpha`

### Style
`Randomize` — per character (or per word / per line): position, rotation, uniform and
non-uniform scale, skew, horizontal flip, per-vertex noise, and colour from a palette, a
gradient, an HSV jitter or a fully random hue. Plus coverage and a reshuffle rate. All
deterministic from the seed.

Also `Cel Shade`, `Posterize`, `Gradient Map`, `Emboss`, `Scramble`.

### Reveal
`Typewriter` · `Animate In` · `Dissolve` · `Wipe` (linear / radial / box)

---

## Layers — the geometry side

All four features below are merged into **one mesh per material**, so the whole stack is
**one extra draw call**, not one per copy. Step and sample counts are cheap now; vertex count
is the budget to watch (the Layers tab shows both).

Sizes are in **em** by default — fractions of the font size — so a look survives a font size
change instead of falling apart. Switch the whole set to raw units with one dropdown.

### 3D Extrude
- **Flat** — screen-space smear. No Z, identical on every canvas type.
- **Depth** — screen offset *plus* real Z. Genuine parallax on world text and perspective
  canvases.
- **Straight** — pure Z push. Text standing up off the surface.

With `Lit` shading the wall is shaded by a light direction, there is ambient occlusion where
the wall meets the face, and an optional front **chamfer** puts a bright highlight on the front
edge. Taper and per-step twist are there too. 20+ steps is normal now.

### Drop Shadow
Offset (with optional Z), scale, skew, and a golden-angle scatter for fake blur.

### Mirror
Vertical or horizontal reflection with gap, vertical scale, skew, near/far alpha ramp and blur.

### Outline
Four modes:
- **Ring** — samples evenly around a circle. Roundest.
- **Box** — four axes plus four diagonals. Squarer, suits blocky fonts.
- **Cross** — four axes. Cheapest.
- **SDF** — *no geometry at all*. Drives the font material's per-pixel outline instead. Sharpest
  result, zero extra vertices, works with the stock TMP SDF shaders as well as this one.

Plus a two-tone colour ramp around the ring, soft multi-radius edges, ring rotation with a
speed, and an optional second outline with its own gap, thickness and colour.

---

## Performance notes

The driver captures TMP's generated layout once per text change and then restores +
re-deforms it each frame. `ForceMeshUpdate` runs only on capture, not per frame. After warm-up
the per-frame path allocates nothing.

| Setting | Cost |
|---|---|
| Effect modules | Cheap. Linear in character count, no draw calls. |
| Layers | 1 extra draw call per material. Copies cost vertices, not draw calls. |
| Shader features | One variant each. Bevel adds four extra SDF taps. |
| `Max Update Rate` | Set 20–30 on ambient effects. Real battery saving, barely visible. |
| `Cull When Invisible` | Off by default (see Gotchas). Turn on for lots of off-screen text. |

---

## Extending it

```csharp
[Serializable]
[EffectMenu("Custom/My Effect", "Shows up in the Add Effect dropdown automatically.")]
public class MyEffect : TextEffectorModule
{
    public float amount = 10f;
    public override LOStage Stage => LOStage.Transform;

    public override void Apply(TextEffectContext ctx)
    {
        for (int i = 0; i < ctx.charCount; i++)
        {
            ref var c = ref ctx.chars[i];
            if (!c.visible) continue;
            ctx.OffsetChar(c, new Vector3(0f, Mathf.Sin(ctx.time + c.t * 6f) * W(amount), 0f));
        }
    }
}
```

`LOStage` decides ordering: `Layout → Transform → Distort → Warp → Color → Reveal → Post`.
Context helpers: `OffsetChar`, `TransformChar`, `MatrixChar`, `LiveCenter`, `SetCharColor`,
`LerpCharColor`, `MultiplyCharAlpha`, `Spread(c, mode)`, and `emSize` for font-relative sizes.
Statics: `LOMath`, `LONoise`, `LORandom`.

---

## Gotchas

- **World-space text and ZTest.** The shader exposes `_ZTestMode` explicitly. Use **Always (8)**
  for screen-space UI and **Less Equal (4)** for world-space text in a 3D scene. *Create +
  Assign a Lost Oasis Material* picks the right one for you. (1.0 used
  `[unity_GUIZTestMode]`, which is only defined inside a Canvas — that is why world-space text
  drew nothing.)
- **Cull When Invisible is off by default.** `Renderer.isVisible` is false until the object has
  been drawn once, so culling on it makes freshly spawned world text look broken for a frame.
  The first evaluation is always allowed through even when the option is on.
- **UGUI draw order.** Behind-the-text layers cannot be children (children always draw on top in
  a Canvas), so the renderer creates two hidden sibling containers around the text object. They
  are `HideAndDontSave` and are rebuilt on enable, so they never end up in your scene file.
- **Perspective + texture swim.** A four-vertex quad cannot carry perspective-correct UVs. Under
  extreme warps glyph interiors shear slightly. Larger font sizes and a gentler FOV hide it.
- **Shader Style writes to a material instance** (TMP's own `fontMaterial`) by default. Turn
  `Instance Material` off to edit the shared font material asset directly.
- **Glint needs bounds.** The per-pixel glint sweeps across `_LOBounds`, which the component
  feeds in. Using the shader without the component means setting that vector yourself.

---

## Layout

```
LostOasis.TextEffector/
├── Runtime/
│   ├── Core/        driver, module base, context, math / noise / random, preset asset
│   ├── Modules/     all the effects
│   ├── Rendering/   merged-batch layer system (extrude, shadow, mirror, outline)
│   ├── Style/       shader property binder
│   └── Shaders/     LostOasis_TMP_Effects.shader
└── Editor/          custom inspector, shader GUI, menus, preset tools
```
