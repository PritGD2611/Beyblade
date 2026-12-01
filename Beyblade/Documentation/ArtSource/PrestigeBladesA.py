"""Blender 5.3: original Prestige blades A. Run from project root:
blender -b -t 3 --python Documentation/ArtSource/PrestigeBladesA.py
Meshes authored in millimetres, baked into metres before FBX export.
No externally sourced meshes, decals, trademarks or texture dependencies.
"""
import bpy, bmesh, math, os, json, sys
from mathutils import Vector
from pathlib import Path
from math import sin, cos, radians, pi
ROOT=Path(__file__).resolve().parents[2]
OUT=ROOT/"Assets/Project/Models/Prestige"
SOURCE=ROOT/"Documentation/ArtSource"
EVIDENCE=ROOT/"Documentation/QA/Evidence/VisualArtA"
for d in (OUT,SOURCE,EVIDENCE): d.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
scene.unit_settings.system='METRIC'
scene.unit_settings.scale_length=1
# Palette is shared across the Prestige pipeline. Material names are exact.
def mat(name, rgb, metallic, rough, emission=0):
    m=bpy.data.materials.new("Prestige_"+name)
    m.diffuse_color=(*rgb,1)
    m.use_nodes=True
    s=m.node_tree.nodes.get("Principled BSDF")
    s.inputs["Base Color"].default_value=(*rgb,1)
    s.inputs["Metallic"].default_value=metallic
    s.inputs["Roughness"].default_value=rough
    if emission:
        s.inputs["Emission Color"].default_value=(*rgb,1)
        s.inputs["Emission Strength"].default_value=emission
    return m
M={
"Steel":mat("Steel",(.52,.63,.73),.86,.24),
"DarkSteel":mat("DarkSteel",(.055,.078,.105),.82,.31),
"Gold":mat("Gold",(.82,.42,.063),.75,.24),
"Titanium":mat("Titanium",(.24,.32,.39),.86,.29),
"Red":mat("Red",(.64,.017,.026),.44,.29),
"Blue":mat("Blue",(.022,.11,.67),.48,.27),
"Cyan":mat("Cyan",(.025,.65,.93),.35,.24,.40),
"Violet":mat("Violet",(.61,.035,.49),.43,.29,.12),
"Teal":mat("Teal",(.025,.48,.39),.45,.26,.15),
"Orange":mat("Orange",(.95,.19,.023),.45,.27,.2),
"White":mat("White",(.83,.91,.97),.32,.23)
}
COL=None
def mesh(name, verts, faces, material, bevel=0, smooth=False):
    me=bpy.data.meshes.new(name)
    me.from_pydata(verts,[],faces); me.update()
    bm=bmesh.new(); bm.from_mesh(me)
    bmesh.ops.recalc_face_normals(bm,faces=bm.faces)
    bm.to_mesh(me);bm.free()
    obj=bpy.data.objects.new(name,me); COL.objects.link(obj); me.materials.append(M[material])
    bpy.context.view_layer.objects.active=obj
    obj.select_set(True)
    if bevel:
        mod=obj.modifiers.new("Machined edge chamfer","BEVEL")
        mod.width=bevel
        # Sub-millimetre tracks and fasteners need only a single chamfer;
        # reserve the second bevel segment for larger, visible armor.
        mod.segments=1 if bevel<=.12 or "_recessed_drive_band" in name or "_mount" in name or "_inner_carrier" in name else 2
        mod.limit_method='ANGLE';mod.angle_limit=.20
        mod.harden_normals=True
        bpy.ops.object.modifier_apply(modifier=mod.name)
    if smooth:
        for p in me.polygons:p.use_smooth=True
    norm=obj.modifiers.new("Weighted machined normals","WEIGHTED_NORMAL");norm.keep_sharp=True
    try: bpy.ops.object.modifier_apply(modifier=norm.name)
    except RuntimeError: obj.modifiers.remove(norm)
    obj.select_set(False)
    return obj

