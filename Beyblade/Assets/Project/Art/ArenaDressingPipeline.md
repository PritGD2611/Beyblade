# Arena dressing and cosmetic effects

Eight original mesh assets were authored in Blender 5.3 through BlendRelay MCP 0.7.9 job `auto-2d48268523c9259b`, which completed successfully. They extend the existing arena environment, podium, three stadiums and VFX sets without replacing any of their files. All dimensions are in metres.

| FBX basename | Width × depth × height (Unity-oriented) | Triangles | Suggested use |
| --- | --- | ---: | --- |
| Arena_LightTower | 0.128 × 0.128 × 0.300 | 984 | Four rear/side perimeter luminaires, radius ~1.0 m; omit foreground towers if they obscure the stadium |
| Arena_BannerPanel | 0.190 × 0.064 × 0.245 | 504 | Two or four perimeter panels, radius ~1.12 m; double-sided original insignia |
| Arena_Console | 0.126 × 0.093 × 0.160 | 552 | Two technical stations, radius ~0.90 m; sloping display and buttons |
| Arena_FloorAccents | 2.160 × 2.160 × 0.004 | 4096 | One centered annular floor overlay, inner radius 0.785 m, outer radius 1.080 m |
| Arena_RimBeacon | 0.054 × 0.054 × 0.090 | 420 | Four to eight modular light markers outside the stadium/podium |
| VFX_LaunchPulse | 0.110 × 0.105 × 0.002 | 1104 | Short cyan segmented launch ring, centered on launch position; scale outward |
| VFX_VictoryCrown | 0.090 × 0.090 × 0.038 | 1280 | Gold crown with eight rising facets, centered just above the winning top |
| VFX_SpinHalo | 0.083 × 0.084 × 0.002 | 888 | Three tapered cyan orbit segments; rotate about Y on a top's visual effect root |

## Placement and palette

Each FBX contains a single mesh with zero origin. Environment fixtures have base pivots at local Y=0. Position the floor overlay at Y=-0.185 (the authored Arena_Environment floor is Y=-0.19). Set tower, banner and console bases at Y=-0.19 when using that floor. The podium's outer radius is 0.734 m, so floor-supported beacons at radius 0.78 m or more work with all three stadiums and avoid clipping the podium. If the game provides a raised support surface, beacons can instead be placed at stadium radius +0.09 m, accounting for their own 0.027 m radius and the local support height. Do not place fixtures on the playable bowl or use them as simulation colliders. The annular floor overlay clears the podium and the largest stadium. Placement values are recommendations in the existing unscaled arena coordinate system, not new physics parameters.

VFX_LaunchPulse and VFX_SpinHalo lie in XZ with +/-0.001 m vertical thickness. VFX_VictoryCrown starts at Y=0 and rises to Y=0.038 m. These cosmetic meshes are independent of stadium selection and should have no effect on simulation or multiplayer authority. The launch pulse can be positioned just above the launch surface, while the halo and crown can be attached above the blade using a visual root separate from spin or tilt if desired. Animate scale/rotation/lifetime in Unity; no animations are baked. Match cosmetic scale to actual rendered top radius.

All models reuse existing BCS_* and VFX_* material slots. No new shader or material is required. The environment shares dark graphite, satin alloy, stadium rim, teal and cyan accents with existing models. The floor has cobalt and amber markings; warm victory crown uses VFX_AmberGlow and VFX_HotCore. Use the existing URP/Lit assets in `Art/OriginalMaterials`, resolving slots by name. Emissive fixtures are visual meshes only; they do not include actual light components. Bloom requires an appropriate camera/postprocess configuration, and opaque emissive materials cannot fade by alpha without a compatible variant.

## Reproducibility and validation

Invoke BlendRelay MCP `execute_blender_python` using the generator (adjust the checkout path as necessary), with `save_checkpoint: false`.

```python
p = r"D:\Unity\Beyblade\Beyblade\Assets\Project\Art\GenerateArenaDressing.py"
exec(compile(open(p, encoding="utf-8").read(), p, "exec"), {"__file__": p})
```

The generator creates a temporary scene, builds profiled and beveled shells with geometric accents, exports FBXs in metre units with Y-up/-Z-forward, and reimports each in the same temporary scene. It checks one mesh per asset, zero origin, exact material-name set and triangle count, and bounds within 0.00001 m. Both source and reimport topology checks passed with zero nonmanifold edges and zero degenerate faces for all eight. The maximum round-trip bounds delta was 1.75954e-7 m. The generator restores original scene, selection, active object, original filename, and original object/mesh/material/image/collection datablock sets. It compares SHA-256 for all prior FBX and JSON files; all 24 were unchanged in the successful run. Decorative shells can overlap intentionally; these tests do not establish absence of mesh self-intersections.

Evidence is in `Models/Original/DressingManifest.json`; the existing 21 FBXs and their three prior manifests remain unchanged. No Unity Editor commands, scene or catalog edits were made. Unity import, game placement, material remapping and visual appearance remain integration checks. The generator is repeatable and replaces only these eight new exports and their manifest.
