# Fifth-pass original stadium and cosmetic meshes

BlendRelay MCP 0.7.9 / Blender 5.3 job `auto-ff8aa9daa1bdf4e1` completed six original FBX exports and round-trip validation. There are now 35 original FBXs on disk. All six use the existing 13 URP materials; no external meshes, textures or materials were downloaded.

| FBX basename | Width × depth × height (m) | Triangles | Role |
| --- | --- | ---: | --- |
| Arena_CircuitRail | 2.530 × 2.530 × 0.027 | 3584 | Cobalt segmented track rails for Circuit |
| Arena_RiftPylon | 2.476 × 2.476 × 0.079 | 4736 | Amber industrial barrier pairs for Rift |
| Arena_VortexFin | 2.554 × 2.479 × 0.065 | 1896 | Swept teal fins for Vortex |
| VFX_CometWake | 0.094 × 0.055 × 0.0045 | 892 | Long swept mint trail with satellite glints |
| VFX_PrismIgnition | 0.122 × 0.112 × 0.022 | 1080 | Six launch petals and rising crystalline flares |
| VFX_AuroraCoronation | 0.104 × 0.098 × 0.054 | 2088 | Six raised aurora curtains and concentric scallops |

All assets have zero origin and export in metres with FBX Y-up/-Z-forward. The stadium ornaments are complete, single-mesh annular sets, not repeatable individual props. Their geometry lies at radius about 1.23–1.28 m and above local Y=0; place one centered model on the existing arena floor at Y=-0.185 m under the dressing root (which already applies WorldScale=10). Select CircuitRail for stadium ID standard, RiftPylon for attack, VortexFin for bank. The largest ornament is still outside the existing 0.734 m podium radius, and all are low-profile. Camera clearance and scene appearance require runtime verification; these meshes are not physical obstacles and must not be assigned simulation colliders.

## Catalog and shop

The original four cosmetics retain their IDs, order, names, descriptions, prices, requirements and tints. New definitions are appended; the existing shop, inventory, ownership and replay flows resolve cosmetic IDs through the catalog.

| ID | Display name | Kind | SUPI | Required level | Visual |
| --- | --- | --- | ---: | ---: | --- |
| cosmetic_comet | Comet wake | Trail | 260 | 2 | CometWake |
| cosmetic_prism | Prism ignition | Launch | 280 | 3 | PrismIgnition |
| cosmetic_aurora | Aurora coronation | Victory | 380 | 4 | AuroraCoronation |

The catalog now exposes six new model references and `CosmeticModel(CosmeticDefinition)` for preview assignment. The appended `CosmeticVisual` enum uses explicit numeric values; zero is the existing default, with the original Ember ID recognized even if its saved visual field is zero. The builder assigns the visual field and model without overwriting existing prices/tints or IDs. Launch and victory effects use the new overloads `LaunchPulse(Vector3,CosmeticDefinition)` and `VictoryCrown(Vector3,CosmeticDefinition)`, with previous Color overloads retained. RenderTrail selects one active mesh; clear, disable, reduced motion and destruction cover the additional bounded pools. Missing model references fall back to the previous effect where available.

## Reproduce and verify

Invoke BlendRelay MCP `execute_blender_python` with `save_checkpoint: false`:

```python
p = r"D:\Unity\Beyblade\Beyblade\Assets\Project\Art\GenerateFifthPassAssets.py"
exec(compile(open(p, encoding="utf-8").read(), p, "exec"), {"__file__": p})
```

The generator uses an isolated temporary scene, exports each custom mesh, reimports it and checks single mesh, zero origin, triangle count, material name set, topology and bounds. All six source and reimported meshes passed with zero nonmanifold edges and degenerate faces; maximum round-trip bounds deviation was 2.06097e-7 m. Original scene, object/mesh/material/image/collection datablock sets, active object, selection and filepath were restored. All 33 prior FBX and JSON files retained their SHA-256 hashes. Exact measurements and material names are in `Models/Original/FifthPassManifest.json`. Each referenced URP material file was confirmed present. Decorative shells can intersect intentionally; topology checks are not proof of clearance.

No Unity editor or player build was executed for this work. The lead regenerates catalog assets, imports/remaps models and checks actual scene placement, rendering and shop/effect behavior. The manifest records Blender validation, not Unity runtime results.
