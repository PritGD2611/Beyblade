"""Fifth-pass stadium dressing and cosmetic meshes, authored and verified in Blender via BlendRelay."""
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

def circuit_rail():
    m=Mesh()
    # Low paired cobalt track rails with white direction blocks and cyan segments.
    for i in range(8):
        a=TAU*i/8+pi/8
        m.arc(1.255,.046,0,.013,a-.25,.50,12,RIM)
        m.arc(1.245,.010,.013,.021,a-.22,.44,10,BLUE)
        m.arc(1.266,.007,.013,.020,a-.22,.44,10,CYAN)
        for t in [-.18,0,.18]:
            b=a+t
            m.box(1.255*cos(b),1.255*sin(b),.013,.027,.030,.024,ALLOY,angle=b)
    return m

def rift_pylon():
    m=Mesh()
    # Short industrial amber barrier pairs, angled like the steeper Rift bowl.
    for i in range(8):
        a=TAU*i/8+pi/8
        m.arc(1.255,.047,0,.013,a-.14,.28,8,DARK)
        for t in [-.085,.085]:
            b=a+t
            x,y=1.255*cos(b),1.255*sin(b)
            m.box(x,y,.012,.026,.044,.056,RIM,angle=b)
            m.box(x,y,.025,.068,.030,.034,ALLOY,angle=b)
            m.box(x,y,.040,.061,.034,.020,GLOW,angle=b)
            m.box(x,y,.067,.079,.037,.044,AMBER,angle=b)
        m.arc(1.254,.010,.019,.027,a-.046,.092,5,HOT)
    return m

def vortex_fin():
    m=Mesh()
    # Swept teal fins, repeated rhythm but clear of the bowl and floor rails.
    for i in range(6):
        a=TAU*i/6
        m.arc(1.255,.044,0,.012,a-.28,.56,12,RIM)
        m.arc(1.255,.023,.011,.022,a-.25,.50,14,TEAL,
              lambda t:.45+.55*sin(pi*t),lambda t:.043*sin(pi*t)**1.7)
        m.arc(1.267,.008,.012,.018,a-.22,.44,12,CYAN,
              lambda t:.35+.65*sin(pi*t),lambda t:.028*sin(pi*t))
    return m

def comet():
    m=Mesh()
    # Two long swept comet tails with short satellite fragments and a raised head.
    m.arc(.041,.010,-.001,.001,-pi*.95,pi*.95,36,TEAL,lambda t:.07+.93*t**1.2)
    m.arc(.042,.003,-.0015,.0015,-pi*.86,pi*.86,32,CORE,lambda t:.06+.94*t)
    m.arc(.049,.004,-.0007,.0007,-pi*.80,pi*.70,24,CYAN,lambda t:.08+.92*t)
    for i in range(3):
        a=-pi*.78+i*.26
        m.arc(.053,.0025,-.0005,.0005,a,.13,5,CORE,lambda t:.25+.75*sin(pi*t))
    # Sculpted glint at the leading head; all components centered at top origin.
    m.rings([[(.048,-.003,0),(.053,0,0),(.048,.003,0),(.043,0,0)],
             [(.048,-.001,.003),(.050,0,.003),(.048,.001,.003),(.046,0,.003)]],CORE)
    return m

def prism():
    m=Mesh()
    # Six planar launch petals and six rising crystalline flares.
    for i in range(6):
        a=TAU*i/6
        def xy(r,t,z): return (r*cos(a+t),r*sin(a+t),z)
        m.arc(.056,.008,0,.0018,a-.30,.60,12,CYAN,lambda t:.3+.7*sin(pi*t))
        m.arc(.039,.005,0,.0025,a-.20,.40,8,CORE)
        m.rings([[xy(.026,-.12,0),xy(.058,-.06,0),xy(.061,.06,0),xy(.026,.12,0)],
                 [xy(.028,-.08,.003),xy(.055,-.035,.022),xy(.055,.035,.022),xy(.028,.08,.003)]],CORE)
    return m

def aurora():
    m=Mesh()
    # Alternating tall aurora curtains and lower concentric scallops.
    m.arc(.040,.003,0,.002,0,TAU,48,CORE)
    for i in range(6):
        a=TAU*i/6
        m.arc(.046,.004,.002,.005,a-.42,.84,16,CYAN,
              lambda t:.25+.75*sin(pi*t),lambda t:.049*sin(pi*t)**1.4)
        m.arc(.036,.0025,.004,.006,a-.27,.54,10,CORE,
              lambda t:.2+.8*sin(pi*t),lambda t:.028*sin(pi*t))
        m.arc(.051,.0018,.008,.010,a-.22,.44,8,TEAL,
              lambda t:.3+.7*sin(pi*t),lambda t:.013*sin(pi*t))
    return m

BUILDERS={"Arena_CircuitRail":circuit_rail,"Arena_RiftPylon":rift_pylon,"Arena_VortexFin":vortex_fin,"VFX_CometWake":comet,"VFX_PrismIgnition":prism,"VFX_AuroraCoronation":aurora}

def sha(p): return hashlib.sha256(p.read_bytes()).hexdigest()
new_names={name+".fbx" for name in BUILDERS}|{"FifthPassManifest.json"}
old_files={p.name:sha(p) for p in ROOT.iterdir() if p.is_file() and p.suffix in {".fbx",".json"} and p.name not in new_names}
window=bpy.context.window
if not window: raise RuntimeError("No active Blender window")
original=window.scene
groups=[bpy.data.objects,bpy.data.meshes,bpy.data.materials,bpy.data.images,bpy.data.collections]
snapshots=[set(g) for g in groups]
selected=tuple(o.name for o in bpy.context.selected_objects)
active=bpy.context.view_layer.objects.active
path=bpy.data.filepath
scene=bpy.data.scenes.new("BCS_FifthPass_Temporary")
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
(ROOT/"FifthPassManifest.json").write_text(json.dumps(manifest,indent=2),encoding="utf-8")
print(json.dumps(manifest))
