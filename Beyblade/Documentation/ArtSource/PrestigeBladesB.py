"""Prestige blade set B — procedural, original Blender geometry.
Run: blender -b -t 3 --python Documentation/ArtSource/PrestigeBladesB.py
All authoring coordinates in millimetres; applied mesh data in metres.
"""
import bpy, math, json, hashlib
from mathutils import Vector, Matrix
from math import sin, cos, pi
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Assets/Project/Models/Prestige"
ART = ROOT / "Documentation/ArtSource"
EVID = ROOT / "Documentation/QA/Evidence/VisualArtB"
for p in (OUT, ART, EVID): p.mkdir(parents=True, exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.unit_settings.system = 'METRIC'
scene.unit_settings.scale_length = 1.0
scene.unit_settings.length_unit = 'METERS'
palette = {
    "Steel": ((.47,.54,.65), .92,.24), "DarkSteel": ((.014,.020,.035), .84,.30),
    "Gold": ((.83,.40,.032), .84,.24), "Titanium": ((.12,.18,.27),.88,.25),
    "Red": ((.47,.005,.012), .48,.29), "Blue": ((.007,.045,.43),.56,.28),
    "Cyan": ((.004,.38,.63),.39,.26), "Violet": ((.23,.009,.47),.50,.28),
    "Teal": ((.005,.26,.095),.50,.30), "Orange": ((.80,.085,.009),.48,.27),
    "White": ((.86,.89,.91),.43,.25),
}
M={}
for name,(color,metal,rough) in palette.items():
    m=bpy.data.materials.new("Prestige_"+name); m.use_nodes=True
    b=m.node_tree.nodes.get("Principled BSDF")
    b.inputs['Base Color'].default_value=(*color,1)
    b.inputs['Metallic'].default_value=metal
    b.inputs['Roughness'].default_value=rough
    m.diffuse_color=(*color,1)
    M[name]=m

COL=None
def mesh(name, verts, faces, mat, bevel=.15, face_mats=None, smooth=False):
    me=bpy.data.meshes.new(name); me.from_pydata(verts,[],faces); me.update()
    ob=bpy.data.objects.new(name,me); COL.objects.link(ob)
    mats=[mat] if isinstance(mat,str) else mat
    for m in mats: me.materials.append(M[m])
    if face_mats:
        for p,i in zip(me.polygons, face_mats): p.material_index=i
    if smooth:
        for p in me.polygons: p.use_smooth = len(p.vertices)==4
    if bevel:
        mod=ob.modifiers.new("Machined edge", 'BEVEL'); mod.width=bevel
        mod.segments=2; mod.limit_method='ANGLE'; mod.angle_limit=.35
        mod.affect='EDGES'; mod.use_clamp_overlap=True
        norm=ob.modifiers.new("Weighted metal normals",'WEIGHTED_NORMAL'); norm.keep_sharp=True
    return ob

def xy(r,a): return r*cos(a),r*sin(a)
def prism(name,coords,z0,z1,mat,bevel=.15):
    # Guarantee CCW winding for cap normals.
    area=sum(x*y2-x2*y for (x,y),(x2,y2) in zip(coords,coords[1:]+coords[:1]))
    if area<0: coords=list(reversed(coords))
    n=len(coords); verts=[(x,y,z) for z in (z0,z1) for x,y in coords]
    faces=[tuple(reversed(range(n))),tuple(range(n,2*n))]
    faces.extend((i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n))
    return mesh(name,verts,faces,mat,bevel)

def poly(name,polar,angle,z0,z1,mat,bevel=.15):
    return prism(name,[xy(r,angle+math.radians(a)) for r,a in polar],z0,z1,mat,bevel)

def ring(name,profile,mat,n=128,shape=None,bevel=.10):
    # closed lathed profile, cross-section listed around perimeter.
    verts=[]
    for r,z in profile:
        for i in range(n):
            a=2*pi*i/n
            rr = shape(a,r) if shape else r
            verts.append((*xy(rr,a),z))
    faces=[]
    for j in range(len(profile)):
        k=(j+1)%len(profile)
        for i in range(n):
            t=(i+1)%n
            faces.append((j*n+i,j*n+t,k*n+t,k*n+i))
    # ensure consistent outward normal based on profile signed orientation
    area=sum(r*z2-r2*z for (r,z),(r2,z2) in zip(profile,profile[1:]+profile[:1]))
    if area<0: faces=[tuple(reversed(f)) for f in faces]
    return mesh(name,verts,faces,mat,bevel,smooth=True)

def annulus(name,rin,rout,z0,z1,mat,bevel=.12):
    return ring(name,[(rin,z0),(rout,z0),(rout,z1),(rin,z1)],mat,128,None,bevel)

def fastener(name,r,a,z,mat="Steel",size=.95):
    cx,cy=xy(r,a)
    def disk(rad,off,n):
        return [(cx+rad*cos(off+2*pi*i/n),cy+rad*sin(off+2*pi*i/n)) for i in range(n)]
    prism(name+"_rim",disk(size,a,8),z,z+.32,mat,.07)
    prism(name+"_socket",disk(size*.47,a+pi/6,6),z+.32,z+.37,"DarkSteel",.02)

def rib(name,r0,r1,a,w,z,mat):
    # thin tapering machined ridges
    coords=[xy(r0,a-w),xy(r1,a-w*.45),xy(r1,a+w*.45),xy(r0,a+w)]
    prism(name,coords,z,z+.32,mat,.06)

def emblem(name,pattern,primary,secondary):
    # Segmented outer glyphs frame a covered, independently sculpted hub.
    for i in range(pattern["n"]):
        a=2*pi*i/pattern["n"]+pattern.get("rot",0)
        poly(name+"_glyph_%02d"%i,pattern["glyph"],a,7.75,8.65,primary,.08)
    annulus(name+"_crown_edge",9.6,10.25,8.45,9.0,secondary,.08)
    # Cap overlaps the 8 mm mounting aperture from above, while keeping the
    # lower socket open. All additional geometry stays inside the 9 mm height.
    def disk(label,r,z0,z1,mat,n=48,phase=0,bevel=.12):
        return prism(name+"_"+label,[xy(r,phase+2*pi*i/n) for i in range(n)],z0,z1,mat,bevel)
    def mark(label,points,mat,z0=8.12,z1=8.95,angle=0,bevel=.11):
        return prism(name+"_"+label,[(x*cos(angle)-y*sin(angle),x*sin(angle)+y*cos(angle))
            for x,y in points],z0,z1,mat,bevel)
    # The outer crown hides the cap perimeter. A lower segment count here
    # avoids spending hundreds of triangles on an occluded circular edge.
    disk("hub_cap",9.82,7.18,7.96,secondary,20,bevel=.18)
    disk("hub_enamel_field",8.83,7.90,8.20,pattern["base"],20,bevel=.09)
    # Each original crest has its own relief geometry and topology rather
    # than reusing a common symbol with a different colour.
    if name=="Tempest":
        disk("storm_core",7.75,8.13,8.32,"Blue",24)
        vane=[(.8,.4),(2.1,5.8),(5.0,6.1),(6.0,3.3),(3.1,3.5),(2.8,.3),(1.4,-1.1)]
        for j in range(3):
            a=2*pi*j/3
            mark("storm_vane_"+str(j),vane,"Steel",8.28,8.83,a)
            mark("storm_flash_"+str(j),[(2.3,4.8),(4.7,5.6),(5.0,4.3),(3.4,4.0),(2.0,1.1)],"Cyan",8.81,8.97,a,.06)
        disk("storm_eye",1.25,8.28,8.94,"Cyan",8,pi/8,.08)
    elif name=="Obsidian":
        disk("onyx_field",7.7,8.10,8.34,"DarkSteel",8,pi/8,.05)
        shield=[(-6.0,4.1),(0,6.7),(6.0,4.1),(5.2,-2.3),(0,-7.0),(-5.2,-2.3)]
        mark("bastion_shield",shield,"Titanium",8.30,8.78)
        mark("bastion_inset",[(0,5.6),(4.1,2.9),(3.4,-2.0),(0,-5.7),(-3.4,-2.0),(-4.1,2.9)],"DarkSteel",8.76,8.88,bevel=.035)
        mark("bastion_spear",[(0,5.0),(1.4,.7),(3.6,-.3),(1.25,-1.0),(0,-4.7),(-1.25,-1.0),(-3.6,-.3),(-1.4,.7)],"Violet",8.87,8.99,bevel=0)
    elif name=="Solaris":
        disk("solar_enamel",7.8,8.08,8.33,"Red",24)
        for j in range(8):
            a=2*pi*j/8
            mark("solar_flare_"+str(j),[(-1.8,2.7),(-2.1,4.4),(0,7.6),(1.4,4.9),(1.7,2.6)],"Gold",8.26,8.84,a)
        disk("solar_nucleus",3.6,8.35,8.85,"Gold",12,pi/12,.15)
        disk("solar_fire",2.62,8.82,8.98,"Orange",8,pi/8,.05)
    elif name=="Frostbite":
        disk("ice_field",7.9,8.06,8.31,"Cyan",12,pi/12)
        # Six split crystal branches joined by a faceted central snow crystal.
        for j in range(6):
            a=2*pi*j/6
            mark("ice_branch_"+str(j),[(-.75,1.5),(-.75,3.65),(-2.0,4.9),(-2.0,6.1),(-.4,5.1),(0,7.5),(.4,5.1),(2.0,6.1),(2.0,4.9),(.75,3.65),(.75,1.5)],"White",8.28,8.91,a,.07)
        disk("ice_crystal",2.5,8.31,8.99,"Steel",6,pi/6,.10)
        disk("ice_jewel",1.25,8.93,8.99,"Cyan",6,pi/6,.015)
    elif name=="Venom":
        disk("venom_field",7.65,8.08,8.31,"Teal",12,pi/12)
        fang=[(-5.8,4.0),(-1.8,6.8),(4.8,5.7),(6.5,2.3),(2.4,3.1),(-.8,2.2),(-1.4,-2.5),(-3.8,-4.7),(-3.0,.3)]
        for j in range(2):
            a=pi*j
            mark("venom_fang_"+str(j),fang,"Titanium",8.29,8.83,a)
            mark("venom_vein_"+str(j),[(-4.4,3.7),(-1.7,5.3),(3.8,4.8),(4.9,3.5),(1.4,3.8),(-1.4,2.7),(-2.7,.3)],"Violet",8.80,8.98,a,.06)
        mark("venom_eye",[(0,2.8),(1.15,0),(0,-2.8),(-1.15,0)],"Teal",8.36,8.98,bevel=.08)

# Sector outlines are deliberately different, not alternate colours of one mesh.
# Radius 37 mm is the blade's outer radial envelope. Panel edges stay inside it.
DESIGNS = [
 dict(name="Tempest",n=4,phase=0,base="Titanium",panel="Blue",accent="Cyan",edge="Steel",
      outline=[(21,-43),(28,-40),(32,-32),(35,-20),(37,-5),(34,7),(31,12),(33,24),(25,41),(21,43)],
      armor=[(19,-31),(25,-35),(31,-27),(35,-9),(32,4),(27,8),(30,22),(25,30),(19,26)],
      inlay=[(21,-25),(26,-27),(31,-18),(33,-8),(29,2),(25,2),(22,15),(20,10)],
      stripe=[(23,-22),(27,-24),(31,-15),(32,-9),(28,-9),(25,-15)],
      crest=[(12,-34),(15,-26),(18,-8),(16,12),(13,23),(12,5)],
      glyph=[(10.8,-23),(13,-16),(14.1,2),(12.8,-1),(13.5,21),(11.2,10)],
      vents=3, bolts=[(29,17),(23,-33)]),
 dict(name="Obsidian",n=4,phase=pi/4,base="DarkSteel",panel="Titanium",accent="Violet",edge="Steel",
      outline=[(20,-43),(28,-42),(34,-30),(37,-17),(37,17),(34,29),(28,41),(20,43)],
      armor=[(19,-32),(27,-36),(34,-23),(35,15),(28,33),(19,29)],
      inlay=[(22,-25),(30,-23),(33,-11),(33,10),(29,24),(22,22),(25,0)],
      stripe=[(26,-25),(31,-19),(33,-6),(30,-4),(27,-14)],
      crest=[(12,-33),(17,-25),(19,0),(17,25),(12,33),(14,0)],
      glyph=[(10.8,-25),(13.9,0),(10.8,25),(12,0)],
      vents=2,bolts=[(31,20),(25,-28)]),
 dict(name="Solaris",n=6,phase=0,base="Gold",panel="Red",accent="Orange",edge="Gold",
      outline=[(21,-28),(28,-27),(31,-20),(35,-12),(37,0),(32,12),(30,15),(34,23),(25,29),(21,29)],
      armor=[(19,-22),(25,-25),(30,-15),(35,0),(30,11),(26,13),(24,25),(19,22)],
      inlay=[(21,-16),(26,-18),(31,-6),(32,1),(28,7),(24,9),(23,18),(21,11)],
      stripe=[(24,-15),(29,-8),(32,0),(28,1),(26,-6)],
      crest=[(12,-20),(16,-18),(19,0),(16,18),(12,20),(13,0)],
      glyph=[(10.8,-17),(13.9,0),(10.8,17),(11.7,0)],
      vents=2,bolts=[(27,14)]),
 dict(name="Frostbite",n=6,phase=pi/6,base="Steel",panel="Cyan",accent="White",edge="Titanium",
      outline=[(20,-29),(30,-29),(34,-23),(32,-15),(37,-4),(32,6),(36,15),(30,25),(25,29),(20,29)],
      armor=[(18,-22),(27,-27),(31,-21),(29,-12),(35,-4),(29,8),(33,15),(27,23),(20,20)],
      inlay=[(21,-18),(26,-20),(25,-9),(31,-4),(26,7),(29,14),(25,17),(22,8)],
      stripe=[(22,-18),(26,-18),(25,-10),(29,-4),(25,-3),(23,-9)],
      crest=[(12,-22),(17,-18),(15,-5),(19,0),(15,6),(16,19),(12,13)],
      glyph=[(10.8,-18),(13.7,-13),(12.8,0),(14.2,9),(11,17),(11.8,0)],
      vents=3,bolts=[(26,20)]),
 dict(name="Venom",n=4,phase=pi/4,base="DarkSteel",panel="Teal",accent="Violet",edge="Titanium",
      outline=[(20,-43),(26,-42),(34,-35),(37,-19),(37,-6),(31,7),(26,9),(31,20),(30,33),(22,42),(20,43)],
      armor=[(19,-32),(27,-36),(34,-20),(35,-8),(29,4),(23,7),(28,21),(25,32),(19,28)],
      inlay=[(22,-25),(28,-24),(32,-15),(31,-7),(26,0),(22,2),(23,14),(21,18),(20,9)],
      stripe=[(24,-24),(28,-21),(30,-14),(29,-9),(26,-11),(24,-15)],
      crest=[(12,-35),(17,-26),(19,-10),(16,6),(14,6),(16,19),(12,26)],
      glyph=[(10.8,-23),(13.7,-18),(14,-3),(12.5,9),(11.3,3),(12.2,-7)],
      vents=3,bolts=[(28,23),(25,-31)]),
]
def make_blade(d):
    global COL
    name=d["name"]
    COL=bpy.data.collections.new("Blade_"+name); scene.collection.children.link(COL)
    # Continuous load-bearing ring, lower machined band and common central aperture.
    annulus(name+"_mount",8.0,17.8,0,2.2,"DarkSteel",.24)
    annulus(name+"_lower_flange",13.5,24.0,.4,2.8,"Titanium",.30)
    annulus(name+"_inner_housing",8.0,15.1,2.2,6.8,d["base"],.22)
    annulus(name+"_recessed_gasket",10.0,19.7,3.0,4.4,"DarkSteel",.18)
    annulus(name+"_machined_shoulder",17.0,22.1,2.7,4.2,d["edge"],.22)
    annulus(name+"_medallion",8.0,14.5,6.6,7.7,"DarkSteel",.16)
    annulus(name+"_medallion_border",13.9,15.1,7.3,8.2,d["edge"],.13)
    # Shape-specific sector structure, each has broad load bearing edge,
    # stepped steel, enamel, high relief crest and fine detail grooves.
    for i in range(d["n"]):
        a=d["phase"]+2*pi*i/d["n"]; prefix=name+"_%02d"%i
        poly(prefix+"_load_tooth",d["outline"],a,1.05,4.0,d["edge"],.34)
        poly(prefix+"_armor_base",[(r-.35,t) for r,t in d["armor"]],a,3.75,5.55,d["base"],.29)
        poly(prefix+"_armor_shell",d["armor"],a,5.25,7.0,d["panel"],.24)
        poly(prefix+"_raised_inlay",d["inlay"],a,6.9,7.95,d["accent"],.18)
        poly(prefix+"_metal_edge",d["stripe"],a,7.90,8.42,d["edge"],.09)
        poly(prefix+"_inner_crest",d["crest"],a,6.0,8.45,d["panel"],.20)
        # Fractured dark recessed lines arranged across the shoulder.
        for j in range(d["vents"]):
            t=(-.5*(d["vents"]-1)+j)*math.radians(7.5)
            rib(prefix+"_slot_%d"%j,16.8,20.5,a+t,.030,7.03,"DarkSteel")
        for j,(r,t) in enumerate(d["bolts"]):
            fastener(prefix+"_bolt_%d"%j,r,a+math.radians(t),7.0,d["edge"],.90)
        # Fine face stripes through each flared edge; emphasize real geometry.
        for j in range(2):
            t=math.radians(-15+j*8)
            rib(prefix+"_etch_%d"%j,25.3,28.0,a+t,.014,7.98,"DarkSteel")
        # inset radial shoulder rivet
        fastener(prefix+"_hub_rivet",15.9,a+math.radians(26 if d["n"]==4 else 16),6.95,"Steel",.72)
    emblem(name,d,d["accent"],d["edge"])
    # Apply authoring-scale modifiers and transform vertices into metres.
    objs=list(COL.objects)
    for ob in objs:
        bpy.context.view_layer.objects.active=ob
        ob.select_set(True)
        for mod in list(ob.modifiers):
            bpy.ops.object.modifier_apply(modifier=mod.name)
        ob.data.transform(Matrix.Scale(.001,4))
        ob.select_set(False)
    # export a single material-preserving mesh from duplicates; editable
    # source pieces stay independent in their named collection.
    bpy.ops.object.select_all(action='DESELECT')
    copies=[]
    for ob in objs:
        cp=ob.copy(); cp.data=ob.data.copy(); scene.collection.objects.link(cp)
        cp.select_set(True); copies.append(cp)
    bpy.context.view_layer.objects.active=copies[0]
    bpy.ops.object.join()
    joined=bpy.context.object
    joined.name="Blade_"+name
    joined.data.name=joined.name+"_Mesh"
    verts=[v.co for v in joined.data.vertices]
    rad=max(math.hypot(v.x,v.y) for v in verts)
    # Bevels shave the very outer tips. Restore exact radial envelope, but
    # preserve mounting aperture within numerical manufacturing tolerance.
    scale=.037/rad
    zmin=min(v.z for v in verts); zmax=max(v.z for v in verts)
    for ob in objs+[joined]:
        for v in ob.data.vertices:
            v.co.x*=scale; v.co.y*=scale
            v.co.z=(v.co.z-zmin)*(.009/(zmax-zmin))
        ob.data.update()
    verts=[v.co for v in joined.data.vertices]
    rad=max(math.hypot(v.x,v.y) for v in verts)
    bounds=[(min(v[i] for v in verts),max(v[i] for v in verts)) for i in range(3)]
    assert abs(rad-.037)<1e-7 and abs(bounds[2][0])<1e-7 and abs(bounds[2][1]-.009)<1e-7
    fbx=OUT/(joined.name+".fbx")
    bpy.ops.export_scene.fbx(filepath=str(fbx),use_selection=True,object_types={'MESH'},
        axis_forward='-Z',axis_up='Y',global_scale=1,apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_ALL',bake_space_transform=False,
        use_mesh_modifiers=True,mesh_smooth_type='FACE',add_leaf_bones=False,bake_anim=False)
    print("PRESTIGE_B_EXPORT",name,"verts",len(verts),"faces",len(joined.data.polygons),
        "components",len(objs),"diameter_m",round(rad*2,7),"bounds",bounds,
        "materials",[m.name for m in joined.data.materials],flush=True)
    bpy.data.objects.remove(joined,do_unlink=True)
    return COL

collections=[make_blade(d) for d in DESIGNS]

# Contact sheet from the authored meshes (not illustrative replacements).
layout=[(-.108,.067),(0,.067),(.108,.067),(-.054,-.064),(.054,-.064)]
rig=bpy.data.collections.new("Contact sheet — excluded from FBX");scene.collection.children.link(rig)
def plainmat(name,rgba,metal=0,rough=.5):
    m=bpy.data.materials.new(name);m.use_nodes=True
    b=m.node_tree.nodes.get('Principled BSDF'); b.inputs['Base Color'].default_value=rgba
    b.inputs['Metallic'].default_value=metal;b.inputs['Roughness'].default_value=rough
    return m
floor=plainmat("Studio background",(.003,.006,.012,1),.04,.57)
labelmat=plainmat("Studio lettering",(.72,.86,1,1),.1,.35)
def rig_obj(name,data,loc):
    ob=bpy.data.objects.new(name,data);rig.objects.link(ob);ob.location=loc;return ob
for d,col,(x,y) in zip(DESIGNS,collections,layout):
    for ob in col.objects: ob.location=(x,y,0)
    # Caption is laid onto the presentation plane.
    txt=bpy.data.curves.new("Caption_"+d["name"],'FONT');txt.body=d["name"].upper()
    txt.align_x='CENTER';txt.align_y='CENTER';txt.size=.009
    txt.materials.append(labelmat)
    rig_obj("Caption_"+d["name"],txt,(x,y-.048,.0007))
me=bpy.data.meshes.new("Studio ground");me.from_pydata([(-1,-1,-.0007),(1,-1,-.0007),(1,1,-.0007),(-1,1,-.0007)],[],[(0,1,2,3)]);me.update()
ground=rig_obj("Studio ground",me,(0,0,0));me.materials.append(floor)
camdata=bpy.data.cameras.new("Contact camera");cam=rig_obj("Contact camera",camdata,(0,-.28,.73))
target=Vector((0,-.015,0));cam.rotation_euler=(target-cam.location).to_track_quat('-Z','Y').to_euler()
camdata.type='ORTHO';camdata.ortho_scale=.34;camdata.clip_start=.001;scene.camera=cam
def area(name,loc,power,color,size,target=(0,0,0)):
    data=bpy.data.lights.new(name,'AREA');data.energy=power;data.shape='DISK';data.size=size;data.color=color
    ob=rig_obj(name,data,loc);ob.rotation_euler=(Vector(target)-ob.location).to_track_quat('-Z','Y').to_euler()
area("Large softbox",(-.22,-.16,.28),17,(.93,.96,1),.18)
area("Warm rim",(.25,.19,.18),20,(1,.83,.69),.11)
area("Strip fill",(.02,-.26,.12),10,(.70,.84,1),.10)
area("Top sheen",(-.08,.18,.32),14,(1,1,1),.10)
scene.world=bpy.data.worlds.new("Studio world");scene.world.use_nodes=True
scene.world.node_tree.nodes['Background'].inputs[0].default_value=(.065,.085,.12,1)
scene.world.node_tree.nodes['Background'].inputs[1].default_value=.30
scene.render.engine='CYCLES'
scene.cycles.device='CPU';scene.cycles.samples=24;scene.cycles.use_denoising=True
scene.render.threads_mode='FIXED';scene.render.threads=3
scene.render.resolution_x=1440;scene.render.resolution_y=1080;scene.render.resolution_percentage=100
scene.render.image_settings.file_format='PNG'
scene.view_settings.view_transform='AgX'
scene.view_settings.exposure=-3.8
scene.view_settings.look='AgX - Medium High Contrast'
scene.render.filepath=str(EVID/"Prestige_Blades_B_Contact.png")
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(ART/"PrestigeBladesB.blend"))
bpy.ops.render.render(write_still=True)
# Independent FBX roundtrip. Validate center coverage with a downward ray
# through the authored origin; the lower mounting socket remains unchanged.
records=[]
baseline={"Tempest":(37088,5),"Obsidian":(35440,4),"Solaris":(39552,6),
    "Frostbite":(41304,5),"Venom":(37552,5)}