def polar(r,a,z=0):
    a=radians(a);return (r*cos(a),r*sin(a),z)
def local(a,pts):
    t=radians(a);c,s=cos(t),sin(t)
    return [(x*c-y*s,x*s+y*c) for x,y in pts]
def plate(name,pts,z0,z1,m,bevel=.20):
    n=len(pts);v=[(x,y,z) for z in (z0,z1) for x,y in pts]
    f=[tuple(reversed(range(n))),tuple(range(n,2*n))]
    f.extend((i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n))
    return mesh(name,v,f,m,bevel)
def radial_plate(name,a,pts,z0,z1,m,b=.2):
    return plate(name,local(a,pts),z0,z1,m,b)
def circle(name,r,z0,z1,m,n=48,center=(0,0),bevel=.12,phase=0):
    return plate(name,[(center[0]+r*cos(radians(phase)+2*pi*i/n),center[1]+r*sin(radians(phase)+2*pi*i/n)) for i in range(n)],z0,z1,m,bevel)
def ring(name,outer,inner,z0,z1,m,n=72,phase=0,b=.16):
    v=[polar(r,phase+360*i/n,z) for r,z in ((outer,z0),(outer,z1),(inner,z1),(inner,z0)) for i in range(n)]
    faces=[]
    for k in range(4):
        for i in range(n):
            j=(i+1)%n; faces.append((k*n+i,k*n+j,((k+1)%4)*n+j,((k+1)%4)*n+i))
    return mesh(name,v,faces,m,b)
def contour(name,sectors,profile,phase,loops,m):
    # A radial silhouette cut into a stepped machined ring. Each loop has
    # radial interpolation scale, z; inner loops are constant radii.
    angles=[]; radii=[]
    for k in range(sectors):
        for frac,r in profile:
            angles.append(phase+360*(k+frac)/sectors);radii.append(r)
    n=len(angles)
    v=[]
    for kind,param,z in loops:
        for a,r in zip(angles,radii):
            v.append(polar(r*param if kind=='outer' else param,a,z))
    f=[]
    for k in range(len(loops)):
        for i in range(n):
            j=(i+1)%n;kk=(k+1)%len(loops)
            f.append((k*n+i,k*n+j,kk*n+j,kk*n+i))
    return mesh(name,v,f,m,.12)
def line(name,a,points,width,z0,z1,m):
    # segmented rectangular tracks with closed ends, sculpted instead of decals
    pts=local(a,points)
    for i,(p,q) in enumerate(zip(pts,pts[1:])):
        dx=q[0]-p[0];dy=q[1]-p[1];l=math.hypot(dx,dy)
        if l<1e-6:continue
        nx=-dy/l*width/2;ny=dx/l*width/2
        plate(name+"_%02d"%i,[(p[0]+nx,p[1]+ny),(q[0]+nx,q[1]+ny),(q[0]-nx,q[1]-ny),(p[0]-nx,p[1]-ny)],z0,z1,m,.045)
    for i,p in enumerate(pts[1:-1]): circle(name+"_joint"+str(i),width*.47,z0,z1,m,8,p,.035)
def bolt(name,a,r,z=6.7,metal="Steel"):
    x,y,_=polar(r,a)
    circle(name+"_seat",1.28,z-.12,z+.08,"DarkSteel",12,(x,y),.06)
    circle(name+"_head",.95,z+.05,z+.52,metal,6,(x,y),.09,30)
    t=radians(a+20);c,s=cos(t),sin(t)
    pts=[(x+u*c-v*s,y+u*s+v*c) for u,v in [(-.58,-.13),(.58,-.13),(.58,.13),(-.58,.13)]]
    plate(name+"_slot",pts,z+.52,z+.565,"DarkSteel",.025)
