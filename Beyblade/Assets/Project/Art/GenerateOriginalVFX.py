"""Create and round-trip lightweight original VFX meshes via BlendRelay MCP."""
import bpy
import bmesh
import json
from math import sin, cos, pi
from pathlib import Path
from mathutils import Vector

ROOT = Path(__file__).resolve().parent.parent / "Models" / "Original"
TAU = 2*pi
PALETTE = [
    ("VFX_HotCore", (1.0,.82,.38,1), 3.0),
    ("VFX_AmberGlow", (1.0,.25,.035,1), 1.5),
    ("VFX_CyanGlow", (.035,.72,1.0,1), 1.8),
    ("VFX_CyanCore", (.55,.95,1.0,1), 2.5),
]
class Geometry:
    def __init__(self):
        self.v, self.f, self.slots = [], [], []
    def face(self, ids, slot):
        self.f.append(tuple(ids)); self.slots.append(slot)
    def ribbon(self, rings, slot, closed=False):
        # Each station is a closed four-vertex cross-section. End caps close the shell.
        start=len(self.v)
        for ring in rings:
            assert len(ring)==4
            self.v.extend(ring)
        for i in range(len(rings) if closed else len(rings)-1):
            j=(i+1)%len(rings)
            for k in range(4):
                l=(k+1)%4
                self.face((start+i*4+k,start+i*4+l,start+j*4+l,start+j*4+k),slot)
        if not closed:
            self.face(tuple(start+k for k in (3,2,1,0)),slot)
            end=start+4*(len(rings)-1)
            self.face(tuple(end+k for k in range(4)),slot)
    def arc(self, radius, width, thick, start, sweep, segments, slot, taper=None):
        closed=abs(sweep-TAU)<1e-8
        stations=[]
        for i in range(segments if closed else segments+1):
            t=i/segments
            a=start+sweep*t
            w=width*(1 if taper is None else taper(t))
            h=thick*.5
            stations.append([(r*cos(a),r*sin(a),z) for r,z in [
                (radius-w*.5,-h),(radius+w*.5,-h),
                (radius+w*.5,h),(radius-w*.5,h)]])
        self.ribbon(stations,slot,closed)
    def shard(self, start, direction, length, width, slot):
        d=Vector(direction).normalized()
        ref=Vector((0,0,1)) if abs(d.z)<.9 else Vector((1,0,0))
        u=d.cross(ref).normalized(); v=d.cross(u).normalized()
        start=Vector(start)
        rings=[]
        for t, w in [(0,.55),(.18,1),(.77,.42),(.98,.08)]:
            c=start+d*length*t
            rings.append([tuple(c+(u*a+v*b)*width*w*.5) for a,b in [(1,0),(0,1),(-1,0),(0,-1)]])
        # Tiny closed tip instead of zero-area ring; cap normal recalculated below.
        self.ribbon(rings,slot)
    def object(self,name,scene,materials):
        mesh=bpy.data.meshes.new(name+"_Mesh")
        mesh.from_pydata(self.v,[],self.f); mesh.update()
        if mesh.validate(verbose=False):
            raise RuntimeError(name+": mesh data required repairs")
        used=sorted(set(self.slots))
        remap={slot:i for i,slot in enumerate(used)}
        for slot in used: mesh.materials.append(materials[slot])
        for i,p in enumerate(mesh.polygons):
            p.material_index=remap[self.slots[i]]
        bm=bmesh.new(); bm.from_mesh(mesh)
        bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
        nonmanifold=sum(not e.is_manifold for e in bm.edges)
        degenerate=sum(f.calc_area()<1e-13 for f in bm.faces)
        bm.to_mesh(mesh); bm.free()
        if nonmanifold or degenerate:
            raise RuntimeError(f"{name}: invalid topology: {nonmanifold}, {degenerate}")
        obj=bpy.data.objects.new(name,mesh); scene.collection.objects.link(obj)
        return obj

def impact_ring():
    g=Geometry()
    g.arc(.0475,.005,.0012,0,TAU,48,1)
    g.arc(.043,.002,.0014,0,TAU,48,0)
    for i in range(8):
        g.arc(.037,.0025,.001,TAU*i/8,.43,5,1,lambda t:.3+.7*sin(pi*t))
    return g

def spark():
    g=Geometry()
    g.shard((0,0,0),(0,0,1),.025,.0038,0)
    g.shard((0,0,.002),(0,0,1),.016,.006,1)
    return g

def spark_burst():
    g=Geometry()
    for i in range(12):
        a=TAU*i/12+.08*sin(i*2.3)
        d=(cos(a),sin(a),.13+.18*(i%3))
        g.shard((.003*cos(a),.003*sin(a),0),d,.021+.005*(i%4),.0028,0 if i%2==0 else 1)
    for i in range(5):
        a=TAU*i/5+.32
        g.shard((0,0,0),(cos(a)*.55,sin(a)*.55,.8),.018+.003*(i%3),.0023,1)
    return g

def energy_trail():
    g=Geometry()
    # Head at local Blender +X; tail sweeps clockwise from head.
    g.arc(.035,.010,.0014,-pi*.72,pi*.72,32,2,lambda t:.08+.92*t**.8)
    g.arc(.035,.003,.0020,-pi*.63,pi*.63,28,3,lambda t:.08+.92*t)
    g.arc(.042,.0022,.0010,-pi*.58,pi*.49,20,2,lambda t:.12+.88*sin(pi*t*.65))
    return g

