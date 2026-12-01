# Prestige final FBX audit — ninth pass

Independent Blender 5.3.0 headless audit, 2026-12-01. No source FBX, existing source scene, Unity asset or production code modified. Reproduce from the project root:

```powershell
& 'C:\Program Files\Blender Foundation\Blender 5.3\blender.exe' -b -t 3 --python-exit-code 1 --python Documentation/ArtSource/PrestigeAudit.py
```

Result: exit 0, `PRESTIGE_AUDIT_PASS 17`. The script imports each FBX into a fresh empty Blender scene, measures transformed mesh vertices and triangulated faces, checks pivot, materials, dimensions and mesh-only contents, and prints SHA-256 hashes and JSON. All seven underbody/pedestal hashes and material lists agree with Prestige_Underbody_validation.json; all five A-blade measurements agree with the existing BladeRoundTrip.json. Blender coordinates are XY horizontal, Z up, metres. The A/B/underbody authoring scripts export -Z forward, Y up; A and underbody use FBX_SCALE_UNITS, B uses FBX_SCALE_ALL. Both roundtrip accurately in Blender; Unity import scale is a separate check.

| Asset | Meshes | Vertices | Triangles | Used material slots | Radius mm | Height mm | Max AABB half-width mm | Old arena radius excess | AABB center shift mm |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Ember | 7 | 12153 | 23990 | 7 | 37 | 9 | 33.5260 | 10.36% | 4.073 |
| Aegis | 5 | 18808 | 37024 | 5 | 37 | 9 | 36.6008 | 1.09% | 0 |
| Zephyr | 6 | 15684 | 30924 | 6 | 37 | 9 | 32.1428 | 15.11% | 0 |
| Nova | 5 | 15024 | 29600 | 5 | 37 | 9 | 36.9777 | 0.06% | 0 |
| Inferno | 6 | 17734 | 34916 | 6 | 37 | 9 | 35.2555 | 4.95% | 2.572 |
| Tempest | 1 | 18688 | 37088 | 5 | 37 | 9 | 36.8588 | 0.38% | 0 |
| Obsidian | 1 | 17856 | 35440 | 4 | 37 | 9 | 32.9005 | 12.46% | 0 |
| Solaris | 1 | 19956 | 39552 | 6 | 37 | 9 | 37.0000 | 0% | 0 |
| Frostbite | 1 | 20844 | 41304 | 5 | 37 | 9 | 36.9097 | 0.24% | 0 |
| Venom | 1 | 18920 | 37552 | 5 | 37 | 9 | 33.5094 | 10.42% | 0 |
| Ratchet Core | 1 | 6528 | 12936 | 4 | 23.3694 | 6.25 | 23.3000 | 0.30% | 0 |
| Ratchet Anchor | 1 | 7176 | 14176 | 4 | 23.8537 | 7 | 23.8000 | 0.23% | 0 |
| Ratchet Feather | 1 | 6204 | 12316 | 4 | 23.0957 | 5.7 | 21.3250 | 8.30% | 1.697 |
| Tip Rush | 1 | 3952 | 7848 | 5 | 8.9000 | 9.4 | 8.9000 | 0% | 0 |
| Tip Orbit | 1 | 4800 | 9472 | 4 | 8.6000 | 9.8 | 8.6000 | 0% | 0 |
| Tip Glide | 1 | 3852 | 7660 | 5 | 8.3000 | 10 | 8.3000 | 0% | 0 |
| Showcase pedestal | 1 | 13568 | 26800 | 6 | 58 | 15 | 58.0000 | 0% | 0 |

All origins are zero; base elevation error is below 9 nanometres on reimport. All material slots are used and reference the allowed exact Prestige names. Near-zero triangle areas (<1e-15 square metres) occur in A blades: Ember 73, Aegis 160, Zephyr 64, Nova 112, Inferno 120 (529 total); B blades, ratchets, tips and pedestal have none at this threshold. The small A count is a potential normals/import cleanup issue, not evidence of visible artifacts; inspect imported shading before considering any edits.

## Runtime scaling

The previous `max(bounds.extents.x,bounds.extents.z)` sizing exaggerated diagonal/asymmetric radial geometry as tabulated. In the previous preview path, shifting XZ by the AABB center additionally increased maximum radius error for Ember to 21.49%, Inferno to 11.78%, Feather to 14.02%, and displaced their authored spin axes. The measured pivot is intentional: keep it centered on the assembled top and correct vertical min only.

Current source inspected after other workers' fixes:

- `PrestigeContentBuilder.Bind` assigns `AuthoredVisualRadius` 0.037 for all ten blades and 0.023369/0.023854/0.023096/0.0089/0.0086/0.0083 for the six modules. All agree with actual Blender measurements to within 0.5 micrometres. Existing gameplay radii and heights remain authoritative.
- `ArenaPresentation.CreateTop` now scales horizontal radius by catalog radius * WorldScale / authored radius, vertical by catalog height * WorldScale / imported height. Ground pivot retained; legacy missing metadata uses bounds fallback.
- `ModelPreview.ShowParts` uses the same authored radius after a finite/sanity check, preserves XZ origin, corrects minimum Y, and uniformly frames the entire assembled top. Swept AABB framing remains deliberately conservative.
- The pedestal is rotationally symmetric in extent, so AABB diameter fitting is adequate.
- Importer sets isReadable=false: do not rely on runtime Mesh.vertices for measurement. At audit time no Prestige FBX .meta files existed. Unity's native imported bounds/units and actual material remaps are not independently verified here. Prime should check imported root-local mesh bounds after binding, especially the FBX_SCALE_UNITS versus FBX_SCALE_ALL sets; confirm the radius metadata describes actual imported units, not just Blender source units. Preview's broad sanity guard detects gross mismatch, arena's positive finite guard alone does not.

## Rendering budget and lighting

The blade triangle count ranges 23,990–41,304; ratchets 12,316–14,176; tips 7,660–9,472. A three-part top therefore has 43,966–64,952 imported triangles, 12–16 material submeshes (before batching). Two tops at worst 129,904 triangles and 32 material submeshes, excluding environment, UI, trails, shadows/depth and additional passes. A blades are consolidated by material (5–7 mesh objects), B and underbody by part (one mesh with multiple slots); the model hierarchy is not hundreds of renderers. The authored pedestal adds 26,800 triangles/6 slots, and six procedural showcase rings add approximately 6,400 triangles/6 slots, for a worst assembled preview of about 98,152 triangles and 28 material submeshes. These are geometry/nominal draw budgets, not GPU timings or actual draw-call counts. Profile player on target hardware before any optimization; if needed, consider separate visual LODs rather than altering simulation specs.

Binder remaps to URP Lit materials, metals up to 0.92 metallic and 0.83 smoothness, cyan/teal/orange emission. Blender render appearance is not guaranteed in Unity. Metallic highlights depend on reflected environment and light angle; strong direct spots alone can leave dark metal nearly black or clip highlights. Current preview has an isolated generated 32px custom cubemap reflection probe and three point lights, LDR RT/no post; this mitigates the prior reflection-off risk but may still flatten or clip luminous cyan. Arena has blue/amber/neutral spot lights plus scene ambient/default reflection, conditional restrained bloom; no explicit arena-local reflection environment was found. Inspect actual silver/dark steel/gold in rotating home preview and arena/result views (both players, reduced motion and high contrast); test over-bright reflections, unreadable dark metal, highlight shimmer, and glancing normal artifacts. Adjust lighting/material roughness only if observed, not physics or catalog dimensions.

No Unity Editor, build, or FBX rewrite was performed by this audit.
