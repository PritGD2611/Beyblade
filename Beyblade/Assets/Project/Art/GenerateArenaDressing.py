"""Arena dressing + cosmetic meshes, authored and verified in Blender via BlendRelay."""
import bpy, bmesh, json, hashlib
from pathlib import Path
from math import sin, cos, pi
from mathutils import Vector

ROOT = Path(__file__).resolve().parent.parent / "Models" / "Original"
TAU = 2*pi
# Existing palette: name, linear color, metallic, roughness, emission strength.
PALETTE = [
 ("BCS_SatinAlloy",(.48,.53,.61,1),.82,.25,0),
 ("BCS_DarkGraphite",(.035,.048,.066,1),.55,.31,0),
 ("BCS_Cobalt",(.035,.22,.68,1),.43,.27,0),
 ("BCS_Amber",(.95,.45,.045,1),.44,.30,0),
 ("BCS_PaleCeramic",(.81,.88,.91,1),.16,.32,0),
 ("BCS_StadiumFloor",(.075,.115,.17,1),.22,.36,0),
 ("BCS_StadiumRim",(.15,.22,.29,1),.58,.30,0),
 ("BCS_GlassTeal",(.025,.54,.48,1),.32,.29,0),
 ("VFX_HotCore",(1,.82,.38,1),0,.4,3),
 ("VFX_AmberGlow",(1,.25,.035,1),0,.4,1.5),
 ("VFX_CyanGlow",(.035,.72,1,1),0,.4,1.8),
 ("VFX_CyanCore",(.55,.95,1,1),0,.4,2.5),
]
ALLOY, DARK, BLUE, AMBER, PALE, FLOOR, RIM, TEAL, HOT, GLOW, CYAN, CORE=range(len(PALETTE))
class Mesh:
    def __init__(self):
        self.v,self.f,self.m=[],[],[]
    def face(self,ids,mat):
        self.f.append(tuple(ids)); self.m.append(mat)
    def rings(self,rings,mat,closed=False,segment_mats=None):
        b=len(self.v); n=len(rings[0]); count=len(rings)
        for ring in rings:
            assert len(ring)==n
            self.v.extend(ring)
        for i in range(count if closed else count-1):
            j=(i+1)%count
            for k in range(n):
                l=(k+1)%n
                self.face((b+i*n+k,b+i*n+l,b+j*n+l,b+j*n+k),segment_mats[i] if segment_mats else mat)
        if not closed:
            self.face(tuple(b+k for k in reversed(range(n))),mat)
            self.face(tuple(b+(count-1)*n+k for k in range(n)),mat)
    def prism(self,xy,z0,z1,mat):
        self.rings([[(x,y,z) for x,y in xy] for z in (z0,z1)],mat)
    def box(self,x,y,z0,z1,w,d,mat,angle=0,bevel=.16):
        rings=[]
        for z,s in [(z0,.88),(z0+.14*(z1-z0),1),(z1-.14*(z1-z0),1),(z1,.88)]:
            a=w*.5*s; b=d*.5*s; c=min(a,b)*bevel
            poly=[(-a+c,-b),(a-c,-b),(a,-b+c),(a,b-c),(a-c,b),(-a+c,b),(-a,b-c),(-a,-b+c)]
            rings.append([(x+u*cos(angle)-v*sin(angle),y+u*sin(angle)+v*cos(angle),z) for u,v in poly])
        self.rings(rings,mat)
    def lathe(self,profile,n,mat,closed=False,segments=None):
        self.rings([[(r*cos(TAU*i/n),r*sin(TAU*i/n),z) for i in range(n)] for r,z in profile],mat,closed,segments)
    def arc(self,r,w,z0,z1,start,sweep,n,mat,taper=None,rise=None):
        closed=abs(sweep-TAU)<1e-8; rings=[]
        for i in range(n if closed else n+1):
            t=i/n; a=start+sweep*t
            width=w*(taper(t) if taper else 1); dz=rise(t) if rise else 0
            rings.append([(rho*cos(a),rho*sin(a),z+dz) for rho,z in [(r-width/2,z0),(r+width/2,z0),(r+width/2,z1),(r-width/2,z1)]])
        self.rings(rings,mat,closed)
    def plaque(self,poly,y0,y1,mat):
        # x,z polygon; front/back y.
        self.rings([[(x,y,z) for x,z in poly] for y in (y0,y1)],mat)
    def object(self,name,scene,materials):
        me=bpy.data.meshes.new(name+"_Mesh")
        me.from_pydata(self.v,[],self.f); me.update()
        if me.validate(verbose=False): raise RuntimeError(name+" invalid mesh")
        used=sorted(set(self.m)); remap={v:i for i,v in enumerate(used)}
        for slot in used: me.materials.append(materials[slot])
        for i,p in enumerate(me.polygons): p.material_index=remap[self.m[i]]
        validate_topology(me,name,fix_normals=True)
        obj=bpy.data.objects.new(name,me); scene.collection.objects.link(obj)
        return obj