for d in DESIGNS:
    name=d["name"]; path=OUT/("Blade_"+name+".fbx")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(path))
    objects=list(bpy.context.scene.objects)
    assert len(objects)==1 and objects[0].type=='MESH',name
    o=objects[0]; me=o.data; me.calc_loop_triangles()
    vs=[o.matrix_world@v.co for v in me.vertices]
    r=max(math.hypot(v.x,v.y) for v in vs); lo=min(v.z for v in vs); hi=max(v.z for v in vs)
    inv=o.matrix_world.inverted()
    hit,point,normal,index=o.ray_cast(inv@Vector((0,0,.020)),inv.to_3x3()@Vector((0,0,-1)))
    center_z=(o.matrix_world@point).z if hit else None
    assert hit and .0075<=center_z<=.00901,(name,center_z)
    assert abs(r-.037)<1e-6 and abs(lo)<1e-6 and abs(hi-.009)<1e-6,name
    assert o.matrix_world.translation.length<1e-6,name
    materials=[m.name for m in me.materials]
    tris=len(me.loop_triangles)
    assert len(materials)==baseline[name][1] and all(m in {"Prestige_"+k for k in palette} for m in materials),name
    assert tris<=baseline[name][0]+3000,(name,tris)
    row=dict(name=name,sha256=hashlib.sha256(path.read_bytes()).hexdigest(),bytes=path.stat().st_size,
        meshes=1,vertices=len(vs),triangles=tris,triangle_delta=tris-baseline[name][0],
        materials=materials,radius_m=r,z_min_m=lo,z_max_m=hi,center_surface_m=center_z,
        zero_area_triangles=sum(t.area<1e-15 for t in me.loop_triangles))
    assert row["zero_area_triangles"]==0,(name,row["zero_area_triangles"])
    records.append(row); print("PRESTIGE_B_REIMPORT",json.dumps(row),flush=True)
(EVID/"Prestige_Blades_B_Validation.json").write_text(json.dumps(records,indent=2),encoding="utf-8")
print("PRESTIGE_B_COMPLETE",flush=True)
