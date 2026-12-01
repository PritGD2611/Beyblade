"""Original optional Prestige esports trophy. Blender 5.3.
Run from project root: blender -b -t 3 --python Documentation/ArtSource/PrestigeVenueTrophy.py
Physical mesh: 45 mm wide x 65 mm high, Z up, front -Y, base origin.
FBX: metres, -Z forward / Y up, mesh only, one renderer/material.
"""
import bpy, bmesh, math, json, sys
from pathlib import Path
from mathutils import Vector
from math import sin,cos,pi
ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/"Assets/Project/Models/PrestigeVenue"
SRC=ROOT/"Documentation/ArtSource"
QA=ROOT/"Documentation/QA/Evidence/VisualArtVenue"
for p in (OUT,SRC,QA):p.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
scene.unit_settings.system='METRIC'
scene.unit_settings.scale_length=1
scene.render.engine='BLENDER_EEVEE'
M={}
def mat(name,rgb,metal,rough,emission=0):
    m=bpy.data.materials.new(name);m.diffuse_color=(*rgb,1);m.use_nodes=True
    p=m.node_tree.nodes.get("Principled BSDF")
    p.inputs["Base Color"].default_value=(*rgb,1)
    p.inputs["Metallic"].default_value=metal;p.inputs["Roughness"].default_value=rough
    if emission:
        p.inputs["Emission Color"].default_value=(*rgb,1)
        p.inputs["Emission Strength"].default_value=emission
    return m
for name,rgb,metal,rough,em in [
    ("DarkSteel",(.055,.078,.105),.82,.31,0),
    ("Steel",(.52,.63,.73),.86,.24,0),
    ("Gold",(.82,.42,.063),.75,.24,0),
    ("Cyan",(.025,.65,.93),.35,.24,.40),
    ("Blue",(.022,.11,.67),.48,.27,0),
]:
    M[name]=mat("Prestige_"+name,rgb,metal,rough,em)
asset=bpy.data.collections.new("Venue Trophy • editable components");scene.collection.children.link(asset)
COL=asset
def mesh(name,v,f,m,bevel=.2):
    me=bpy.data.meshes.new(name);me.from_pydata(v,[],f);me.update()
    bm=bmesh.new();bm.from_mesh(me);bmesh.ops.recalc_face_normals(bm,faces=bm.faces);bm.to_mesh(me);bm.free()
    o=bpy.data.objects.new(name,me);COL.objects.link(o);me.materials.append(M[m])
    bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o
    if bevel:
        mod=o.modifiers.new("Machined chamfer","BEVEL");mod.width=bevel;mod.segments=2;mod.limit_method='ANGLE';mod.angle_limit=.2;mod.harden_normals=True
        bpy.ops.object.modifier_apply(modifier=mod.name)
    mod=o.modifiers.new("Weighted normals","WEIGHTED_NORMAL");mod.keep_sharp=True
    bpy.ops.object.modifier_apply(modifier=mod.name)
    o.select_set(False);return o
def prism(name,pts,a,b,m,axis='y',bevel=.2):
    n=len(pts)
    v=[(x,t,z) if axis=='y' else (x,z,t) for t in (a,b) for x,z in pts]
    f=[tuple(reversed(range(n))),tuple(range(n,2*n))]+[(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)]
    return mesh(name,v,f,m,bevel)
def octagon(rx,ry,cut=.31):
    return [(rx*(1-cut),ry),(rx,ry*(1-cut)),(rx,-ry*(1-cut)),(rx*(1-cut),-ry),
            (-rx*(1-cut),-ry),(-rx,-ry*(1-cut)),(-rx,ry*(1-cut)),(-rx*(1-cut),ry)]
def foot(name,rx,ry,z0,z1,m,b=.4):return prism(name,octagon(rx,ry),z0,z1,m,'z',b)
def panel(name,pts,front,back,m,b=.25):return prism(name,pts,front,back,m,'y',b)
def track(name,pts,width,front,back,m):
    for i,(p,q) in enumerate(zip(pts,pts[1:])):
        dx=q[0]-p[0];dz=q[1]-p[1];length=math.hypot(dx,dz)
        nx=-dz/length*width/2;nz=dx/length*width/2
        panel(name+"_%d"%i,[(p[0]+nx,p[1]+nz),(q[0]+nx,q[1]+nz),(q[0]-nx,q[1]-nz),(p[0]-nx,p[1]-nz)],front,back,m,.06)
