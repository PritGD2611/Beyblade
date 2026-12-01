"""Original procedural hard-surface assets; executed in Blender by BlendRelay MCP."""
import bpy
import bmesh
import json
from math import sin, cos, pi
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent / "Models" / "Original"
ROOT.mkdir(parents=True, exist_ok=True)
TAU = 2*pi
MATS = [
    ("BCS_SatinAlloy", (.48,.53,.61,1), .82,.25),
    ("BCS_DarkGraphite", (.035,.048,.066,1), .55,.31),
    ("BCS_Crimson", (.68,.045,.065,1), .45,.28),
    ("BCS_Cobalt", (.035,.22,.68,1), .43,.27),
    ("BCS_Amber", (.95,.45,.045,1), .44,.30),
    ("BCS_PaleCeramic", (.81,.88,.91,1), .16,.32),
    ("BCS_StadiumFloor", (.075,.115,.17,1), .22,.36),
    ("BCS_StadiumRim", (.15,.22,.29,1), .58,.30),
    ("BCS_GlassTeal", (.025,.54,.48,1), .32,.29),
]
created_materials = []
for name, color, metal, rough in MATS:
    m = bpy.data.materials.new(name)
    m.diffuse_color = color
    m.use_nodes = True
    bsdf = m.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = color
    bsdf.inputs["Metallic"].default_value = metal
    bsdf.inputs["Roughness"].default_value = rough
    created_materials.append(m)

class Mesh:
    def __init__(self):
        self.v, self.f, self.m = [], [], []
    def lathe(self, profile, n=96, mat=0, wave=None, segment_mats=None, closed=False, center=(0,0)):
        """Build a capped or annular quad shell. Wave is evaluated for each ring."""
        base = len(self.v)
        for j,(r,z) in enumerate(profile):
            for k in range(n):
                t = TAU*k/n
                rad = r if wave is None else wave(r,z,t,j)
                self.v.append((center[0]+rad*cos(t),center[1]+rad*sin(t),z))
        count = len(profile)
        for j in range(count if closed else count-1):
            nxt = (j+1)%count
            for k in range(n):
                k2=(k+1)%n
                self.f.append((base+j*n+k,base+j*n+k2,base+nxt*n+k2,base+nxt*n+k))
                self.m.append(segment_mats[j] if segment_mats else mat)
        if not closed:
            self.f.append(tuple(base+k for k in range(n-1,-1,-1))); self.m.append(mat)
            self.f.append(tuple(base+(count-1)*n+k for k in range(n))); self.m.append(mat)
    def box(self, cx,cy, z0,z1, w,d, mat, bevel=.08, angle=0):
        # Beveled rectangular section: 8 sides, two bevel rings at each end.
        base=len(self.v)
        for z,scale in [(z0,.92),(z0+(z1-z0)*.11,1),(z1-(z1-z0)*.11,1),(z1,.92)]:
            x,y=w*.5*scale,d*.5*scale
            c=min(x,y)*bevel
            for a,b in [(-x+c,-y),(x-c,-y),(x,-y+c),(x,y-c),(x-c,y),(-x+c,y),(-x,y-c),(-x,-y+c)]:
                self.v.append((cx+a*cos(angle)-b*sin(angle),cy+a*sin(angle)+b*cos(angle),z))
        for j in range(3):
            for k in range(8):
                n=(k+1)%8; self.f.append((base+j*8+k,base+j*8+n,base+(j+1)*8+n,base+(j+1)*8+k)); self.m.append(mat)
        self.f.extend([tuple(base+k for k in range(7,-1,-1)),tuple(base+24+k for k in range(8))]); self.m.extend([mat,mat])
    def obj(self,name,scene):
        data=bpy.data.meshes.new(name+"_Mesh")
        data.from_pydata(self.v,[],self.f); data.update()
        assert not data.validate(verbose=False), name+" invalid face data"
        for m in created_materials: data.materials.append(m)
        for i,p in enumerate(data.polygons):
            p.material_index=self.m[i]; p.use_smooth=len(p.vertices)==4
        bm=bmesh.new(); bm.from_mesh(data)
        bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
        bad=sum(not e.is_manifold for e in bm.edges)
        deg=sum(f.calc_area()<1e-12 for f in bm.faces)
        bm.to_mesh(data); bm.free()
        if bad or deg: raise ValueError(f"{name}: {bad} nonmanifold edges, {deg} zero-area faces")
        obj=bpy.data.objects.new(name,data); scene.collection.objects.link(obj)
        return obj