def emblem(name,kind,accent):
    # Faceted mechanical bezels free triangle budget for actual crest relief.
    # All raised surfaces end at the existing 9 mm axial envelope.
    sides={"Ember":12,"Aegis":12,"Zephyr":16,"Nova":8,"Inferno":10}[kind]
    trim="Gold" if kind in ("Ember","Inferno") else "Steel"
    ring(name+"_hub",13.3,9.9,5.75,6.7,"DarkSteel",36,b=.23)
    ring(name+"_machined",12.5,11.1,6.65,7.45,trim,sides,b=.20)
    circle(name+"_recess",11.05,6.3,7.25,"DarkSteel",32,bevel=.17)
    circle(name+"_badge",10.55,7.15,7.55,accent,sides,bevel=.18)
    # Distinct original sculptural faceplates, not logo decals.
    if kind=="Ember":
        # Masked firebird: swept horn wings, cheek armor, split eyes and
        # pointed lower beak. The red field is deliberately visible in cuts.
        mask=[(0,10), (3.1,5.9),(9.8,8.5),(8,2.6),(10,-1),
              (5.1,-3),(3.4,-7),(0,-10),(-3.4,-7),(-5.1,-3),
              (-10,-1),(-8,2.6),(-9.8,8.5),(-3.1,5.9)]
        plate(name+"_firebird_foundry",mask,7.5,8.3,"Gold",.30)
        for side in (-1,1):
            wing=[(side*x,y) for x,y in [(2.1,5.5),(8.7,7.3),(6.6,2.6),(8.1,.1),(4.7,-1.2),(3.2,1.5)]]
            plate(name+"_swept_wing",wing,8.18,8.72,"Red",.19)
            cheek=[(side*x,y) for x,y in [(1.25,.3),(4.7,-1.8),(3.3,-5.7),(1.1,-8.0)]]
            plate(name+"_cheek_armor",cheek,8.20,8.78,"Gold",.16)
            eye=[(side*x,y) for x,y in [(1.25,2.6),(5.8,3.9),(4.6,1.5),(1.8,.95)]]
            plate(name+"_eye_socket",eye,8.64,8.85,"DarkSteel",.08)
            pupil=[(side*x,y) for x,y in [(1.9,2.45),(4.85,3.17),(4.1,2.0),(2.1,1.6)]]
            plate(name+"_eye_inlay",pupil,8.80,9,"White",.06)
        plate(name+"_cobalt_brow",[(-2.2,5.9),(0,8.8),(2.2,5.9),(0,3.4)],8.28,8.93,"Blue",.13)
        plate(name+"_keel",[(-.7,2.9),(.7,2.9),(1.4,-3.8),(0,-8.4),(-1.4,-3.8)],8.28,9,"Steel",.13)
    elif kind=="Aegis":
        circle(name+"_hex_reactor_shroud",8.7,7.52,8.12,"DarkSteel",6,bevel=.24,phase=30)
        for a in range(0,360,60):
            radial_plate(name+"_reactor_clamp",a,[(4.2,-1.6),(7.5,-3.2),(10.1,-1.4),(10.1,1.4),(7.5,3.2),(4.2,1.6)],7.6,8.55,"Steel",.20)
            radial_plate(name+"_cryo_slot",a,[(6.1,-.55),(8.8,-.55),(9.3,0),(8.8,.55),(6.1,.55),(5.6,0)],8.48,8.68,"Cyan",.08)
        plate(name+"_crystal_diamond",[(0,6),(4.4,0),(0,-6),(-4.4,0)],8.04,9,"Steel",.23)
        plate(name+"_crystal_core",[(0,4.7),(3.2,0),(0,-4.7),(-3.2,0)],8.84,9,"Cyan",.055)
        plate(name+"_core_split",[(-.27,-4.2),(.27,-4.2),(.27,4.2),(-.27,4.2)],8.97,9,"Titanium",.015)
    elif kind=="Zephyr":
        for a in (0,120,240):
            radial_plate(name+"_wave",a,[(1,-2),(6,-4),(10,-1),(8.6,3),(4,6),(-1,4),(2,1)],7.55,8.72,"Steel",.24)
            radial_plate(name+"_wave_enamel",a,[(2.4,-1.3),(6,-2.8),(8.4,-.7),(7.3,2),(3.8,4.3),(1.9,3)],8.59,9,"Violet",.14)
            radial_plate(name+"_wave_light",a,[(5,-1.7),(7.8,-.6),(6.9,.9),(4.6,2.3)],8.96,9,"Cyan",.025)
    elif kind=="Nova":
        plate(name+"_prismatic_socket",[(0,8.7),(8.7,0),(0,-8.7),(-8.7,0)],7.5,8.14,"Titanium",.26)
        for a in (45,135,225,315):
            radial_plate(name+"_prism",a,[(.8,-1.3),(5.7,-3.1),(9.7,0),(5.7,3.1),(.8,1.3)],8.05,8.78,"Steel",.22)
            radial_plate(name+"_prism_inlay",a,[(2,-.55),(5.8,-1.55),(8.4,0),(5.8,1.55),(2,.55)],8.65,9,"Violet",.10)
        plate(name+"_prism_center",[(0,3.7),(3.7,0),(0,-3.7),(-3.7,0)],8.60,9,"White",.16)
    else:
        for a in (0,72,144,216,288):
            radial_plate(name+"_sunfang",a,[(1,-1.5),(6.7,-4),(10,-2.8),(6,1),(3,3.3)],7.55,8.72,"Gold",.24)
            radial_plate(name+"_ember_vein",a,[(3,-1.2),(6.8,-2.9),(8.4,-2.5),(5.3,.2)],8.60,9,"Red",.10)
        circle(name+"_solar_core",2.7,8.35,9,"Orange",10,bevel=.18)
    for i in range(4):
        circle(name+"_hubpin",.44,7.38,7.86,"Steel",6,polar(11.65,i*90+45)[:2],.055)