def flash():
    g=Geometry()
    for i in range(8):
        a=TAU*i/8
        g.shard((0,0,0),(cos(a),sin(a),0),.016 if i%2==0 else .009,.0035,0 if i%2==0 else 1)
    return g

builders={"VFX_ImpactRing":impact_ring,"VFX_Spark":spark,"VFX_SparkBurst":spark_burst,"VFX_EnergyTrail":energy_trail,"VFX_ImpactFlash":flash}
window=bpy.context.window
if window is None: raise RuntimeError("No active Blender window")
original=window.scene
original_objects=set(bpy.data.objects)
original_meshes=set(bpy.data.meshes)
original_materials=set(bpy.data.materials)
original_images=set(bpy.data.images)
original_selected=tuple(o.name for o in bpy.context.selected_objects)
original_active=bpy.context.view_layer.objects.active
original_path=bpy.data.filepath
scene=bpy.data.scenes.new("BCS_VFX_Export_Temporary")
scene.unit_settings.system='METRIC'; scene.unit_settings.scale_length=1
records=[]
try:
    window.scene=scene
    materials=[]
    for name,color,strength in PALETTE:
        m=bpy.data.materials.new(name); m.diffuse_color=color; m.use_nodes=True
        node=m.node_tree.nodes.get("Principled BSDF")
        node.inputs["Base Color"].default_value=color
        node.inputs["Roughness"].default_value=.4
        node.inputs["Emission Color"].default_value=color
        node.inputs["Emission Strength"].default_value=strength
        materials.append(m)
    for name,build in builders.items():
        obj=build().object(name,scene,materials)
        obj.select_set(True); bpy.context.view_layer.objects.active=obj
        bpy.context.view_layer.update()
        path=ROOT/(name+".fbx")
        status=bpy.ops.export_scene.fbx(filepath=str(path),use_selection=True,object_types={'MESH'},axis_forward='-Z',axis_up='Y',apply_unit_scale=True,apply_scale_options='FBX_SCALE_NONE',add_leaf_bones=False,mesh_smooth_type='FACE',path_mode='AUTO')
        if 'FINISHED' not in status or not path.is_file(): raise RuntimeError("Failed export "+name)
        verts=[v.co.copy() for v in obj.data.vertices]
        low=[min(v[i] for v in verts) for i in range(3)]
        high=[max(v[i] for v in verts) for i in range(3)]
        names=sorted(m.name for m in obj.data.materials)
        record={"name":name,"vertices":len(verts),"triangles":sum(len(p.vertices)-2 for p in obj.data.polygons),"bounds_min_blender":low,"bounds_max_blender":high,"pivot_m":[0,0,0],"materials":names,"nonmanifold_edges":0,"degenerate_faces":0,"bytes":path.stat().st_size}
        bpy.data.objects.remove(obj,do_unlink=True)
        before=set(scene.objects)
        status=bpy.ops.import_scene.fbx(filepath=str(path),use_custom_normals=True)
        imported=[o for o in scene.objects if o not in before]
        meshes=[o for o in imported if o.type=='MESH']
        if 'FINISHED' not in status or len(meshes)!=1: raise RuntimeError("Failed round-trip "+name)
        obj=meshes[0]; bpy.context.view_layer.update()
        points=[obj.matrix_world@v.co for v in obj.data.vertices]
        check_low=[min(v[i] for v in points) for i in range(3)]
        check_high=[max(v[i] for v in points) for i in range(3)]
        delta=max(abs(a-b) for a,b in zip(low+high,check_low+check_high))
        actual_names=sorted({obj.data.materials[p.material_index].name.split('.')[0] for p in obj.data.polygons})
        if delta>1e-5 or obj.matrix_world.translation.length>1e-5 or actual_names!=names:
            raise RuntimeError(f"{name}: round-trip mismatch bounds {delta}, materials {actual_names}, origin {obj.matrix_world.translation}")
        tri_count=sum(len(p.vertices)-2 for p in obj.data.polygons)
        if tri_count!=record["triangles"]: raise RuntimeError(name+": triangle count changed")
        record.update(roundtrip_bounds_delta_m=delta,roundtrip_materials=actual_names,roundtrip_triangles=tri_count)
        records.append(record)
        for o in imported: bpy.data.objects.remove(o,do_unlink=True)
finally:
    window.scene=original
    for o in list(bpy.data.objects):
        if o not in original_objects: bpy.data.objects.remove(o,do_unlink=True)
    bpy.data.scenes.remove(scene)
    for group,before in [(bpy.data.meshes,original_meshes),(bpy.data.materials,original_materials),(bpy.data.images,original_images)]:
        for entry in list(group):
            if entry not in before and not entry.users: group.remove(entry)
assert set(bpy.data.objects)==original_objects
assert set(bpy.data.meshes)==original_meshes
assert set(bpy.data.materials)==original_materials
assert set(bpy.data.images)==original_images
assert tuple(o.name for o in bpy.context.selected_objects)==original_selected
assert bpy.context.view_layer.objects.active==original_active
assert bpy.data.filepath==original_path
manifest={"generator":"BlendRelay MCP / Blender 5.3","units":"metres; Blender Z-up, FBX Y-up","original_scene_preserved":True,"assets":records}
(ROOT/"VFXManifest.json").write_text(json.dumps(manifest,indent=2),encoding="utf-8")
print(json.dumps(manifest))
