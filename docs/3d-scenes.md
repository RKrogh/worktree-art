# Phase 2: raymarched 3D scenes

Status: planned. The 2D icon set stays the default until a 3D scene earns its place.

## Idea

Draw each worktree's picture as a small 3D scene rendered into coloured text cells:
one ray per cell, signed-distance shapes, lighting mapped onto a glyph ramp and a
colour per material. Inspired by the technique behind the "pelican.ride" ASCII demo.
That page carries no license, so the technique is fair game but its code and scene are not.

## Constraints

- **Sparse rendering.** The tool sits in a terminal pane all day, often in several
  worktrees at once. It draws one still frame, animates for about a second when
  clicked or when Space is pressed (as the 2D spin does), then goes idle again.
  Continuous animation, if ever, is an opt-in flag.
- **Stable identity.** The repository and worktree hash picks the scene, palette and
  camera angle, so a worktree keeps its look across commits and branch switches.
- **Graceful fallback.** The 2D icons remain for small panes, `--once` and `NO_COLOR`.

## Sketch

- `Rendering/`: raymarcher over `System.Numerics.Vector3`, rows in parallel, glyph
  ramp plus 24-bit colour with a 256-colour fallback. Redraw only cells that changed.
- `Scenes/`: one class per scene supplying its shapes, materials, `Update(t)` and
  camera. Scenes reuse the icon themes (a lighthouse with a sweeping beam, a sailboat
  on swell, Saturn's rings) so 2D and 3D share names.
- Tests: render each scene at a fixed time into text and compare against reference
  files.

## Steps

1. Engine plus one scene behind `--3d`; measure CPU per frame at full-screen size.
2. Changed-cells-only output and the idle policy.
3. More scenes and reference-file tests.
4. Make 3D the default if it holds up.
