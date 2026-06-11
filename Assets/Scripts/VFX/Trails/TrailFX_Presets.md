# TrailFX Shader — Material Presets
Three materials use the same `TrailFX.shader`; only the Inspector values differ.

---

## 1 · _trail — Normal (clean, cold plasma)

| Property | Value |
|---|---|
| Head Color (HDR) | `(0.2, 0.6, 1.0, 1.0)` × intensity 3 |
| Mid Color (HDR) | `(0.5, 0.2, 1.0, 0.9)` × intensity 2 |
| Tail Color (HDR) | `(0.0, 0.1, 0.4, 0.0)` |
| Mid Point | 0.5 |
| Emission Strength | 2.5 |
| Hue Shift Speed | 0.8 |
| Hue Shift Amount | 0.2 |
| Scroll Speed | 1.5 |
| Pulse Speed / Amount | 3.0 / 0.15 |
| Travel Wave Speed / Strength / Freq | 5 / 0.2 / 6 |
| Distort Amount / Speed | 0.03 / 2.0 |
| Core Glow / Width | 2.0 / 0.3 |
| Edge Glow / Width | 1.0 / 0.12 |
| Sparkle Intensity / Density | 0.8 / 50 |
| Speed Lines Intensity | 0.3 |
| Noise Erosion | 0.1 |
| Head Fade / Tail Fade Start | 0.04 / 0.75 |
| Soft Particles | ON |
| Src Blend / Dst Blend | SrcAlpha / One (additive) |

---

## 2 · _passTrail — Pass Multiplier (hot gold/green rush)

| Property | Value |
|---|---|
| Head Color (HDR) | `(1.0, 0.9, 0.1, 1.0)` × intensity 4 |
| Mid Color (HDR) | `(0.2, 1.0, 0.3, 0.9)` × intensity 3 |
| Tail Color (HDR) | `(0.05, 0.3, 0.0, 0.0)` |
| Mid Point | 0.4 |
| Emission Strength | 4.0 |
| Hue Shift Speed | 2.5 |
| Hue Shift Amount | 0.35 |
| Scroll Speed | 3.0 |
| Pulse Speed / Amount | 6.0 / 0.35 |
| Travel Wave Speed / Strength / Freq | 10 / 0.45 / 10 |
| Distort Amount / Speed / Freq A | 0.06 / 3.5 / 8 |
| Core Glow / Width | 4.0 / 0.25 |
| Edge Glow / Width | 3.0 / 0.08 |
| Sparkle Intensity / Density / Speed | 2.5 / 80 / 8 |
| Speed Lines Intensity / Count | 1.2 / 16 |
| Noise Erosion | 0.05 |
| Head Fade / Tail Fade Start | 0.03 / 0.65 |
| Soft Particles | ON |
| Src/Dst Blend | SrcAlpha / One |

> **Tip:** Pair with a post-process Bloom threshold of ~0.8 and intensity 1.5 — the gold core
> should blow out beautifully when the multiplier chain runs hot.

---

## 3 · _boostTrail — Nitro Boost (furious red/orange smear)

| Property | Value |
|---|---|
| Head Color (HDR) | `(1.0, 0.3, 0.0, 1.0)` × intensity 6 |
| Mid Color (HDR) | `(1.0, 0.05, 0.3, 1.0)` × intensity 4 |
| Tail Color (HDR) | `(0.1, 0.0, 0.0, 0.0)` |
| Mid Point | 0.3 |
| Emission Strength | 6.0 |
| Hue Shift Speed | 0 (disabled — keep it red-hot) |
| Scroll Speed | 5.0 |
| Pulse Speed / Amount | 8.0 / 0.45 |
| Travel Wave Speed / Strength / Freq | 14 / 0.5 / 12 |
| Distort Amount / Speed / Freq A / Freq B | 0.09 / 4.5 / 10 / 6 |
| Core Glow / Width | 6.0 / 0.2 |
| Edge Glow / Width | 4.0 / 0.07 |
| Sparkle Intensity / Density / Speed | 3.5 / 100 / 10 |
| Speed Lines Intensity / Count / Sharpness | 2.0 / 20 / 12 |
| Noise Erosion | 0.18 (adds raggedness / fire feel) |
| Head Fade Length | 0.02 |
| Tail Fade Start | 0.55 |
| Soft Particles | ON, Near=0.02, Far=0.3 |
| Src/Dst Blend | SrcAlpha / One |

> **Tip:** Give this trail renderer a shorter `Time` value (0.08 s) and a wider
> `Start Width` than the other two so it physically dominates the screen during boost.

---

## Setup checklist

1. **URP Renderer Asset** → tick *Depth Texture* (required for Soft Particles).
2. **Post Processing** → Bloom with *High Quality Filtering* on; threshold ≈ 0.9, intensity ≈ 1.5.
3. Assign `TrailFX.shader` to a new Material → set values from the table above → drag material
   into the corresponding `TrailRenderer` field on `PlayerController`.
4. In `PlayerController`, `UpdateTrails()` already calls `SetTrail()` each frame to swap
   `emitting` on the correct renderer — no additional scripting needed.
5. For `_NoiseTex`, any seamlessly-tiling grayscale noise texture works well (e.g. the free
   *Tileable Perlin noise* pack, or generate one in Substance/GIMP). Leave as `white` to rely
   purely on the built-in procedural fBm.
