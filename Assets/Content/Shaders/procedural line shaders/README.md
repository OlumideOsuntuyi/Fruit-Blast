# Fancy URP Shaders — Match-3 Android Game
## Line Renderer + Trail Renderer — State-of-the-Art Procedural Effects

---

## File Structure

```
Assets/
├── Shaders/
│   ├── FancyLineRendererURP.shader     ← Line Renderer shader
│   ├── FancyTrailRendererURP.shader    ← Trail Renderer shader
│   └── FancyEffects_NoiseLib.hlsl      ← Shared HLSL library (optional)
└── Scripts/
    └── FancyEffectsController.cs       ← Runtime controller
```

---

## Quick Setup

### 1. Import Shaders
Place all `.shader` and `.hlsl` files anywhere under `Assets/`.

### 2. Create Materials
- **Right-click** in Project → **Create → Material**
- Set shader: `Custom/URP/FancyLineRenderer` or `Custom/URP/FancyTrailRenderer`

### 3. Assign to Renderer
- Select your `GameObject` with a **Line Renderer** or **Trail Renderer**
- Drag the material onto the renderer's **Material** slot
- Set **Texture Mode** → `Tile` (for repeating patterns) or `Stretch` (for whole-line effects)

### 4. Add Controller (optional but recommended)
```csharp
// Add FancyEffectsController to the same GameObject
// Call from your Match-3 game logic:
var fx = GetComponent<FancyEffectsController>();
fx.OnMatchFound(comboCount);   // on tile match
fx.OnChain(chainLength);        // on combo chain
fx.OnPowerUp();                  // on power-up activation
fx.TriggerBeat();                // generic beat/pulse
fx.SwitchPreset(2);              // change color preset (0-5)
```

### 5. Enable Bloom (essential for best look)
- **URP Asset** → select your URP Renderer asset
- **Post Processing** → enable **Bloom**
- Set **Threshold** = 0.8, **Intensity** = 1.5–3.0
- On your Camera: add **Volume** with **Bloom** override

---

## Line Renderer Shader — Feature Guide

### Core Beam
| Property | Effect |
|----------|--------|
| `_CoreWidth` | Thickness of the bright center beam |
| `_CoreIntensity` | How blindingly bright the core is (HDR) |
| `_CoreSharpness` | Hard vs soft edge falloff |

### Glow
| Property | Effect |
|----------|--------|
| `_GlowInner` / `_GlowOuter` | HDR gradient from center to edge |
| `_GlowWidth` | How wide the soft glow halo extends |
| `_GlowFalloff` | Power curve of glow falloff |
| `_GlowPulseSpeed` | Speed of the breathing pulse |
| `_GlowPulseAmount` | How much the glow breathes |
| `_GlowFlickerSpeed` | Rapid random flicker frequency |

### Energy Bolts
| Property | Effect |
|----------|--------|
| `_BoltSpeed` | How fast bolts travel along the line (-=reverse) |
| `_BoltCount` | Number of simultaneous bolts (1–8) |
| `_BoltWidth` | Width of each bolt band |
| `_BoltNoiseMix` | How much FBM noise warps bolt shape |
| `_BoltJitter` | Random timing offset per bolt |

### Noise (FBM)
| Property | Effect |
|----------|--------|
| `_NoiseScale` | UV scale of noise pattern |
| `_NoiseOctaves` | Detail levels (higher = more complex, slower) |
| `_RidgedNoiseMix` | Mix in sharp-ridged noise for electric look |
| `_NoiseColorMix` | How much noise influences color |

### Domain Warp
| Property | Effect |
|----------|--------|
| `_WarpIterations` | Multi-pass warp depth (1=light, 4=extreme) |
| `_WarpIntensity` | Warp displacement strength |
| `_CurlWarpMix` | Blend between domain warp and curl warp |
| `_CurlIntensity` | Rotational swirl amount |

### Voronoi Sparks
| Property | Effect |
|----------|--------|
| `_SparkDensity` | Cell density (more = smaller sparks) |
| `_SparkThreshold` | Spark visibility cutoff (higher = fewer, brighter) |
| `_SparkFlickerSpeed` | How fast cells animate/move |
| `_SparkOnlyInCore` | Restrict sparks to core beam vs full glow |

### Chromatic Aberration
| Property | Effect |
|----------|--------|
| `_ChromaAmount` | RGB fringing intensity at edges |
| `_ChromaEdgeFocus` | 0 = center fringing, 1 = edge fringing |