def validate_topology(me,name,fix_normals=False):
    bm=bmesh.new(); bm.from_mesh(me)
    try:
        if fix_normals: bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
        bad=sum(not e.is_manifold for e in bm.edges)
        deg=sum(f.calc_area()<1e-13 for f in bm.faces)
        if bad or deg: raise RuntimeError(f"{name}: {bad} nonmanifold, {deg} degenerate")
        if fix_normals: bm.to_mesh(me)
    finally: bm.free()

def tower():
    m=Mesh()
    m.lathe([(.01,0),(.058,0),(.064,.009),(.064,.016),(.045,.027),(.028,.035)],12,DARK,segments=[DARK,ALLOY,RIM,ALLOY,DARK])
    m.box(0,0,.027,.235,.043,.043,RIM,angle=pi/4)
    for i in range(4):
        a=i*pi/2
        m.box(.019*cos(a),.019*sin(a),.047,.218,.007,.019,TEAL,angle=a)
        m.box(.025*cos(a),.025*sin(a),.046,.213,.005,.008,CYAN,angle=a)
    m.lathe([(.018,.220),(.042,.229),(.046,.249),(.039,.266),(.024,.274)],12,DARK,segments=[ALLOY,RIM,DARK,ALLOY])
    m.lathe([(.025,.239),(.047,.239),(.047,.253),(.025,.253)],12,CYAN,closed=True)
    m.lathe([(.017,.272),(.024,.276),(.022,.294),(.008,.300)],12,ALLOY,segments=[RIM,CORE,ALLOY])
    return m

def banner():
    m=Mesh()
    for x in [-.065,.065]:
        m.box(x,0,0,.014,.06,.064,DARK)
        m.box(x,0,.012,.226,.015,.021,ALLOY)
    frame=[(-.084,.085),(-.084,.208),(-.066,.233),(.066,.233),(.084,.208),(.084,.085),(.060,.064),(-.060,.064)]
    m.plaque(frame,-.018,.018,RIM)
    panel=[(-.072,.093),(-.072,.201),(-.060,.219),(.060,.219),(.072,.201),(.072,.093),(.052,.078),(-.052,.078)]
    for y in [-.019,.019]:
        # Identical original non-brand insignia on both faces.
        m.plaque(panel,y-.0015,y+.0015,DARK)
        m.plaque([(-.048,.113),(-.013,.187),(.002,.187),(-.028,.113)],y-.003,y+.003,TEAL)
        m.plaque([(-.006,.113),(.029,.187),(.044,.187),(.014,.113)],y-.003,y+.003,CYAN)
        m.plaque([(-.053,.095),(.053,.095),(.053,.101),(-.053,.101)],y-.003,y+.003,ALLOY)
        for x in [-.058,.052]:
            m.plaque([(x,.203),(x+.006,.203),(x+.006,.209),(x,.209)],y-.003,y+.003,AMBER)
    m.box(0,0,.232,.245,.16,.028,ALLOY)
    return m

def console():
    m=Mesh()
    m.box(0,0,0,.014,.126,.093,DARK)
    m.box(0,0,.014,.092,.090,.071,RIM)
    # Sloping housing, sculpted as two differing rectangular cross sections.
    m.rings([[(-.061,-.040,.084),(.061,-.040,.084),(.061,.040,.084),(-.061,.040,.084)],
             [(-.061,-.040,.123),(.061,-.040,.123),(.061,.040,.158),(-.061,.040,.158)]],DARK)
    for k in range(4):
        x=-.042+k*.028
        m.box(x,-.018,.132,.138,.012,.010,CORE if k==0 else TEAL)
    m.box(0,.024,.149,.160,.096,.024,CYAN)
    for y in [-.035,.035]:
        m.box(0,y,.035,.066,.055,.005,ALLOY)
    return m