def blade(style):
    m=Mesh()
    lobes, amp, sweep, accent = {"Striker":(3,.19,.50,2),"Guardian":(6,.065,.10,3),"Endurance":(4,.045,.25,4),"Cyclone":(5,.13,-.45,8)}[style]
    # Swept, asymmetric impact lobes with a shallow second-order notch.
    def wave(r,z,t,j):
        a=lobes*t+sweep*(z-.028)/.017
        shape=cos(a)*.75+sin(2*a)*.25
        return r*(1+amp*shape*min(1,max(0,(r-.013)/.015)))
    m.lathe([(.010,.028),(.020,.028),(.029,.0295),(.033,.032),(.034,.036),(.031,.041),(.023,.044),(.014,.045),(.009,.044)],n=120,wave=wave,segment_mats=[1,0,0,0,0,accent,accent,1])
    m.lathe([(.008,.0445),(.011,.0445),(.012,.046),(.011,.0475),(.005,.048)],n=64,segment_mats=[1,0,accent,accent])
    for i in range(lobes):
        t=TAU*i/lobes+.25
        m.lathe([(.001,.0435),(.0021,.0435),(.0023,.0445),(.0017,.0455)],n=16,mat=0,center=(.019*cos(t),.019*sin(t)))
    return m

def ratchet(style):
    m=Mesh(); teeth, amp, accent={"Assault":(3,.18,2),"Bastion":(6,.09,3),"Balance":(4,.12,4)}[style]
    def wave(r,z,t,j): return r*(1+amp*cos(teeth*t)*min(1,max(0,(r-.010)/.009)))
    m.lathe([(.008,.015),(.015,.015),(.019,.017),(.020,.020),(.020,.0245),(.016,.027),(.009,.028)],n=96,wave=wave,segment_mats=[1,accent,accent,1,accent,0])
    m.lathe([(.008,.019),(.0105,.019),(.011,.020),(.011,.022),(.0105,.023),(.008,.023)],n=64,mat=0,closed=True)
    return m

def tip(style):
    m=Mesh()
    profiles={
      "Rush": ([(.007,0),(.009,.001),(.009,.003),(.005,.006),(.006,.008),(.010,.011),(.010,.015)],2),
      "Anchor": ([(.002,0),(.003,.001),(.005,.004),(.006,.007),(.008,.010),(.010,.012),(.010,.015)],3),
      "Drift": ([(.004,0),(.006,.001),(.007,.004),(.006,.006),(.009,.009),(.010,.012),(.010,.015)],4),
    }
    profile, accent=profiles[style]
    m.lathe(profile,n=64,mat=5,segment_mats=[5,5,1,1,accent,accent])
    m.lathe([(.0095,.011),(.011,.011),(.0115,.012),(.0115,.0135),(.0105,.0145),(.0095,.0145)],n=64,mat=0,closed=True)
    return m

def stadium(style):
    m=Mesh()
    r,bank,accent,lobes={"Classic":(.48,.040,3,0),"Vortex":(.56,.055,8,3),"Apex":(.43,.065,4,4)}[style]
    def wave(rad,z,t,j): return rad*(1+.025*cos(lobes*t)*min(1,rad/r)) if lobes else rad
    # Solid underside to recessed smooth concave floor, wall and outer return.
    m.lathe([(.002,-.045),(r*.91,-.045),(r*.98,-.035),(r*1.035,-.015),(r*1.035,bank+.035),(r*1.02,bank+.050),(r*.98,bank+.050),(r*.96,bank+.041),(r*.96,bank+.012),(r*.92,bank),(r*.82,bank*.61),(r*.62,bank*.28),(r*.39,bank*.075),(r*.12,.001),(.002,0)],n=160,wave=wave,mat=6,segment_mats=[1,1,7,7,7,accent,accent,7,7,6,6,6,6,6])
    for rad,z in [(r*.98,bank+.051),(r*.995,bank+.051)]:
        m.lathe([(rad-.001,z),(rad+.001,z),(rad+.001,z+.001),(rad-.001,z+.001)],n=160,mat=accent,closed=True,wave=wave)
    for i in range(12):
        t=TAU*i/12
        m.box(r*1.01*cos(t),r*1.01*sin(t),bank+.035,bank+.049,.018,.032,1,angle=t)
    return m

def launcher():
    m=Mesh()
    m.box(0,0,.018,.056,.095,.055,1,.30)
    m.box(0,0,.053,.063,.086,.046,3,.35)
    m.box(-.066,0,.021,.051,.053,.044,1,.20)
    for i in range(5):
        m.box(-.086+i*.009,0,.049,.054,.004,.038,0)
    m.lathe([(.006,.003),(.016,.003),(.021,.008),(.021,.016),(.017,.019),(.006,.019)],n=64,segment_mats=[1,0,0,3,1])
    for y in [-.020,.020]:
        m.box(.012,y,.057,.065,.042,.005,8)
    m.box(.058,0,.033,.043,.025,.014,2)
    m.box(.083,0,.035,.041,.027,.006,0)
    m.box(.104,0,.029,.047,.015,.036,2)
    return m

