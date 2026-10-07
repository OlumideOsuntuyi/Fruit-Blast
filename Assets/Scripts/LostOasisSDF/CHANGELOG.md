# Changelog

## [1.0.0]

Initial release.

- `SDFTitleBar` with six silhouettes (Plaque, ClassicRibbon, FoldedBanner,
  Pennant, Chevron, Scroll), independent top/bottom superellipse arcs with a
  continuous chamfer→circle→square sharpness slider, arc bias, and an edge
  ribbon with its own arc amount, direction, offset, sharpness, rounding and
  slant.
- `SDFStar`, 3–24 points, closed-form inner-radius solve, independent tip and
  inner-corner rounding, twist, per-point jitter.
- `SDFRectangle` with six per-corner treatments (Sharp, Round, Chamfer,
  RoundedChamfer, Step, Scoop), plus skew and taper.
- Shared effects: fill with optional independent fill shape, five gradation
  modes with dither, outline with three alignments, bevel with four profiles and
  Blinn-Phong specular, drop and inner shadow with approximate and exact modes,
  specular highlights (ovals / rectangle / both), eight procedural patterns with
  five blend modes.
- GPU-driven idle/active animation with an eleven-parameter two-column editor
  and one-click presets. `SDFStateAnimator` wires it to pointer events.
- One HLSL uber shader, 41 local shader_features, shared-material cache,
  four-vertex meshes, shape-accurate raycasting.
- Editor tooling: material library, shader variant collector, keyword usage
  report, per-shape inspectors with live cost read-out.
