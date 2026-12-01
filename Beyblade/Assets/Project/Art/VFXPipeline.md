# Original VFX meshes

Created and exported by BlendRelay MCP 0.7.9 / Blender 5.3, job `auto-2bfcbe854a34f9e8` (complete). All meshes are original custom geometry; no stock meshes or textures.

| FBX filename | Geometry | Authored scale (metres) | Triangles |
| --- | --- | --- | ---: |
| VFX_ImpactRing | Two concentric rings plus eight tapered accent segments | 0.10 diameter, 0.0014 thickness | 1120 |
| VFX_Spark | Two layered tapered directional shards | 0.0245 length, 0.006 width | 56 |
| VFX_SparkBurst | 17 radial and upward shards | 0.0634 × 0.0668 horizontal bounds, 0.0203 vertical bounds; max radius ~0.038 | 476 |
| VFX_EnergyTrail | Three tapered concentric ribbons; 129.6° main arc | 0.035 nominal radius, outer trim ~0.043, 0.002 thickness | 652 |
| VFX_ImpactFlash | Eight alternating long and short radial shards | 0.03136 diameter, 0.0035 thickness | 224 |

All pivots are zero. FBX files are in `Assets/Project/Models/Original` and exported Y-up, -Z-forward with metre units. In Unity the ring, trail, and flash sit in the XZ plane. Spark starts at its base and points +Y; rotate its root to aim it. Spark burst originates at the collision point and spreads horizontally/upwards. The trail's head is local +X and its pivot is the spinning top's centre; rotate about Y to follow the top. Position ring and trail slightly above the stadium floor or top surface as appropriate. Ring radius at local scale 1 is 0.05m; scale X/Z by desiredRadius / 0.05. Spark length at scale 1 is 0.0245m. Effects contain no animation, colliders or simulation.

Warm meshes use `VFX_HotCore` and `VFX_AmberGlow`; trail uses `VFX_CyanCore` and `VFX_CyanGlow`. Four matching URP/Lit HDR emissive materials are available in `Assets/Project/Art/OriginalMaterials`. Assign by matching imported material name. Materials are opaque by design; scale and lifetime can animate without material instantiation. For actual alpha fades use an appropriate transparent effect shader or material variant. Bloom depends on camera/postprocessing settings. FBX material names are validated, but Unity rendering and material loading were not tested in this task because no Unity editor commands were authorized.

## Reproduce

Invoke BlendRelay MCP `execute_blender_python` with the script below (adjust path for checkout) and `save_checkpoint: false`.

```python
p = r"D:\Unity\Beyblade\Beyblade\Assets\Project\Art\GenerateOriginalVFX.py"
exec(compile(open(p, encoding="utf-8").read(), p, "exec"), {"__file__": p})
```

The script exports each file from an isolated temporary Blender scene, then imports each FBX into that temporary scene and checks single-mesh structure, origin, triangle count, dimensions and material names. It restores the original scene, selection, active object, filepath and original object/mesh/material/image datablocks; it does not save or replace the user's scene. All five passed topology checks (zero nonmanifold edges and degenerate faces) and round-trip checks; largest bounds delta was 7.16e-9m. Source checks do not rule out intentional intersections of layered decorative shells. `VFXManifest.json` stores actual bounds and validation evidence. Re-running replaces only the five generated VFX FBXs and VFX manifest.