# Each blade has its own silhouette, armor cutout geometry and radial rhythm.
CONFIG={
"Ember":dict(n=3,phase=0,profile=[(0,30),(.13,32),(.27,37),(.39,36.6),(.52,32),(.70,28.8),(.84,30)],
    accent="Red",edge="Gold",circuit="Blue",
    armor=[(13,-4),(19,-10),(27,-11),(34,-6),(35,0),(27,3),(25,10),(17,8)],
    inner=[(14,-3),(21,-6),(27,-5),(31,-1),(23,1),(21,6),(16,4)],
    rail=[(15,-2),(22,-4),(27,-2),(29,0)],
    spike=[(26,-10),(32,-10),(36,-5),(32,-3),(26,-5)]),
"Aegis":dict(n=6,phase=0,profile=[(0,34),(.18,37),(.36,37),(.55,35.8),(.70,33),(.86,33)],
    accent="Blue",edge="Steel",circuit="Cyan",
    armor=[(13,-3),(19,-8),(29,-8),(34,-4),(34,4),(29,8),(19,8),(13,3)],
    inner=[(15,-2),(22,-5),(30,-5),(32,0),(30,5),(22,5),(15,2)],
    rail=[(17,0),(23,-3),(28,-3),(31,0)],
    spike=[(28,-7),(34,-6),(36,-2),(35,2),(29,3)]),
"Zephyr":dict(n=4,phase=10,profile=[(0,29),(.14,32),(.32,36),(.47,37),(.63,35),(.82,30)],
    accent="Blue",edge="Violet",circuit="Cyan",
    armor=[(13,-5),(19,-10),(28,-10),(34,-5),(35,0),(31,5),(25,9),(19,7),(22,2),(15,2)],
    inner=[(14,-2),(21,-6),(28,-6),(32,-2),(29,1),(23,4),(18,3)],
    rail=[(15,-1),(21,-4),(27,-4),(30,-1),(27,2)],
    spike=[(26,-9),(32,-7),(36,-2),(33,3),(28,1)]),
"Nova":dict(n=4,phase=45,profile=[(0,29),(.16,32),(.32,37),(.48,37),(.65,32),(.82,29)],
    accent="Violet",edge="Titanium",circuit="White",
    armor=[(13,0),(19,-7),(27,-10),(34,-4),(36,0),(34,4),(27,10),(19,7)],
    inner=[(16,0),(22,-5),(29,-6),(33,0),(29,6),(22,5)],
    rail=[(17,0),(23,-2),(29,0),(23,2),(17,0)],
    spike=[(27,-7),(33,-4),(36,0),(33,4),(27,7)]),
"Inferno":dict(n=5,phase=0,profile=[(0,31),(.16,34),(.33,37),(.46,34),(.64,30),(.82,29)],
    accent="Orange",edge="Gold",circuit="Red",
    armor=[(13,-4),(18,-8),(26,-10),(34,-8),(35,-2),(29,1),(33,4),(27,7),(18,6)],
    inner=[(15,-2),(21,-6),(31,-6),(32,-3),(25,0),(28,3),(20,4)],
    rail=[(15,-1),(20,-4),(28,-4),(25,0),(29,2)],
    spike=[(26,-10),(34,-8),(36,-4),(33,-1),(28,-4)])
}
stats=[]
for kind,d in CONFIG.items():
    COL=bpy.data.collections.new("Blade_"+kind);scene.collection.children.link(COL)
    n=d["n"];ph=d["phase"]
    # stepped profile leaves a narrow recessed belt between upper and lower lips
    loops=[('inner',8.2,0),('outer',.86,0),('outer',.98,.8),('outer',1,2.1),
           ('outer',.96,3.4),('outer',.92,4.0),('outer',.96,4.7),('outer',.91,5.25),
           ('inner',8.2,5.25)]
    contour(kind+"_forged_perimeter",n,d["profile"],ph,loops,"Steel")
    contour(kind+"_recessed_drive_band",n,d["profile"],ph,
            [('inner',11,1.85),('outer',.968,1.85),('outer',.968,3.35),('inner',11,3.35)],"DarkSteel")
    ring(kind+"_mount",13.3,8.2,0,2.0,"DarkSteel",36,b=.10)
    ring(kind+"_inner_carrier",19.2,12.1,4.4,5.6,"Titanium",48,b=.15)
    contour(kind+"_armored_deck",n,d["profile"],ph,
            [('inner',12.1,5.12),('outer',.85,5.12),('outer',.83,5.78),('inner',12.1,5.78)],"DarkSteel")
    for k in range(n):
        a=ph+360*(k+.35)/n; label=kind+"_%02d"%k
        # radial cast support and chamfered overlays; armor is set back from
        # the outer contact rim, retaining the physical collision radius.
        radial_plate(label+"_support",a,d["armor"],4.1,6.1,"DarkSteel",.32)
        radial_plate(label+"_metal_shoulder",a,d["armor"],5.2,6.6,d["edge"],.35)
        radial_plate(label+"_painted_armor",a,d["inner"],6.35,7.8,d["accent"],.30)
        radial_plate(label+"_outer_fang",a,d["spike"],4.5,6.25,"Steel",.28)
        # Secondary swept metal shoulder bridges the exposed spaces between
        # the armor lobes; cut lines reveal the recessed dark deck.
        radial_plate(label+"_secondary_wing",a+180/n,
            [(14,-2),(21,-5),(27,-4),(31,1),(27,3),(22,1),(17,4)],
            5.54,6.16,"Titanium",.19)
        line(label+"_wing_inlay",a+180/n,[(17,-1),(22,-2),(26,-1),(28,1)],
             .55,6.10,6.25,d["edge"])
        # machined accent at the contact shoulder, not a floating decal.
        radial_plate(label+"_tip_inlay",a,[(27,-2.6),(33,-3.3),(34,-1),(29,.5)],6.05,6.55,d["edge"],.14)
        # Broader inset track makes the engraved channel legible at game size.
        line(label+"_engraved_channel",a,d["rail"],1.22,7.68,7.88,"DarkSteel")
        line(label+"_inset_circuit",a,d["rail"],.58,7.84,8.05,d["circuit"])
        # second, thinner dark-steel boundary panel creates contrast
        radial_plate(label+"_vent",a,[(17,3.3),(24,3.0),(26,4.5),(20,5.3)],6.48,6.92,"DarkSteel",.10)
        bolt(label+"_outerfastener",a-11,23.6,6.45)
        bolt(label+"_innerfastener",a+8,15.1,6.55,"Gold" if kind in ("Ember","Inferno") else "Titanium")
    emblem(kind,kind,d["accent"])
    # Bake authored units into meters and apply a common radial bound. The
    # profile is deliberately limited to 37 mm, not a per-blade stat change.
    objs=list(COL.objects)
    maxr=max(math.hypot(v.co.x,v.co.y) for obj in objs for v in obj.data.vertices)
    minz=min(v.co.z for obj in objs for v in obj.data.vertices)
    maxz=max(v.co.z for obj in objs for v in obj.data.vertices)
    for obj in objs:
        for v in obj.data.vertices:
            v.co.x*=.037/maxr;v.co.y*=.037/maxr;v.co.z=(v.co.z-minz)*.009/(maxz-minz)
        obj.data.update()
    bpy.ops.object.select_all(action='DESELECT')
    # One FBX mesh per material keeps runtime draw overhead bounded. Preserve
    # the named component meshes in the editable Blender source.
    grouped={}
    for obj in objs:
        key=obj.data.materials[0].name
        copy=obj.copy()
        copy.data=obj.data.copy()
        COL.objects.link(copy)
        grouped.setdefault(key,[]).append(copy)
    export_objs=[]
    for key,parts in sorted(grouped.items()):
        bpy.ops.object.select_all(action='DESELECT')
        for part in parts:part.select_set(True)
        bpy.context.view_layer.objects.active=parts[0]
        if len(parts)>1:bpy.ops.object.join()
        combined=bpy.context.view_layer.objects.active
        combined.name="Blade_"+kind+"_"+key.removeprefix("Prestige_")
        combined.data.name=combined.name
        export_objs.append(combined)
    bpy.ops.object.select_all(action='DESELECT')
    for obj in export_objs:obj.select_set(True)
    bpy.context.view_layer.objects.active=export_objs[0]
    target=OUT/("Blade_"+kind+".fbx")
    bpy.ops.export_scene.fbx(filepath=str(target),use_selection=True,object_types={'MESH'},
        axis_forward='-Z',axis_up='Y',apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',
        bake_space_transform=False,use_mesh_modifiers=True,add_leaf_bones=False,path_mode='AUTO')
    for obj in objs:obj.data.calc_loop_triangles()
    item=dict(file=target.name,objects=len(export_objs),editable_components=len(objs),triangles=sum(len(o.data.loop_triangles) for o in objs),
        materials=sorted({m.name for o in objs for m in o.data.materials}),radius_m=max(math.hypot(v.co.x,v.co.y) for o in objs for v in o.data.vertices),
        min_z_m=min(v.co.z for o in objs for v in o.data.vertices),max_z_m=max(v.co.z for o in objs for v in o.data.vertices),bytes=target.stat().st_size)
    stats.append(item);print("PRESTIGE_ART_A "+json.dumps(item),flush=True)
    bpy.ops.object.select_all(action='DESELECT')
    for obj in export_objs:bpy.data.objects.remove(obj,do_unlink=True)
    # Source collection laid out after export, so every exported pivot stays 0.
    row=0 if len(stats)<=3 else 1; col=(len(stats)-1) if row==0 else (len(stats)-4)
    pos=((col-1)*.093 if row==0 else (col-.5)*.093, .053 if row==0 else -.053,0)
    for obj in objs:obj.location=pos
    COL["Blade_ID"]=kind;COL["Export_Pivot"]="0,0,0 in FBX; source layout offsets for viewing only"