def floor_accents():
    m=Mesh()
    m.arc(.79,.010,0,.002,0,TAU,96,ALLOY)
    m.arc(1.075,.010,0,.002,0,TAU,96,RIM)
    for i in range(8):
        a=TAU*i/8
        m.arc(.85,.024,.001,.004,a-.25,.50,12,TEAL)
        m.arc(1.02,.012,.001,.003,a-.30,.60,12,BLUE)
        for side in [-1,1]:
            b=a+side*.23
            m.box(.94*cos(b),.94*sin(b),.001,.004,.060,.009,AMBER,angle=b+.28*side)
    return m

def beacon():
    m=Mesh()
    m.lathe([(.008,0),(.023,0),(.027,.005),(.027,.012),(.019,.018),(.014,.025)],12,DARK,segments=[DARK,RIM,ALLOY,DARK,ALLOY])
    m.lathe([(.012,.023),(.016,.031),(.016,.060),(.012,.068)],12,RIM,segments=[DARK,TEAL,ALLOY])
    m.lathe([(.014,.031),(.019,.031),(.019,.040),(.014,.040)],12,CYAN,closed=True)
    m.lathe([(.011,.067),(.019,.071),(.019,.079),(.009,.090)],12,ALLOY,segments=[RIM,CORE,DARK])
    return m

def pulse():
    m=Mesh()
    for i in range(6):
        a=TAU*i/6
        m.arc(.052,.006,-.0007,.0007,a-.40,.80,12,CYAN,lambda t:.2+.8*sin(pi*t))
        m.arc(.042,.003,-.0009,.0009,a-.24,.48,8,CORE)
        xy=[(.029,-.0025),(.037,-.0025),(.040,0),(.037,.0025),(.029,.0025),(.033,0)]
        # Two convex triangles in place of a concave arrow polygon.
        for tri in [xy[:3], [xy[2],xy[3],xy[4]]]:
            m.prism([(x*cos(a)-y*sin(a),x*sin(a)+y*cos(a)) for x,y in tri],-.001,.001,CORE)
    return m

def crown():
    m=Mesh()
    m.arc(.040,.004,0,.0015,0,TAU,48,HOT)
    for i in range(8):
        a=TAU*i/8
        m.arc(.043,.004,.002,.004,a-.24,.48,8,GLOW,lambda t:.4+.6*sin(pi*t),lambda t:.034*sin(pi*t)**1.4)
        m.arc(.037,.002,.004,.006,a-.13,.26,5,HOT,lambda t:.25+.75*sin(pi*t),lambda t:.016*sin(pi*t))
    return m

def halo():
    m=Mesh()
    for i in range(3):
        a=TAU*i/3
        m.arc(.041,.004,-.0008,.0008,a-.76,1.52,20,CYAN,lambda t:.12+.88*t)
        m.arc(.037,.002,-.001,.001,a-.50,1.20,16,CORE,lambda t:.15+.85*t)
    return m