def podium():
    m=Mesh()
    m.lathe([(.002,-.19),(.68,-.19),(.73,-.17),(.73,-.11),(.65,-.07),(.61,-.055),(.61,-.046),(.002,-.046)],n=128,mat=1,segment_mats=[1,7,1,1,7,0,1])
    m.lathe([(.686,-.154),(.734,-.154),(.734,-.145),(.686,-.145)],n=128,mat=8,closed=True)
    for i in range(12):
        t=TAU*i/12
        m.box(.708*cos(t),.708*sin(t),-.142,-.116,.025,.068,0,angle=t)
    return m

def arena():
    m=Mesh()
    m.lathe([(.001,-.26),(1.45,-.26),(1.49,-.24),(1.49,-.205),(1.46,-.19),(.001,-.19)],n=128,mat=1,segment_mats=[1,7,7,0,1])
    for r,accent in [(1.15,3),(1.31,8)]:
        m.lathe([(r-.006,-.189),(r+.006,-.189),(r+.006,-.186),(r-.006,-.186)],n=128,mat=accent,closed=True)
    for i in range(8):
        t=TAU*i/8; x,y=1.37*cos(t),1.37*sin(t)
        m.box(x,y,-.19,.20,.085,.14,7,.25,angle=t)
        m.box(x,y,.19,.23,.10,.16,0,.25,angle=t)
        m.box(1.32*cos(t),1.32*sin(t),-.13,.14,.012,.09,8,.15,angle=t)
    return m

builders = {}
for x in ("Striker","Guardian","Endurance","Cyclone"): builders["Blade_"+x]=lambda x=x: blade(x)
for x in ("Assault","Bastion","Balance"): builders["Ratchet_"+x]=lambda x=x: ratchet(x)
for x in ("Rush","Anchor","Drift"): builders["Tip_"+x]=lambda x=x: tip(x)
for x in ("Classic","Vortex","Apex"): builders["Stadium_"+x]=lambda x=x: stadium(x)
builders.update({"Launcher_Ripcord":launcher,"Arena_Podium":podium,"Arena_Environment":arena})
window=bpy.context.window
if window is None: raise RuntimeError("BlendRelay requires an active Blender window")
original=window.scene
original_selected=tuple(o.name for o in bpy.context.selected_objects)
original_objects=tuple(sorted(o.name for o in original.objects))
original_path=bpy.data.filepath
scene=bpy.data.scenes.new("BCS_AssetExport_Temporary")
scene.unit_settings.system='METRIC'
scene.unit_settings.scale_length=1
objects=[]
records=[]
try:
    window.scene=scene
    for name,build in builders.items():
        obj=build().obj(name,scene); objects.append(obj)
        for o in objects: o.select_set(False)
        obj.select_set(True); bpy.context.view_layer.objects.active=obj
        bpy.context.view_layer.update()
        filepath=ROOT/(name+".fbx")
        status=bpy.ops.export_scene.fbx(filepath=str(filepath),use_selection=True,object_types={'MESH'},axis_forward='-Z',axis_up='Y',apply_unit_scale=True,apply_scale_options='FBX_SCALE_NONE',add_leaf_bones=False,mesh_smooth_type='FACE',path_mode='AUTO',use_mesh_modifiers=True)
        if 'FINISHED' not in status or not filepath.exists(): raise RuntimeError("FBX export failed: "+name)
        coords=[v.co for v in obj.data.vertices]
        records.append({"name":name,"vertices":len(coords),"polygons":len(obj.data.polygons),"triangles":sum(len(p.vertices)-2 for p in obj.data.polygons),"bounds_min":[round(min(v[i] for v in coords),6) for i in range(3)],"bounds_max":[round(max(v[i] for v in coords),6) for i in range(3)],"pivot":[0,0,0],"nonmanifold_edges":0,"degenerate_faces":0,"bytes":filepath.stat().st_size})
finally:
    window.scene=original
    for obj in objects:
        data=obj.data
        bpy.data.objects.remove(obj,do_unlink=True)
        if not data.users: bpy.data.meshes.remove(data)
    bpy.data.scenes.remove(scene)
    for mat in created_materials:
        if not mat.users: bpy.data.materials.remove(mat)
assert tuple(sorted(o.name for o in original.objects))==original_objects
assert tuple(o.name for o in bpy.context.selected_objects)==original_selected
assert bpy.data.filepath==original_path
manifest={"generator":"BlendRelay MCP 0.7.9 / Blender 5.3","units":"metres; Blender Z-up, exported FBX Y-up","original_scene_preserved":True,"assets":records}
(ROOT/"AssetManifest.json").write_text(json.dumps(manifest,indent=2),encoding="utf-8")
print(json.dumps(manifest))

