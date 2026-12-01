# Original asset pipeline

The models in `Assets/Project/Models/Original` were authored procedurally in Blender 5.3 using the actual BlendRelay MCP 0.7.9 `execute_blender_python` tool (job `auto-8205e56a580af265`, complete). No third-party model downloads, external textures, or branded meshes are used. The generator `GenerateOriginalAssets.py` builds custom profiled, lobed and chamfered meshes with material zones, not Blender stock primitives. The source is reproducible and does not require a saved `.blend` file.

## Asset index

| Model filenames (without `.fbx`) | Purpose | Nominal dimensions |
| --- | --- | --- |
| Blade_Striker, Blade_Guardian, Blade_Endurance, Blade_Cyclone | Four swept/lobed impact ring profiles, each with different silhouette and trim | Radius ~0.035–0.040 m, height band 0.028–0.048 m |
| Ratchet_Assault, Ratchet_Bastion, Ratchet_Balance | Three toothed ratchets | Radius ~0.022–0.024 m, height band 0.015–0.028 m |
| Tip_Rush, Tip_Anchor, Tip_Drift | Flat, pointed, and rounded contact tips | Radius 0.0115 m at collar, height band 0–0.015 m |
| Stadium_Classic, Stadium_Apex, Stadium_Vortex | Concave arena floors, raised wall, rim stripes, perimeter trim | Nominal play radii 0.48, 0.43, 0.56 m respectively; exterior lip extends beyond these radii |
| Launcher_Ripcord | Beveled grip, spindle and ripcord handle | 0.204 × 0.055 × 0.062 m |
| Arena_Podium | Layered pedestal with trim and fixtures | Diameter 1.468 m; upper surface at −0.046 m |
| Arena_Environment | Circular platform with accents and perimeter pylons | Diameter 2.98 m; upper floor at −0.19 m |

All origins are `(0, 0, 0)` and scale is one metre per Blender unit. FBX export uses Y-up and -Z-forward; in Unity, the top's Y=0 is its ground contact. Instantiate blade, ratchet and tip at the same local position, rotation and scale under one top root. The full authored stack height is 0.048 m; if gameplay requires 0.024 m, set the visual root's Y scale to 0.5, keeping X/Z independently matched to the gameplay radius. The visual stadium's centre is Y=0; its underside extends to Y=-0.045. Place podium and environment at the same origin. Use custom simulation for collision and vertical positioning; model render meshes are not intended as physics colliders.

## Unity integration

Unity imports the `.fbx` files under Assets automatically. In an editor setup script, use `AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Project/Models/Original/Blade_Striker.fbx")` (or the other filename) and assign the imported model as a serialized reference in a prefab or content asset for player builds. Do not use `AssetDatabase` in runtime code. Each FBX contains a single mesh object with named material slots, including `BCS_SatinAlloy`, `BCS_DarkGraphite`, `BCS_Crimson`, `BCS_Cobalt`, `BCS_Amber`, `BCS_PaleCeramic`, `BCS_StadiumFloor`, `BCS_StadiumRim` and `BCS_GlassTeal`. Nine matching standalone URP/Lit materials are provided under `Assets/Project/Art/OriginalMaterials`; assign the matching material by name to each renderer slot in the generated prefab, or remap the importer. Their metallic values are preserved and smoothness is 1 minus Blender roughness. GlassTeal is opaque accent trim; its shader does not implement actual translucency. No UV textures are required. Detailed shells and decorative fasteners may overlap intentionally.

## Reproduction and validation

1. Start Blender and confirm the BlendRelay extension is connected with Python execution allowed. `blendrelay-mcp doctor` reported PASS (0 errors, 0 warnings); `blendrelay_blender_sessions` returned the connected Blender 5.3 instance, and `get_scene_info` confirmed an unsaved, empty original scene.
2. Invoke the MCP `execute_blender_python` tool, with `save_checkpoint: false` and `code` equivalent to the following (substitute the checkout's actual path):

   ```python
   p = r"D:\Unity\Beyblade\Beyblade\Assets\Project\Art\GenerateOriginalAssets.py"
   exec(compile(open(p, encoding="utf-8").read(), p, "exec"), {"__file__": p})
   ```

   The script makes a separate temporary scene, creates and exports the 16 meshes, restores the original active scene and selection, deletes the temporary scene and its generated datablocks, and asserts the original filename, selection and object list are preserved. Re-running intentionally replaces the generated FBX files and manifest; do not run while editing those generated FBXs manually.
3. `AssetManifest.json` records actual source bounds (Blender Z-up), pivot, vertex and triangulated face counts, byte lengths and mesh validation results for all 16 exported models. Blender validated each mesh's face data, recalculated normals, and checked for nonmanifold edges and zero-area faces: all 16 passed with zero errors. This is a topology check, not a full self-intersection or collision clearance analysis.
4. Run `ValidateOriginalAssets.py` in the same way as the generator. Actual BlendRelay job `auto-66a62ddc5875cd5f` reimported all 16 FBXs into an isolated scene and passed the scale, bounds, pivot and material-name checks. Largest bounds delta was 0.000000501 m. Results are in `FBXRoundTrip.json`, including each model's used materials.
5. Unity Editor.log recorded successful imports for all 16 models and all nine standalone URP materials. The model importer settings show global scale 1, file units and scale enabled, material import enabled, axis conversion not baked, and automatic colliders disabled. The runtime render and material appearance still require verification in the game scene.

The floor profile, for radius fraction `r/R`, is centre Y=0, 0.12=0.001 m, 0.39=0.075 times bank height, 0.62=0.28 times bank height, 0.82=0.61 times bank height, and 0.92=bank height. At 0.96 the wall begins at bank height plus 0.012 m; maximum rim height is bank height plus 0.052 m. Bank heights are 0.040 m (Classic), 0.055 m (Vortex), and 0.065 m (Apex). Vortex and Apex are subtly lobed; outer radius modulation is up to ±2.5%.

The first command submission using a large PowerShell JSON serialization stalled before the MCP gateway; it was interrupted without a submitted edit. The successful request invoked the generator file through the same MCP gateway using a compact JSON-RPC tool call. The original unsaved scene was not saved or replaced.
