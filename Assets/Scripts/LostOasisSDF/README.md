# Lost Oasis SDF UI

Graphic-SDF UI components for **uGUI on URP, Unity 6 (6000.x)**, written for mobile.

Three widgets — `SDFTitleBar`, `SDFStar`, `SDFRectangle` — share one hand-written
HLSL uber shader. Every effect sits behind a *local* `shader_feature`, so a plain
rounded rect really does compile down to a rounded-box distance, one smoothstep
and a colour. Nothing you switch off costs you anything.

---

## Install

Drop the `LostOasisSDF` folder into `Packages/` (it is a UPM package with a
`package.json`) or anywhere under `Assets/`. Unity generates the `.meta` files on
first import.

Requirements: Unity 6000.0+, URP 17, `com.unity.ugui`.

Then: **GameObject ▸ UI ▸ Lost Oasis ▸ SDF Title Bar / SDF Star / SDF Rectangle**.

---

## The three widgets

### SDFTitleBar

The arched banner from a level-up popup, and five more silhouettes.

| Requested | Where it lives |
|---|---|
| main arc radius + direction | `Arc Top` / `Arc Bottom` — signed, so positive bulges out and negative dishes in |
| arc sharpness (curve ↔ straight chamfer) | `Top/Bottom Sharpness`, 0 = straight chamfer, 0.5 = true circular arc, 1 = square shoulder |
| edge ribbon arc radius, direction, offset | `Edge Ribbon ▸ Arc Amount` (signed: notch in / bulge out), `Vertical Offset` |
| edge arc sharpness | `Edge Ribbon ▸ Arc Sharpness`, same 0→1 curve |
| rounded edges | `Body Round` |
| fill rounded edges, separately | `Fill ▸ Rounded Edges = Independent` |
| bevel, shadow, outline, gradation, fill colour | shared effect blocks, below |
| multiple patterns | `Pattern`: Plaque, ClassicRibbon, FoldedBanner, Pennant, Chevron, Scroll |

The sharpness slider is one superellipse exponent:
`f(t) = (1 − |t|ᵏ)^(1/k)`, with `k → 1` a straight line, `k = 2` a circle, and
`k` large a square shoulder. One knob, continuous, no mode switch.

`Arc Bias` slides the apex left or right for an asymmetric, hand-drawn banner.

Presets on the inspector: **Level-Up Plaque** (the red bar in the reference
image) and **Classic Ribbon**.

### SDFStar

Generalised n-point star, 3–24 points.

- `Inner Radius` is authored as a ratio; the shader's notch parameter is solved
  from it **in closed form on the CPU** (`m = π / atan2(sin(π/n), cos(π/n) − ratio)`),
  so the GPU never pays for the solve. The inspector prints the resulting ratio
  and the maximum the point count can express.
- `Tips` and `Inner Corners` round independently — the difference between a soft
  cartoon star and a sharp sparkle.
- `Twist` swirls it (with a Lipschitz correction plus field renormalisation, so
  outline and bevel widths stay even).
- `Point Jitter` randomises each point's length for an irregular sparkle.
- To spin it, use the animation **Spin** channel. It rotates in the fragment
  shader, so the mesh and the transform never move and batching holds.

Presets: Reward Star, Sparkle, Burst, Pinwheel.

### SDFRectangle

Per-corner treatment — the corners are genuinely independent.

| Corner type | Shape |
|---|---|
| `Sharp` | nothing |
| `Round` | convex circular fillet |
| `Chamfer` | straight 45° cut — the "slanted edge" |
| `RoundedChamfer` | a slanted edge with softened ends |
| `Step` | concave square bite, an L-shaped step |
| `Scoop` | concave circular bite |

Plus `Skew` (shear → parallelogram) and `Taper` (→ trapezoid).

Every treatment is written so an amount of **0 is an exact no-op**, which is why
they compose freely, and why each family is its own `shader_feature` — a rect
that only rounds never compiles the chamfer, step or scoop code.

