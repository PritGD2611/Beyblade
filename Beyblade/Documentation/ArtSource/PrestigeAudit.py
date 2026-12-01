"""Read-only independent final Prestige FBX audit. Blender 5.3:
blender -b -t 3 --python-exit-code 1 --python Documentation/ArtSource/PrestigeAudit.py
Prints JSON measurements and Markdown table to stdout. Does not save or re-export any asset.
Blender reimport coordinates: X/Y horizontal, Z up, metres.
"""
import bpy, math, json, hashlib
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
BASE = ROOT / "Assets/Project/Models/Prestige"
ART = ROOT / "Documentation/ArtSource"
BLADE = ["Ember", "Aegis", "Zephyr", "Nova", "Inferno", "Tempest", "Obsidian", "Solaris", "Frostbite", "Venom"]
NAMES = ["Blade_" + x for x in BLADE] + ["Ratchet_Core","Ratchet_Anchor","Ratchet_Feather",
    "Tip_Rush","Tip_Orbit","Tip_Glide","Showcase_Pedestal"]
ALLOWED = {"Prestige_"+x for x in ("Steel","DarkSteel","Gold","Titanium","Red","Blue","Cyan","Violet","Teal","Orange","White")}
old = {r["name"]:r for r in json.loads((ART/"Prestige_Underbody_validation.json").read_text(encoding="utf-8"))}
prior_a_path = ROOT / "Documentation/QA/Evidence/VisualArtA/BladeRoundTrip.json"
prior_a = {"Blade_"+r["name"]:r for r in json.loads(prior_a_path.read_text(encoding="utf-8"))} if prior_a_path.exists() else {}
rows = []
for name in NAMES:
    path = BASE / (name + ".fbx")
    digest = hashlib.sha256(path.read_bytes()).hexdigest()
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(path))
    objects = list(bpy.context.scene.objects)
    meshes = [o for o in objects if o.type == 'MESH']
    positions = []
    triangles = vertices = polygons = slots = used_slots = degenerate = 0
    names = set()
    for o in meshes:
        m = o.data
        m.calc_loop_triangles()
        positions.extend(o.matrix_world @ v.co for v in m.vertices)
        vertices += len(m.vertices)
        polygons += len(m.polygons)
        triangles += len(m.loop_triangles)
        slots += len(o.material_slots)
        used_slots += len({p.material_index for p in m.polygons})
        names.update(s.material.name if s.material else "(missing)" for s in o.material_slots)
        degenerate += sum(t.area < 1e-15 for t in m.loop_triangles)
    assert positions, name
    assert all(math.isfinite(c) for v in positions for c in v), name
    lo = [min(v[i] for v in positions) for i in range(3)]
    hi = [max(v[i] for v in positions) for i in range(3)]
    mid = [(a+b)*.5 for a,b in zip(lo,hi)]
    radius = max(math.hypot(v.x,v.y) for v in positions)
    centered_radius = max(math.hypot(v.x-mid[0],v.y-mid[1]) for v in positions)
    extent = .5 * max(hi[0]-lo[0],hi[1]-lo[1])
    row = dict(name=name, sha256=digest, bytes=path.stat().st_size, objects=len(objects),
        meshes=len(meshes), vertices=vertices, polygons=polygons, triangles=triangles,
        material_slots=slots, used_slots=used_slots, materials=sorted(names), degenerate_triangles=degenerate,
        radial_mm=radius*1000, min_mm=[v*1000 for v in lo], max_mm=[v*1000 for v in hi],
        aabb_center_mm=[v*1000 for v in mid], aabb_extent_mm=extent*1000,
        arena_oversize_pct=100*(radius/extent-1), preview_recenter_oversize_pct=100*(centered_radius/extent-1),
        max_origin_mm=max(o.matrix_world.translation.length for o in meshes)*1000,
        nonmesh=[o.type for o in objects if o.type!='MESH'],
        prior_underbody_hash_match=(digest==old[name]["sha256"]) if name in old else None)
    rows.append(row)
    # Some source sets consolidate by material, others by whole part.
    assert len(objects)==len(meshes) and 1 <= len(meshes) <= 11, (name,row)
    assert names and names <= ALLOWED, (name,names)
    assert abs(lo[2]) < .00001 and row["max_origin_mm"] < .01, (name,row)
    if name.startswith("Blade_"):
        assert abs(radius-.037)<.00001 and abs(hi[2]-.009)<.00001, (name,row)
    elif name.startswith("Ratchet_"):
        assert .023-1e-6 <= radius <= .024+1e-6 and .0055-1e-6 <= hi[2] <= .007+1e-6, (name,row)
    elif name.startswith("Tip_"):
        assert .008-1e-6 <= radius <= .009+1e-6 and .009-1e-6 <= hi[2] <= .010+1e-6, (name,row)
    else:
        assert abs(radius-.058)<.00001 and abs(hi[2]-.015)<.00001, (name,row)
    if name in old:
        assert row["prior_underbody_hash_match"], name
        assert row["materials"] == sorted(old[name]["reimport_materials"]), name
    if name in prior_a:
        a = prior_a[name]
        assert triangles == a["triangles"] and len(meshes) == a["meshes"] and sorted(names) == sorted(a["materials"]), name
        assert abs(radius-a["radius_m"]) < 1e-6, name
print("PRESTIGE_AUDIT_JSON",json.dumps(rows,separators=(",",":")),flush=True)
print("| Asset | Vertices | Triangles | Slots | Radius mm | Height mm | AABB extent mm | Arena oversize % | Pivot shift mm | Degenerate tris |")
print("|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|")
for r in rows:
    print("| {name} | {vertices} | {triangles} | {used_slots} | {radial_mm:.4f} | {h:.4f} | {aabb_extent_mm:.4f} | {arena_oversize_pct:.2f} | {shift:.3f} | {degenerate_triangles} |".format(
        **r,h=r["max_mm"][2]-r["min_mm"][2],shift=math.hypot(*r["aabb_center_mm"][:2])))
print("PRESTIGE_AUDIT_PASS", len(rows), flush=True)