(EVIDENCE/"BladeGeometry.json").write_text(json.dumps(stats,indent=2))
# Showroom scene for actual geometry evidence. No scene objects are included
# in the prior selection-only mesh export.
COL=bpy.data.collections.new("Contact Sheet Studio");scene.collection.children.link(COL)
def studio_mat(name,rgb,metal=0,rough=.5):
    m=bpy.data.materials.new(name);m.diffuse_color=(*rgb,1);m.use_nodes=True
    p=m.node_tree.nodes.get("Principled BSDF");p.inputs["Base Color"].default_value=(*rgb,1);p.inputs["Metallic"].default_value=metal;p.inputs["Roughness"].default_value=rough
    return m
M["Studio"]=studio_mat("Studio_Background",(.013,.023,.041),.12,.6)
M["Podium"]=studio_mat("Studio_Podium",(.055,.075,.105),.55,.37)
M["Label"]=studio_mat("Studio_Label",(.75,.83,.95),.1,.4)
plate("Studio base",[(-.20,-.15),(.20,-.15),(.20,.16),(-.20,.16)],-.005,-.002,"Studio",0)
for i,kind in enumerate(CONFIG):
    row=0 if i<3 else 1;col=i if row==0 else i-3
    x=(col-1)*.093 if row==0 else (col-.5)*.093;y=.053 if row==0 else -.053
    circle("Display_"+kind,.041,-.002,0,"Podium",64,(x,y),.0005)
    curve=bpy.data.curves.new("Label_"+kind,"FONT");curve.body=kind.upper();curve.align_x="CENTER";curve.size=.0065;curve.extrude=.00002
    label=bpy.data.objects.new("Label_"+kind,curve);COL.objects.link(label);label.location=(x,y-.044,.0003);curve.materials.append(M["Label"])
