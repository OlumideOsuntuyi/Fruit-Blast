# Changelog

## 1.1.0 — fixes and rebuilds

### Fixed: text degraded every time an effect was added or removed
`Capture()` snapshotted TMP's `meshInfo` arrays — which are the *same arrays* the effector
writes its deformed output into. Capturing without regenerating therefore recorded the previous
frame's distortion as the new rest pose, and the error compounded on every capture. Capture now
forces a full `ForceMeshUpdate` first, so the snapshot is always TMP's pristine layout.

Related: `UpdateVertexData` does not grow the mesh bounds, so world-space text whose vertices
moved outside the original bounds was frustum-culled and appeared to vanish. Bounds are now
recalculated after write-back.

### Fixed: world-space (3D) text rendered nothing
The shader used `ZTest [unity_GUIZTestMode]`, a variable only defined by a Canvas. Outside one
it resolved to an invalid compare function. Depth state is now explicit via `_ZTestMode` and
`_ZWrite`, defaulting to Less Equal / off, and the material creator picks Always for UI and
Less Equal for world text.

`Cull When Invisible` also defaulted to on, and `Renderer.isVisible` is false until an object
has been drawn once — freshly spawned world text stayed undeformed. It now defaults to off, and
the first evaluation is always allowed through regardless.

### Fixed: MaskableGraphic without a CanvasRenderer
`TextEffectorLayerGraphic` now declares `[RequireComponent]` for both `CanvasRenderer` and
`RectTransform`, the renderer adds the `CanvasRenderer` before the graphic, and every access
goes through `EnsureRenderer()` which adds one if it is somehow still missing.

### Rebuilt: layer renderer
Every pass is merged into one mesh per (group, material) instead of getting its own GameObject.

- The whole layer stack is now **one extra draw call per material** instead of one per copy.
- Painter order is simply emission order, so no sibling-index juggling between passes.
- The Canvas and world-space paths now share all geometry code.
- Normals and tangents are carried through, so the stock non-mobile TMP SDF shader works on
  layers too.
- Index format upgrades to 32-bit automatically past 65k vertices.

### Rebuilt: 3D extrusion
Modes are now Flat / Depth / Straight, where Depth and Straight write **real Z** for genuine
parallax under a perspective camera. Added `Lit` shading from a light direction, ambient
occlusion where the wall meets the face, and an optional front chamfer. Steps raised to 64
(they are nearly free now).

`PerspectiveWarp` gained a **True Z** projection that writes real depth instead of faking the
divide — the correct mode for world-space text.

### Rebuilt: outline
- Modes: Ring / Box / Cross / **SDF**. SDF emits no geometry at all and drives the font
  material's per-pixel outline instead, which is both the sharpest and the cheapest option.
- Thickness in **em** so it tracks the font size.
- Two-tone colour ramp around the ring, soft multi-radius edges, ring rotation and speed.
- Optional second outline with its own gap, thickness and colour.
- Per-pixel outline in the shader is now a proper two-ring model with a transparent gap band.

### Other
- All layer sizes are em-based by default, switchable per set.
- Shadow gained a Z offset and a golden-angle blur scatter.
- `TextEffectContext.emSize` added for font-relative sizing in custom modules.
- Layers tab now reports copies, merged draw calls and estimated vertices.

## 1.0.0
- First release.