---

## Trail Renderer Shader — Unique Features

### Lifetime Fade
The Trail Renderer automatically sets vertex alpha `1` at the **head** (newest) and `0` at the **tail** (oldest). The shader uses this to:
- Fade out tail naturally (`_LifetimeFadePower`)
- Narrow the trail toward the tail (`_TailNarrowPower`)
- Shift hue toward tail (`_TailColorShift`)
- Desaturate toward tail (`_TailSaturationFade`)

### Age Turbulence
Older parts of the trail **warp more** than the fresh head:
- `_TurbulenceMaxAge` — max turbulence at oldest pixels
- `_TurbulenceFreq` — spatial frequency of turbulence
- Creates a natural "dissolving" motion at the tail

### Nebula Swirl
A layered cloud texture that billow in the wake:
- `_NebulaColor` — color of the cloud
- `_NebulaDomainWarp` — how swirly the cloud is
- `_NebulaAgeFade` — makes nebula disappear near head

### Ribbon Sheen
An anisotropic highlight band running across the ribbon:
- `_SheenOffset` — where across the width the highlight sits
- `_SheenOscillate` — makes it shift side-to-side over time
- Strongest at the fresh head, disappears at tail

### Wake Streaks
Thin speed-lines that appear inside the trail volume:
- `_WakeCount` — number of streaks
- `_WakeNoise` — how much streaks bend/warp
- `_WakeAgeFade` — streaks only in older sections

### Ember Discharge
Voronoi-based ember sparks at the **head** of the trail:
- `_EmberHeadWidth` — how far from head embers appear
- `_EmberThreshold` — density of sparks
- `_EmberSpeed` — how fast they drift

### Heat Shimmer
Perlin-noise UV displacement simulating heat haze:
- `_ShimmerAmount` — intensity of distortion
- Very subtle — good for fire/energy trails

---

## Android Performance Tips

### Recommended settings for mobile:
```
_NoiseOctaves = 2-3       (not 5-6)
_WarpIterations = 1-2     (not 3-4)
_BoltCount = 2-3          (not 6-8)
_WakeCount = 2-3
updateEveryNFrames = 2    (on FancyEffectsController)
```

### Shader variants to disable if needed:
- Set `_GlowFlickerAmount = 0` to skip flicker calc
- Set `_ChromaAmount = 0` to skip chromatic aberration samples
- Set `_CurlWarpMix = 0` to use cheaper domain warp only

### LOD suggestion:
- Close range: full quality settings above
- Mid range: reduce octaves, iterations
- Far range: consider swapping to a simple unlit emission shader

---

## Color Presets (built into controller)

| # | Name | Colors |
|---|------|--------|
| 0 | Electric Blue | Blue core, golden bolts |
| 1 | Plasma Purple | Purple, violet, pink sparks |
| 2 | Solar Flare | Orange-red, yellow embers |
| 3 | Acid Green | Neon green, lime sparks |
| 4 | Crimson Pulse | Red, amber bolts |
| 5 | Ice Crystal | White-blue, pure white core |

---

## Integration Example — Match-3 Gem Selection

```csharp
public class GemSelector : MonoBehaviour
{
    LineRenderer selectionLine;
    FancyEffectsController fx;
    int comboCount = 0;

    void Start()
    {
        selectionLine = GetComponent<LineRenderer>();
        fx = GetComponent<FancyEffectsController>();
        // Set preset based on gem colour
        fx.SwitchPreset(gemColorIndex);
    }

    void OnGemAdded()
    {
        comboCount++;
        fx.OnMatchFound(comboCount);
        // Boost bolt speed with chain length
        fx.OnChain(comboCount);
    }

    void OnMatchCleared()
    {
        if (comboCount >= 5) fx.OnPowerUp();
        comboCount = 0;
    }
}
```

---

## URP Render Feature Requirements

The shaders use **Additive blending** (`Blend One One`). This means:
1. They add their colour to whatever is behind them — perfect for glowing effects
2. They are **bloom-amplified** automatically when Bloom post-process is active  
3. They work correctly with **HDR** framebuffer (enable in URP Asset)

Minimum URP version: **10.x** (Unity 2020.3+)  
Recommended: **14.x** (Unity 2022.3 LTS)  
Android: **Vulkan** or **OpenGL ES 3.1+**