# Sculptural layered podium. No lettering, no copyrighted imagery.
foot("01_octagonal plinth",22.5,14.2,0,4.5,"DarkSteel",.55)
foot("02_gold perimeter lip",21.2,13.5,4.2,5.1,"Gold",.18)
foot("03_beveled riser",18.4,12.5,5.1,9.3,"DarkSteel",.52)
foot("04_cyan energy collar",18,12.1,9.1,9.9,"Cyan",.16)
foot("05_inset deck",16.5,10.8,9.9,11.5,"Steel",.29)
# Upright central tapered spine. The front/back shells overlap to form a
# coherent solid with a sculptural open fork silhouette.
panel("06_central spine", [(-7,10.8),(7,10.8),(5,24),(3.8,36),(-3.8,36),(-5,24)],-4.5,4.5,"DarkSteel",.55)
panel("07_gold central chevron",[(-5.8,12),(5.8,12),(3.5,25),(0,31),(-3.5,25)],-5.05,-4.4,"Gold",.25)
panel("08_spine cyan inlet",[(-1,15),(1,15),(1.5,25),(0,28),(-1.5,25)],-5.2,-5.03,"Cyan",.10)
# Two angular trophy wings curve outward and then back toward the raised
# central diamond. Empty spaces between wing and spine are intentional.
for side in (-1,1):
    label="Left" if side<0 else "Right"
    mirror=lambda points:[(side*x,z) for x,z in points]
    shape=[(4,11),(11,14),(14,22),(21.6,35),(22.5,47),(17.8,56),(17.1,45),(11.4,35),(8.5,26),(5.5,20)]
    panel(label+"_forged wing",mirror(shape),-3.2,3.2,"Gold",.58)
    inlay=[(6.8,16),(10.1,18),(12.5,24),(19.9,36),(20.4,45),(18.9,47),(16.6,42),(10.3,31)]
    panel(label+"_recessed navy armor",mirror(inlay),-3.8,-3.1,"DarkSteel",.28)
    track(label+"_cyan circuit",mirror([(8.8,20),(12,27),(17.7,36),(19.1,43)]),.72,-4,-3.78,"Cyan")
    panel(label+"_rear brace",mirror([(4,13),(10,16),(15,26),(17,37),(13,31),(6,21)]),2.8,4.8,"Steel",.26)
    for z,x in ((19,10),(37,18)):
        # Hex fasteners embedded in the front wing.
        pts=[(side*x+.85*cos(pi/3*k),z+.85*sin(pi/3*k)) for k in range(6)]
        panel(label+"_hex bolt",pts,-4.1,-3.75,"Steel",.08)
# Crown medallion: thick bevelled diamond, backed by the spine and joined
# to both wing shoulders via a small hidden steel bridge.
panel("09_crown support",[(-9,34),(9,34),(7,43),(-7,43)],-3.8,3.8,"DarkSteel",.35)
outer=[(0,65),(13.5,50),(9.2,36),(0,31),(-9.2,36),(-13.5,50)]
panel("10_champion faceted crown",outer,-5.3,5.3,"Gold",.58)
mid=[(0,61.2),(10.5,49.8),(6.9,39),(0,35),(-6.9,39),(-10.5,49.8)]
panel("11_blue enamel shield",mid,-6.0,-5.15,"Blue",.38)
track("12_halo circuit",[(0,59.1),(8.6,49.5),(5.7,40.5),(0,37),(-5.7,40.5),(-8.6,49.5),(0,59.1)],.62,-6.15,-5.95,"Cyan")
# Own geometric victory mark, no copied crest: three rising wedges.
for x,z,h in ((-3.8,43,6.2),(0,43,10.2),(3.8,43,6.2)):
    panel("13_rising crest",[(x-1.4,z),(x+1.4,z),(x+1.4,z+h-1.5),(x,z+h),(x-1.4,z+h-1.5)],-6.7,-5.9,"Gold",.14)
# A subtle sculptural front base plaque with two gold chevrons.
panel("14_plaque",[(-12,5.3),(12,5.3),(10.4,8.6),(-10.4,8.6)],-12.8,-12.1,"DarkSteel",.18)
for x in (-7,0,7):
    panel("15_plaque accent",[(x-2,6.1),(x,6.9),(x+2,6.1),(x+2,6.8),(x,7.7),(x-2,6.8)],-13,-12.75,"Gold",.06)