def area(name,loc,power,size,color):
    data=bpy.data.lights.new(name,'AREA');data.energy=power;data.shape='DISK';data.size=size;data.color=color
    obj=bpy.data.objects.new(name,data);COL.objects.link(obj);obj.location=loc;obj.rotation_euler=(Vector((0,0,0))-obj.location).to_track_quat('-Z','Y').to_euler()
area("Key",(-.17,-.12,.27),.95,.18,(1,.94,.86))
area("Rim",(.16,.09,.22),.93,.16,(.75,.88,1))
area("Fill",(.03,-.02,.4),.48,.27,(1,1,1))
camera=bpy.data.cameras.new("ContactSheetCamera");cam=bpy.data.objects.new("ContactSheetCamera",camera);COL.objects.link(cam)
cam.location=(0,-.19,.50);cam.rotation_euler=(Vector((0,0,0))-cam.location).to_track_quat('-Z','Y').to_euler()
camera.type='ORTHO';camera.ortho_scale=.31;scene.camera=cam
scene.world=bpy.data.worlds.new("Prestige studio");scene.world.use_nodes=True
scene.world.node_tree.nodes["Background"].inputs[0].default_value=(.18,.22,.30,1)
scene.world.node_tree.nodes["Background"].inputs[1].default_value=.32
scene.render.engine='BLENDER_EEVEE'
scene.render.resolution_x=1200;scene.render.resolution_y=900;scene.render.resolution_percentage=100
scene.render.image_settings.file_format='PNG'
scene.render.filepath=str(EVIDENCE/"BladeContactSheet.png")
scene.view_settings.view_transform='AgX'
scene.view_settings.exposure=-.1
# Keep all mesh geometry editable and named. Mesh pivot can be restored from
# source layout by clearing object locations; exported FBX already centered.
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE/"PrestigeBladesA.blend"))
if "--no-render" not in sys.argv:
    bpy.ops.render.render(write_still=True)
print("PRESTIGE_ART_A COMPLETE",flush=True)
