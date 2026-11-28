# Blood altar

`blood_altar.fbx` references both `blood_altar.png` (diffuse color) and
`blood_altar_normal.png` (the material's `NormalMap` connection). Keep all three
files together. Mesh geometry, UV coordinates, transforms and scale are unchanged.

The normal map is a 512 x 512 RGB tangent-space map using OpenGL (+Y). It adds
subtle stone grain, cracks and scratches inferred from the color atlas; it is
not a normal bake from a high-poly model. It was generated with the built-in
imagegen tool using `blood_altar_normal.prompt.txt`, then resized and conditioned
in Blender: corrected the flat X/Y baseline, reduced relief, normalized vectors,
and set unused atlas pixels to neutral `(128, 128, 255)` with one-pixel padding.

`blood_altar_normal_preview.png` shows the exported geometry with the color map
and normal map applied in Blender using a tangent-space Normal Map node, strength
1.0, and the normal texture interpreted as Non-Color data. This preview is not
an in-game Valheim capture.

For Unity, set the texture's **Texture Type** to **Normal map**, leave
**Create from Grayscale** and **Flip Green Channel** disabled, and check that the
imported material has this texture in its Normal Map slot. Use calculated MikkTSpace
tangents. Some importers need the material texture assigned manually.

Re-exporting from Blockbench can overwrite the manually added FBX normal-map
connection. Preserve the normal PNG and reconnect it if that happens. These
source assets feed the embedded runtime mesh and textures described below.

Validation: strict ufbx import accepted the file and reported an enabled normal-map
texture connection; geometry stayed byte-identical to the original staged export;
all normal vectors have positive Z and unit length within 8-bit quantization.

## Runtime station

`blood_altar` is a level-one crafting station in **Hammer → Crafting**. Its build
recipe is **Stone ×10 + Ruby ×5 + Surtling core ×4 + Vampire rune ×1**. Building
does not require another station; using it does not require a roof or fire. All
four ingredients are recoverable on dismantling. It has stone wear/support
behavior, does not burn or suffer rain wear, and has mesh collision matching the
exported geometry. No item recipes or repairs are assigned to this station yet.
Future item recipes can use `CraftingStation = BloodAltar.PrefabName` (`blood_altar`).

Regenerate the runtime mesh after changing the FBX, from the repository root:

```sh
python3 Vampirizm/Assets/blood_altar/export_mesh.py
```

The exporter uses Python's standard library and handles this Blockbench ASCII
FBX layout: root-level translated meshes, convex polygons, direct face normals
and per-corner UVs. Bake rotations, scaling and parent transforms before exporting;
unsupported transforms or attribute layouts fail explicitly. It converts
centimetres to Unity metres, reflects Z, reverses triangle winding, and records
the source FBX SHA-256 in `blood_altar.json`. The current mesh contains 796 face
vertices and 386 triangles, measuring 1.25 × 0.828125 × 1.625 metres (X/Y/Z).

`BloodAltarModel` keeps the vanilla workbench's station interaction, networking,
build-radius marker and PlayerBase/station triggers, and replaces its visuals,
physical colliders and snap points. The model preserves the exported normals
and calculates tangents at runtime. A non-convex mesh collider follows the exported
geometry, and a 1 × 0.025 × 1 metre box at the bottom plane provides ground contact
for hammer placement. Valheim skips non-convex mesh colliders in its placement
closest-point calculation; without this sole the preview and placed altar are
offset far from the cursor. The box leaves the rest of the hollow base open.
Its material uses vanilla stone lighting with `_RippleDistance = 0`. The cloned
stone floor material otherwise displaces vertices by up to 0.1 metres in world
space, visibly bending the table's right-angle corners while leaving collision
and normals unchanged. The source and runtime tabletop corners are exactly 90°.
The PNG normal map is loaded into a linear texture and packed for Unity normal
unpacking, with atlas tiling reset to 1 and strength 1. The installed game's
`Custom/Piece` fragment shader samples `_BumpMap` directly; `_NORMALMAP` is also
enabled for the Standard shader fallback. Registration logs the normal map's
dimensions and selected shader, or warns if the shader has no normal map slot.
The relief is deliberately subtle and changes lighting, not the mesh silhouette.
The hammer icon comes specifically from **`../blood_altar.png`**;
the world color atlas comes from **`blood_altar.png` in this directory**.
Mesh JSON, both world textures and the icon are embedded in `Vampirizm.dll`.
Players need neither the FBX nor Python.

## Ambient effects

`BloodAltarEffects` adds four continuously looping particle layers using
materials and textures from the installed game:

- **Dark base wisps:** `wraith_smoke` from `vfx_ghost_spawn`, tinted almost black
  with a trace of burgundy. A low elliptical ring drifts up around the base.
- **Soft red haze:** `grave_fog` from `vfx_odin_despawn`, tinted crimson, spread
  just above the tabletop and slowly rising. A dim, shadowless red point light
  gives the stonework a nearby glow (range 2.4 m, intensity 1.0).
- **Floating blood drops:** `water_drop_noemissive` from `fx_bloodweapon_hit`,
  tinted blood red and emitted sparsely above the table, with gentle upward
  motion and sideways drift. This textured, alpha-blended material avoids the
  hard rectangular billboards of `vfx_BloodHit`'s untextured cutout material.
- **Red glints:** `light_glow` from `Pickable_Thistle`, tinted red. Small luminous
  motes hover over the model, briefly brighten twice, then fade. These use the
  native flare material so they stay visible in shadow.

The emitters are authored for this altar's scale; the full vanilla effect prefabs
are never spawned. Only the named materials are copied, so the original effects
are unchanged and no impact splashes or other effect layers are included. No new
textures or asset bundles are required. All layers fade and vary in size over
their lifetime, with low-strength noise to soften their movement.
Emission rates are 36 dark wisps, 20 haze particles, 10 blood drops and 8 red
glints per second.

These are local children of each altar, including existing saved altars when
loaded and the hammer preview. They require no extra network objects or RPCs and
are removed with the altar. The four systems allow at most 240 particles per
altar and pause simulation while offscreen. Dedicated servers skip creating the
ambience. If a named material is unavailable, that layer is skipped with a warning.

## In-game checks

Build with all four materials discovered and check the hammer category, icon and
cost. Place and rotate it on terrain and floors, inspect its texture/normal
lighting and collision, and use trophies on the altar outdoors without a nearby fire.
The altar has no crafting station or inherited station volumes. Damage and repair it
with the hammer, dismantle it and check all four ingredient refunds. Save/reload
the world and check placement persistence. With two clients, check that both see
the model and can use the sacrificial table. Inspect the dark base wisps, red tabletop haze
and rising droplets and red glints in daylight and at night, including multiple
nearby altars. Check that the stonework stays visible, the red light remains
subtle, and moving the hammer preview leaves no particle trail. Reload a saved
altar, dismantle it, and check that its particles and light disappear with it.
These checks require Valheim; a successful
build and mesh validation do not exercise world interaction or multiplayer.


## Sacrifice presentation

`BloodAltarRitualEffect` reads a committed altar timestamp to show the current
ritual phase, including to late observers. A donor kill schedules the ritual one
second ahead; during that delay, embers orbit the altar while the recipient can
finish their attack. Rig ownership, ability interruption, opening audio and the
action lock begin only at the scheduled start. Reward and completion timing use
the same delayed timestamp. It lifts only `Player/Visual`, restores
its original local position on all exit paths, and leaves the collider/root grounded.
During ascent it plays the native Forsaken Power (`GuardianPower`) gesture, holds
the raised-arm pose while suspended, and finishes the gesture during settling.
The pose follows the committed ritual clock for every observer, including late
arrivals. An event-free copy of the clip supplies only bone rotations, so it does
not activate a Forsaken Power, spend its cooldown, or add root motion. Completion
and cancellation restore the underlying pose and release the copied clip.
Blood motes converge on the chest bone, with a chest-height fallback.
`BloodAltarRitualVisuals` adds counter-rotating blood circles, rising spiral embers,
three short altar-to-chest lightning arcs, and three branching overhead strikes
with an expanding ground shockwave at the award. Crimson light pulses during the
buildup, flashes pink-white with the lightning and fades through settling.
Opening, impact and thunder sounds use `sfx_greydwarf_shaman_heal`,
`sfx_perfectblock` and `sfx_staffthunderblood_thunder` prefabs. Lightning is cosmetic line geometry;
it never spawns damaging lightning prefabs or changes weather. Timing and bolt
jitter follow the committed timestamp and ritual ID, including for late observers;
expired strike audio is skipped. All ritual-owned lines, sparks and light are
removed on completion, death, teleport or other cancellation. Dedicated servers
skip particle/light/audio allocation. Award delivery uses the persisted transaction,
independently of cosmetic assets. The continuously looping ambience remains separate.