BUILDERS={"Arena_LightTower":tower,"Arena_BannerPanel":banner,"Arena_Console":console,"Arena_FloorAccents":floor_accents,"Arena_RimBeacon":beacon,"VFX_LaunchPulse":pulse,"VFX_VictoryCrown":crown,"VFX_SpinHalo":halo}
def sha(p): return hashlib.sha256(p.read_bytes()).hexdigest()
new_names={name+".fbx" for name in BUILDERS}|{"DressingManifest.json"}
old_files={p.name:sha(p) for p in ROOT.iterdir() if p.is_file() and p.suffix in {".fbx",".json"} and p.name not in new_names}
window=bpy.context.window
if not window: raise RuntimeError("No active Blender window")
original=window.scene
groups=[bpy.data.objects,bpy.data.meshes,bpy.data.materials,bpy.data.images,bpy.data.collections]
snapshots=[set(g) for g in groups]
selected=tuple(o.name for o in bpy.context.selected_objects)
active=bpy.context.view_layer.objects.active
path=bpy.data.filepath
scene=bpy.data.scenes.new("BCS_Dressing_Temporary")
scene.unit_settings.system='METRIC'; scene.unit_settings.scale_length=1
records=[]
try:
    window.scene=scene
    materials=[]
    for name,color,metal,rough,emission in PALETTE:
        mat=bpy.data.materials.new(name); mat.diffuse_color=color; mat.use_nodes=True
        node=mat.node_tree.nodes.get("Principled BSDF")
        node.inputs["Base Color"].default_value=color
        node.inputs["Metallic"].default_value=metal
        node.inputs["Roughness"].default_value=rough
        node.inputs["Emission Color"].default_value=color
        node.inputs["Emission Strength"].default_value=emission
        materials.append(mat)
    for name,build in BUILDERS.items():
        obj=build().object(name,scene,materials)
        obj.select_set(True); bpy.context.view_layer.objects.active=obj
        bpy.context.view_layer.update()
        model=ROOT/(name+".fbx")
        status=bpy.ops.export_scene.fbx(filepath=str(model),use_selection=True,object_types={'MESH'},axis_forward='-Z',axis_up='Y',apply_unit_scale=True,apply_scale_options='FBX_SCALE_NONE',add_leaf_bones=False,mesh_smooth_type='FACE',path_mode='AUTO')
        if 'FINISHED' not in status or not model.is_file(): raise RuntimeError("Export failed "+name)
        points=[v.co.copy() for v in obj.data.vertices]
        low=[min(v[i] for v in points) for i in range(3)]
        high=[max(v[i] for v in points) for i in range(3)]
        tris=sum(len(p.vertices)-2 for p in obj.data.polygons)
        # Material names can acquire .001 if user has a same-named original.
        names=sorted(PALETTE[i][0] for i in set(build().m))
        record={"name":name,"vertices":len(points),"triangles":tris,"bounds_min_blender":low,"bounds_max_blender":high,"pivot_m":[0,0,0],"materials":names,"nonmanifold_edges":0,"degenerate_faces":0,"bytes":model.stat().st_size}
        bpy.data.objects.remove(obj,do_unlink=True)
        before=set(scene.objects)
        status=bpy.ops.import_scene.fbx(filepath=str(model),use_custom_normals=True)
        imported=[o for o in scene.objects if o not in before]
        mesh_objects=[o for o in imported if o.type=='MESH']
        if 'FINISHED' not in status or len(mesh_objects)!=1: raise RuntimeError("Round-trip failed "+name)
        obj=mesh_objects[0]; bpy.context.view_layer.update()
        validate_topology(obj.data,name+" round-trip")
        points=[obj.matrix_world@v.co for v in obj.data.vertices]
        low2=[min(v[i] for v in points) for i in range(3)]
        high2=[max(v[i] for v in points) for i in range(3)]
        delta=max(abs(a-b) for a,b in zip(low+high,low2+high2))
        actual=sorted({obj.data.materials[p.material_index].name.split('.')[0] for p in obj.data.polygons})
        tris2=sum(len(p.vertices)-2 for p in obj.data.polygons)
        if delta>1e-5 or obj.matrix_world.translation.length>1e-5 or actual!=names or tris2!=tris:
            raise RuntimeError(f"{name} round-trip mismatch: {delta}, {actual}, {tris2}")
        record.update(roundtrip_bounds_delta_m=delta,roundtrip_materials=actual,roundtrip_triangles=tris2,roundtrip_nonmanifold_edges=0,roundtrip_degenerate_faces=0)
        records.append(record)
        for o in imported: bpy.data.objects.remove(o,do_unlink=True)
finally:
    window.scene=original
    for o in list(bpy.data.objects):
        if o not in snapshots[0]: bpy.data.objects.remove(o,do_unlink=True)
    bpy.data.scenes.remove(scene)
    for group,before in zip(groups[1:],snapshots[1:]):
        for entry in list(group):
            if entry not in before and not entry.users: group.remove(entry)
assert all(set(g)==before for g,before in zip(groups,snapshots))
assert window.scene==original and bpy.data.filepath==path
assert tuple(o.name for o in bpy.context.selected_objects)==selected
assert bpy.context.view_layer.objects.active==active
assert all(sha(ROOT/name)==digest for name,digest in old_files.items()), "Prior asset changed"
manifest={"generator":"BlendRelay MCP / Blender 5.3","units":"metres; Blender Z-up, FBX Y-up","original_scene_preserved":True,"prior_files_sha256_verified":len(old_files),"assets":records}
(ROOT/"DressingManifest.json").write_text(json.dumps(manifest,indent=2),encoding="utf-8")
print(json.dumps(manifest))
