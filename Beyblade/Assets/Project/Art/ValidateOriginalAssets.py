"""Round-trip all generated FBXs through Blender's importer without touching the open scene."""
import bpy
import json
from pathlib import Path
from mathutils import Vector

root=Path(__file__).resolve().parent.parent/"Models"/"Original"
manifest=json.loads((root/"AssetManifest.json").read_text(encoding="utf-8"))
window=bpy.context.window
original=window.scene
objects_before=set(bpy.data.objects)
meshes_before=set(bpy.data.meshes)
mats_before=set(bpy.data.materials)
selection_before=tuple(o.name for o in bpy.context.selected_objects)
scene=bpy.data.scenes.new("BCS_FBX_Validation_Temporary")
scene.unit_settings.system='METRIC'
scene.unit_settings.scale_length=1
results=[]
try:
    window.scene=scene
    for asset in manifest["assets"]:
        before=set(scene.objects)
        status=bpy.ops.import_scene.fbx(filepath=str(root/(asset["name"]+".fbx")),use_custom_normals=True)
        if 'FINISHED' not in status: raise RuntimeError("Import failed: "+asset["name"])
        imported=[o for o in scene.objects if o not in before]
        meshes=[o for o in imported if o.type=='MESH']
        if len(meshes)!=1: raise RuntimeError(f'{asset["name"]}: {len(meshes)} mesh objects')
        obj=meshes[0]
        bpy.context.view_layer.update()
        coords=[obj.matrix_world@v.co for v in obj.data.vertices]
        low=[min(v[i] for v in coords) for i in range(3)]
        high=[max(v[i] for v in coords) for i in range(3)]
        delta=max(abs(a-b) for a,b in zip(low+high,asset["bounds_min"]+asset["bounds_max"]))
        origin=list(obj.matrix_world.translation)
        materials=sorted({obj.data.materials[p.material_index].name.split('.')[0] for p in obj.data.polygons if obj.data.materials[p.material_index]})
        if delta>0.00001 or Vector(origin).length>0.00001:
            raise RuntimeError(f'{asset["name"]}: incorrect bounds or origin: {delta}, {origin}')
        if not materials or any(not name.startswith('BCS_') for name in materials): raise RuntimeError("Unexpected materials: "+str(materials))
        results.append({"name":asset["name"],"max_bounds_delta_m":delta,"origin_m":origin,"materials":materials})
        for o in imported: bpy.data.objects.remove(o,do_unlink=True)
finally:
    window.scene=original
    for o in list(bpy.data.objects):
        if o not in objects_before: bpy.data.objects.remove(o,do_unlink=True)
    bpy.data.scenes.remove(scene)
    for m in list(bpy.data.meshes):
        if m not in meshes_before and not m.users: bpy.data.meshes.remove(m)
    for m in list(bpy.data.materials):
        if m not in mats_before and not m.users: bpy.data.materials.remove(m)
assert tuple(o.name for o in bpy.context.selected_objects)==selection_before
assert set(bpy.data.objects)==objects_before
(root/"FBXRoundTrip.json").write_text(json.dumps(results,indent=2),encoding="utf-8")
print("Validated",len(results),"FBX round-trips; largest bounds difference:",max(r["max_bounds_delta_m"] for r in results))
