# Prestige final release audit — ninth pass

Final snapshot, 2026-12-01. The historical `PrestigeAudit.md` remains unchanged. This report supersedes its **geometry counts** for the refined A and B blades, not its historical observations.

Reproduction (project root, installed Blender 5.3.0):
```powershell
& 'C:\Program Files\Blender Foundation\Blender 5.3\blender.exe' -b -t 3 --python-exit-code 1 --python Documentation/ArtSource/PrestigeAudit.py
```
Actual command exited 0, `PRESTIGE_AUDIT_PASS 17`. Independent imports of all 17 final FBXs verified exact material whitelist, mesh-only contents, zero pivot translation, base at zero within import tolerance, blade radius 37 mm and height 9 mm, underbody/pedestal dimension ranges. Existing A roundtrip and seven underbody evidence checks passed; additional 5/5 final B hashes and triangle counts match their separate validation JSON. A second SHA-256 calculation confirmed 17/17 files still match this final snapshot.

Complete per-file measurements, names, bounds, used material slots and full SHA-256 hashes: **PrestigeAuditFinal.json**. SHA-256 of that evidence file: `705d0497727882542a5b4e03a3418fadb96f78be41f436ab8975567d8e9d8bc6`.

| Asset | Meshes | Vertices | Triangles | Material slots | Near-zero tris |
|---|---:|---:|---:|---:|---:|
| Ember | 7 | 7,622 | 14,840 | 7 | 37 |
| Aegis | 5 | 12,350 | 23,940 | 5 | 88 |
| Zephyr | 6 | 10,054 | 19,536 | 6 | 32 |
| Nova | 5 | 9,240 | 17,904 | 5 | 64 |
| Inferno | 6 | 11,250 | 21,792 | 6 | 64 |
| Tempest | 1 | 19,688 | 39,048 | 5 | 0 |
| Obsidian | 1 | 18,392 | 36,488 | 4 | 0 |
| Solaris | 1 | 21,116 | 41,820 | 6 | 0 |
| Frostbite | 1 | 22,344 | 44,260 | 5 | 0 |
| Venom | 1 | 19,832 | 39,344 | 5 | 0 |
| Core ratchet | 1 | 6,528 | 12,936 | 4 | 0 |
| Anchor ratchet | 1 | 7,176 | 14,176 | 4 | 0 |
| Feather ratchet | 1 | 6,204 | 12,316 | 4 | 0 |
| Rush tip | 1 | 3,952 | 7,848 | 5 | 0 |
| Orbit tip | 1 | 4,800 | 9,472 | 4 | 0 |
| Glide tip | 1 | 3,852 | 7,660 | 5 | 0 |
| Showcase pedestal | 1 | 13,568 | 26,800 | 6 | 0 |
| **Total** | **41** | **197,968** | **390,180** | **86** | **285** |

A: 29 meshes, 50,516 vertices, 98,012 triangles, 29 slots. B: 5 meshes, 101,372 vertices, 200,960 triangles, 25 slots. Underbody + pedestal: 7 meshes, 46,080 vertices, 91,208 triangles, 32 slots. All 11 named palette materials represented, all 86 slots used; 6,147,788 bytes of FBX data. Nominal top geometry range 34,816–67,908 triangles, 12–16 slots (independent maxima); two tops at most 135,816 triangles/32 slots before other passes. The 285 triangles with area below 1e-15 m² are restricted to A, reduced from 529 in the prior audit. No B/underbody/pedestal near-zero triangles. Check A shading visually; no assertion that small triangles produce visible artifacts.

The coordinator reports the subsequent native Unity bind confirmed 17 imported radii/pivots and 48 model references. This Blender-only audit did not rerun or independently reproduce that native verification. No final FBX, source scene, production code, Unity Editor, native test or build changes made. Geometry counts are not frame timings or observed GPU draw calls. No new asset blocker identified.