Presets: Card, Pill, Ticket, Tab.

---

## Shared effects

All three widgets get the same blocks.

**Fill** — colour, inset, optional texture multiply, and `Rounded Edges`:

- `FollowOuter` — `dFill = d + inset`. One add. The fill's corner radius shrinks
  naturally with the inset. Use this 95% of the time.
- `Independent` — a second shape evaluation with its own corner set, so the
  inner fill can be round while the silhouette is chamfered. Roughly doubles the
  shape cost, and the inspector says so.

**Gradation** — Linear, Radial, **AlongShape**, Angular, Diamond. Two or three
stops, offset/scale/power, and an ordered dither (≈4 ALU) that kills banding on
low-precision mobile backbuffers. `AlongShape` follows the distance-field
contour and is what makes a bar read as moulded plastic.

**Outline** — width, Inner/Center/Outer alignment, extra softness on top of the
analytic 1px antialias, optional two-tone gradient, optional pattern.

**Bevel** — the normal is reconstructed from the field gradient, transformed back
into shape space so the light angle behaves when the widget is rotated. Profiles:
Round, Linear, Chisel, Pillow. Blinn-Phong specular on top with a fixed view
vector.

**Shadow** — drop and inner, independently.

- `Approximate` (default) uses a first-order expansion of the field,
  `d(p − o) ≈ d(p) − ⟨∇d, o⟩`. **Zero extra shape evaluations.** Exact on the
  flat parts of any shape, and within a pixel of exact for the offsets people
  actually use.
- `Exact` re-evaluates the shape at the offset position. Only worth it for large
  offsets on spiky shapes.

**Specular Highlights** — fake glass highlights painted over the fill, in
normalised shape space so they survive a resize.

- `Ovals` — up to 4, rotated and scattered from a hashed seed. The count is a
  float, so a fractional value fades the last one in and can be animated.
- `Rectangle` — one rounded, rotatable band, the classic glass sweep.
- `Both` — one rectangle plus the ovals, which is the combination in the
  reference art.
- `Amount`, `Size`, `Tint`, `Intensity`, plus `Softness`, `Aspect`,
  `Rotation Jitter`, `Spread` and a `Reroll` button.
- Motion: `Speed` and `Amount` drift and breathe the highlights straight off the
  shader clock.

**Procedural Pattern** — `Noise` (1–3 octave value fBm), `Stripes`, `PolkaDots`,
`Checker`, `Grid`, `Rays`, `Rings`, `Sparkle`. Scale, angle, contrast, softness,
thickness, scroll, optional domain warp, and five blend modes (Mix, Multiply,
Add, Overlay, Screen). Applies to the fill, and optionally to the outline. All
ALU — no texture fetches, no LUTs.

---

## Animation

Two channels — **Idle** and **Active** — each with eleven parameters: Speed,
Pulse, Breathe, Spin, Shimmer Speed, Shimmer, Bob, Hue, Flow, Pattern and Glow.
The custom editor draws them as a two-column matrix with one-click presets
(Idle Breathe / Idle Shimmer / Idle Spin, Active Pop / Bounce / Rainbow / Flow).

The important part is how it runs:

- **Idle animation is evaluated entirely in the shader from the global clock.**
  Zero CPU, no canvas rebuilds, no material churn. A screen full of shimmering
  widgets costs nothing on the main thread.
- The only thing the CPU ever animates is the 0→1 idle/active blend, it lives in
  the **vertex stream** rather than the material (so it never breaks a batch),
  and it is only ticked while it is actually changing.
- `Randomise Phase` gives each instance a stable per-object offset so a row of
  icons does not pulse in lockstep.

Add **`SDFStateAnimator`** to wire the blend to hover / press / select, or call
`SetAnimationActive(bool)` yourself.

---

## Performance model

The two things that matter on a mobile GPU here are **draw calls** and
**shape evaluations per pixel**. The package is built around both.

