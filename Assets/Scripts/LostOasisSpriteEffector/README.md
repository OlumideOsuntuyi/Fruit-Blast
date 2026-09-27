# LostOasis.SpriteEffector

Sprite effects for **Unity 6 + URP**, built for mobile — the sprite twin of
`LostOasis.TextEffector`. Two components:

* **Sprite Effector (UI)** — sits next to an `Image` (or any `Graphic`) on a Canvas.
* **Sprite Effector (3D)** — draws a `Sprite` as a deformable mesh in world space.

Both share the same effect stack, the same layer stack, the same presets and the same
inspector, and everything previews live in edit mode without entering play mode.

No assembly definitions are included, so it compiles straight into `Assembly-CSharp` /
`Assembly-CSharp-Editor`.

> **Depends on `LostOasis.TextEffector`.** The two packages share the stateless helpers
> (`LOMath`, `LONoise`, `LORandom`), the `LOEase` / `LOUpdateMode` / `LOTimeSource` /
> `LOColorBlend` enums, and the editor utilities `LOClone` and `LOStyles`. Keep both folders,
> or move those files somewhere shared before deleting the text one.

---

## Install

1. Copy the whole `LostOasisSpriteEffector` folder into your project's `Assets/` folder.
   The `Editor` folder **must keep that exact name** — that is what puts the inspector code
   into the editor assembly.
2. Select an `Image` → **Add Component ▸ Lost Oasis ▸ Sprite Effector (UI)**, or right-click
   the Image component header → **Add Sprite Effector**.
3. For world space, drop **Sprite Effector (3D)** onto a GameObject — with or without an
   existing `SpriteRenderer`.
4. **GameObject ▸ Lost Oasis ▸ Sprite Effector (UI / 3D)** creates a pre-seeded example.

---

## How it works

A sprite is one quad, and one quad cannot bend. So the effector cuts it into a **grid of
independent cells** and runs the effect stack over those:

* **per-cell** effects move, rotate and scale whole cells — jitter, shatter, cascade;
* **per-vertex** effects displace individual corners — wave, ripple, twist, noise.

The cells start out sharing their edges, so anything driven by vertex *position* moves
coincident vertices identically and the sprite stays watertight. Anything driven by cell
*index* deliberately tears it apart.

**Auto Grid** (on by default) raises the grid to whatever the current stack needs and no
further. A sprite carrying only whole-sprite effects still renders as a single quad; add a
Ripple and it jumps to the resolution that module asks for. Turn Auto Grid off to pin it.

### UI

The UI component is an `IMeshModifier`, so it hooks the geometry the `Image` already
generated rather than replacing the component. The Image keeps its sprite, type, colour,
material, raycasting and masking — everything in your project that reads an `Image` keeps
working. Sliced, tiled and filled Images arrive as a run of quads and every one of them is
subdivided, so the effects work on a nine-sliced panel exactly as on a simple sprite.

### 3D

Unity allows only one `Renderer` per GameObject, so the 3D component draws through a hidden
`HideAndDontSave` child holding a `MeshFilter` / `MeshRenderer`. Nothing is serialised into
your scene or prefab. Drop it next to an existing `SpriteRenderer` and it follows that
renderer's sprite, colour, flip, material and sorting, then hides the original with
`forceRenderingOff` — a runtime-only flag. Delete the effector and the sprite is back.

Z is real on this path: Extrude in *Depth* mode, Perspective in *True Z* mode and the Depth
module all write genuine depth for the scene camera to project.

---

## Quick start

Add Effect ▸ `Distort/Wave`, then `Color/Gradient`, then `Color/Glint`. Open the **Layers**
tab, enable Layers, tick **Drop Shadow** and **Outline**. That is the sticker look in about
fifteen seconds.

From script:

```csharp
var fx = image.gameObject.AddComponent<SpriteEffectorUI>();

var wave = fx.AddModule<SpriteWaveDistortion>();
wave.amplitude = 0.06f;
wave.wavelength = 0.5f;

var shatter = fx.AddModule<SpriteShatterEffect>();
shatter.progress = 0f;          // drive this from a tween to blow the sprite apart

fx.Layers.enabled = true;
fx.Layers.shadow.enabled = true;
fx.Refresh();
```

Sizes marked **Fraction** are relative to the sprite height, so the same preset looks the
same on a 256 px canvas Image and on a 2-unit world sprite. Switch a module's `unit` to
**Units** when you want raw pixels or raw world units instead.

---

## The effect stack

Modules run in stage order — `Layout ▸ Transform ▸ Distort ▸ Warp ▸ Color ▸ Reveal ▸ Post` —
and in inspector order inside a stage.

| Group | Modules |
|---|---|
| Animate | Wave, Jitter, Wiggle, Swing, Pulse, Bounce, Float |
| Transform | Rotate, Scale, Offset, Skew |
| Distort | Wave, Ripple, Twist, Bulge, Noise, Liquid, Flag, Glitch, Shatter, Squeeze |
| Warp | Perspective, Arc, Taper, Fold, Depth |
| Color | Gradient, Rainbow, Glint, Flash, Tint, Noise, Corner Tint, Alpha |
| Style | Shade, Scanlines, Posterize, Gradient Map, Randomize |
| Reveal | Animate In, Dissolve, Wipe, Cascade |

Every module has a **Weight** you can animate to blend it in and out, and the distortion
modules carry a spread **mask** so an effect can be limited to part of the sprite.

Writing your own is one class:

```csharp
[Serializable]
[SpriteEffectMenu("Custom/My Effect", "What it does.")]
public class MyEffect : SpriteEffectorModule
{
    public float amount = 1f;

    public override LOSpriteStage Stage => LOSpriteStage.Transform;
    public override Vector2Int MinimumGrid => new Vector2Int(8, 8);

    public override void Apply(SpriteEffectContext ctx)
    {
        for (int i = 0; i < ctx.cellCount; i++)
        {
            ref var c = ref ctx.cells[i];
            ctx.OffsetCell(c, new Vector3(0f, c.rnd * amount * ctx.unitSize * m_Weight, 0f));
        }
    }
}
```

It appears in the Add Effect dropdown immediately — there is no registry to keep in sync.

---

## Layers

The **Layers** tab adds extra geometry passes behind the sprite: **Mirror**, **Drop Shadow**,
**3D Extrude** and **Outline**. Every pass is merged into the same vertex stream, so the whole
stack still draws in **one call**. What it costs is vertices, and that is the budget to watch:
the tab shows the running total.

The UI path is capped at 65 000 vertices, since a canvas batch is indexed with 16-bit
indices. Go over it and the layers are dropped for that frame, the sprite still renders, and
you get one warning telling you which knob to turn down.

---

## Performance notes

* One draw call, always — the effect stack and the layer stack both ride on geometry the
  component already owns.
* Nothing allocates once the grid has settled.
* **Max Update Rate** on the Setup tab throttles evaluation; 20–30 Hz is plenty for slow
  ambient motion and saves real battery.
* Grid size is the main cost. `Cells × 4 × (layer passes + 1)` is your vertex count; the
  Layers tab prints it.
* Cells are capped at 16 384 per component, so a mistyped grid on a nine-sliced Image cannot
  blow up a canvas rebuild.

---

## Presets

Save a stack from the inspector's Preset box, or create one via
**Assets ▸ Create ▸ Lost Oasis ▸ Sprite Effector Preset**. Presets carry the modules, the
layers and the grid settings, and the same asset works on both the UI and the 3D component.

```csharp
effector.ApplyPreset(myPreset);
```