# Normalize to exact specified envelope and bake millimetres into metres.
original=list(asset.objects)
coords=[v.co for o in original for v in o.data.vertices]
xmin,xmax=min(v.x for v in coords),max(v.x for v in coords)
zmin,zmax=min(v.z for v in coords),max(v.z for v in coords)
for o in original:
    for v in o.data.vertices:
        v.co.x=(v.co.x-(xmin+xmax)/2)*.045/(xmax-xmin)
        v.co.y*=.001
        v.co.z=(v.co.z-zmin)*.065/(zmax-zmin)
    o.data.update()
# Material-batched runtime export, with originals retained in the blend.
groups={}
for o in original:
    copy=o.copy();copy.data=o.data.copy();asset.objects.link(copy)
    groups.setdefault(o.data.materials[0].name,[]).append(copy)
exports=[]
for name,parts in sorted(groups.items()):
    bpy.ops.object.select_all(action='DESELECT')
    for part in parts:part.select_set(True)
    bpy.context.view_layer.objects.active=parts[0]
    if len(parts)>1:bpy.ops.object.join()
    o=bpy.context.view_layer.objects.active;o.name="Venue_Trophy_"+name.removeprefix("Prestige_");o.data.name=o.name
    exports.append(o)
bpy.ops.object.select_all(action='DESELECT')
for o in exports:o.select_set(True)
bpy.context.view_layer.objects.active=exports[0]
target=OUT/"Venue_Trophy.fbx"
bpy.ops.export_scene.fbx(filepath=str(target),use_selection=True,object_types={'MESH'},
    axis_forward='-Z',axis_up='Y',apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',
    bake_space_transform=False,use_mesh_modifiers=True,add_leaf_bones=False,path_mode='AUTO')
for o in exports:o.data.calc_loop_triangles()
v=[o.matrix_world@v.co for o in exports for v in o.data.vertices]
bounds=[[min(c[i] for c in v),max(c[i] for c in v)] for i in range(3)]
stats=dict(file=target.name,bounds_m=bounds,triangles=sum(len(o.data.loop_triangles) for o in exports),
    meshes=len(exports),materials=sorted(groups),editable_components=len(original),bytes=target.stat().st_size,
    front="Blender -Y",placement="optional studio/career display, not in playable bowl")
(QA/"TrophyGeometry.json").write_text(json.dumps(stats,indent=2))
print("PRESTIGE_VENUE "+json.dumps(stats),flush=True)
for o in exports:bpy.data.objects.remove(o,do_unlink=True)
# Showroom evidence is authored after export; only the trophy mesh goes to FBX.
COL=bpy.data.collections.new("Trophy evidence studio • not exported");scene.collection.children.link(COL)
M["Studio"]=mat("Studio_Navy",(.013,.025,.05),.18,.45)
prism("Backdrop",[(-.18,-.18),(.18,-.18),(.18,.18),(-.18,.18)],-.002,-.0001,"Studio","z",0)
def light(name,loc,power,size,color):
    d=bpy.data.lights.new(name,'AREA');d.energy=power;d.size=size;d.color=color
    o=bpy.data.objects.new(name,d);COL.objects.link(o);o.location=loc
    o.rotation_euler=(Vector((0,0,.032))-o.location).to_track_quat('-Z','Y').to_euler()
light("Warm gold key",(-.075,-.09,.11),.22,.06,(1,.87,.72))
light("Cool rim",(.07,.045,.095),.30,.07,(.5,.78,1))
light("Front fill",(.03,-.11,.045),.11,.05,(.92,.95,1))
scene.world=bpy.data.worlds.new("Navy studio");scene.world.use_nodes=True
scene.world.node_tree.nodes["Background"].inputs[0].default_value=(.12,.16,.24,1)
scene.world.node_tree.nodes["Background"].inputs[1].default_value=.28
camd=bpy.data.cameras.new("Trophy Camera");cam=bpy.data.objects.new("Trophy Camera",camd);COL.objects.link(cam)
cam.location=(.065,-.19,.102);cam.rotation_euler=(Vector((0,0,.032))-cam.location).to_track_quat('-Z','Y').to_euler()
camd.type='ORTHO';camd.ortho_scale=.087;scene.camera=cam
scene.render.resolution_x=640;scene.render.resolution_y=720;scene.render.resolution_percentage=100
scene.render.image_settings.file_format='PNG';scene.render.filepath=str(QA/"Venue_Trophy.png")
scene.view_settings.view_transform='AgX';scene.view_settings.exposure=-.2
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(SRC/"PrestigeVenueTrophy.blend"))
if "--no-render" not in sys.argv:bpy.ops.render.render(write_still=True)
print("PRESTIGE_VENUE COMPLETE",flush=True)