**Draw calls.** `SDFMaterialCache` hands out one shared `Material` per distinct
*look*. Ten identically styled widgets are one draw call even at ten different
sizes, because size, animation phase and active blend all travel in the vertex
stream:

| stream | contents |
|---|---|
| `TEXCOORD0.xy` | local pixel position, centred |
| `TEXCOORD1.xy` | half size — this is what lets one material serve any size |
| `TEXCOORD2.xy` | animation phase, active blend |
| `COLOR` | tint |

The mesh is four vertices. Always.

**Shape evaluations.** One by default. `Independent` fill adds a second, `Exact`
shadow adds a third. The inspector shows the live count and warns at three.

**Field normalisation.** Arched ribbons, tapered rects and twisted stars are
implicit functions, not metric distance fields — `|∇d|` drifts from 1 where the
boundary is steep. Dividing by the local gradient length (≈10 ALU) makes any of
them first-order correct, which is what keeps outline width, bevel width and
shadow spread even along a steep curve. It switches on automatically, only where
it is needed.

**Keywords.** Roughly 43 local `shader_feature`s. Unity only compiles the
combinations that exist on real materials, which is what makes an uber shader
viable here at all — but it means a look created *purely at runtime* has no
material for the stripper to find.

So, before shipping:

1. **Tools ▸ Lost Oasis SDF ▸ Create Material Library** — creates a
   `Resources/LostOasisSDFMaterialLibrary.asset`. From then on every look you
   author in the editor is written into it as a sub-asset, which both guarantees
   sharing and makes the variants visible to the build.
2. Open the scenes that use SDF widgets so their looks get registered.
3. **Tools ▸ Lost Oasis SDF ▸ Collect Shader Variants**, then add the generated
   `.shadervariants` to *Project Settings ▸ Graphics ▸ Preloaded Shaders* to
   remove first-use compile hitches.
4. **Tools ▸ Lost Oasis SDF ▸ Report Looks In Use** prints keyword usage if you
   want to see what you actually shipped.

Without the library everything still works — materials are just created on the
fly and marked `DontSave`.

If the live material count climbs every frame, something is animating a
*material* property. Move it to an animation channel; that is what they are for.

---

## Other bits

- **Shape-accurate raycasting** is on by default: a star only receives clicks on
  the star, not on its bounding box. CPU mirrors of the fields live in
  `SDFMathCPU`.
- The mesh is padded automatically for shadow blur, spread, offset and outline
  growth, so nothing gets clipped.
- Shapes shrink to fit their `RectTransform`: ribbon tails and arcs are counted
  as overhang, so what you lay out is what you see.
- `Canvas.additionalShaderChannels` is set for you (`TexCoord1 | TexCoord2`).

## Layout

```
LostOasisSDF/
  Runtime/
    Core/    SDFGraphic, SDFSettings, SDFPropertyWriter, SDFMaterialCache,
             SDFMaterialLibrary, SDFAnimationDriver, SDFStateAnimator,
             SDFMathCPU, SDFShaderIDs, SDFEnums
    Shapes/  SDFTitleBar, SDFStar, SDFRectangle
  Editor/    per-shape inspectors, animation quick-setup, corner drawer,
             material library + variant tools, shader GUI, create menu
  Shaders/
    LostOasisSDF.shader
    Includes/ SDFCommon.hlsl, SDFShapes.hlsl, SDFEffects.hlsl, SDFPatterns.hlsl
```

## Known limitations

- Drop shadows in `Approximate` mode drift from ground truth once the offset is
  large relative to the shape's smallest feature. Switch to `Exact` there.
- `Point Jitter` on the star steps at sector boundaries — that irregularity is
  the effect, but it means the field is not perfectly continuous there.
- The bevel normal comes from screen-space derivatives, so it degrades at the
  spokes of a very spiky star where the field is not differentiable.
- Highlights are capped at four ovals plus one rectangle. Raising it means
  editing the unrolled loop in `lo_highlight_mask`.
