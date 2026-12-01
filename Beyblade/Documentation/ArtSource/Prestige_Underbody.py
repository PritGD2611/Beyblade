"""Prestige original underbody and pedestal assets. Blender 5.3:
blender -b -t 2 --python-exit-code 1 --python Documentation/ArtSource/Prestige_Underbody.py
Add -- --no-render to export and validate without the studio contact sheet.
All geometry below is authored in metres, using a millimetre authoring helper.
"""
import bpy, bmesh, math, json, sys, hashlib
from pathlib import Path
from math import sin, cos, pi
from mathutils import Vector
ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Assets/Project/Models/Prestige"
SOURCE = Path(__file__).resolve().parent
OUT.mkdir(parents=True, exist_ok=True)
TAU = 2*pi
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.unit_settings.system = 'METRIC'
scene.unit_settings.scale_length = 1
scene.name = "Prestige underbody | metre source"
# Base colors are linear; shared names match the game's Prestige material contract.
palette = {
    'Steel': ((.52,.61,.70,1), .93,.23,0),
    'DarkSteel': ((.036,.045,.061,1),.88,.31,0),
    'Gold': ((.88,.49,.12,1),.83,.24,0),
    'Titanium': ((.20,.27,.36,1),.87,.25,0),
    'Red': ((.65,.032,.043,1),.48,.25,0),
    'Blue': ((.035,.17,.66,1),.55,.27,0),
    'Cyan': ((.026,.70,.92,1),.33,.25,1.6),
    'Violet': ((.31,.075,.67,1),.53,.27,0),
    'Teal': ((.026,.48,.38,1),.55,.24,0),
    'Orange': ((.95,.24,.035,1),.51,.27,0),
    'White': ((.88,.94,1,1),.22,.23,0),
}
materials = {}
for key,(color,metal,rough,emission) in palette.items():
    m=bpy.data.materials.new("Prestige_"+key)
    m.diffuse_color=color
    m.use_nodes=True
    p=m.node_tree.nodes.get('Principled BSDF')
    p.inputs['Base Color'].default_value=color
    p.inputs['Metallic'].default_value=metal
    p.inputs['Roughness'].default_value=rough
    p.inputs['Emission Color'].default_value=color
    p.inputs['Emission Strength'].default_value=emission
    materials[key]=m

class Asset:
    def __init__(self, name):
        self.name=name
        self.vertices=[]; self.faces=[]; self.mats=[]; self.smooth=[]; self.groups={}
    def rings(self,label,rings,mat,closed=False,segments=None,smooth=False):
        start=len(self.vertices); n=len(rings[0]); count=len(rings)
        self.vertices.extend(tuple(c*.001 for c in v) for ring in rings for v in ring)
        self.groups.setdefault(label,[]).extend(range(start,len(self.vertices)))
        def face(indices,m,s):
            self.faces.append(tuple(indices)); self.mats.append(m); self.smooth.append(s)
        for j in range(count if closed else count-1):
            nxt=(j+1)%count
            for i in range(n):
                k=(i+1)%n
                face((start+j*n+i,start+j*n+k,start+nxt*n+k,start+nxt*n+i),
                     segments[j] if segments else mat,smooth)
        if not closed:
            face(tuple(start+i for i in reversed(range(n))),mat,False)
            face(tuple(start+(count-1)*n+i for i in range(n)),mat,False)
    def lathe(self,label,profile,mat,n=96,closed=False,segments=None,center=(0,0),wave=None,phase=0,smooth=True):
        rings=[]
        for j,(r,z) in enumerate(profile):
            ring=[]
            for i in range(n):
                t=TAU*i/n+phase
                rad=wave(r,z,t,j) if wave else r
                ring.append((center[0]+rad*cos(t),center[1]+rad*sin(t),z))
            rings.append(ring)
        self.rings(label,rings,mat,closed,segments,smooth)
    def annulus(self,label,r0,r1,z0,z1,mat,n=96):
        # Closed profile with small bevels along the outside and inner lip.
        b=min(.19,(r1-r0)*.24,(z1-z0)*.24)
        self.lathe(label,[(r0+b,z0),(r1-b,z0),(r1,z0+b),(r1,z1-b),(r1-b,z1),(r0+b,z1),(r0,z1-b),(r0,z0+b)],
                   mat,n=n,closed=True)
    def radial(self,label,xy,z0,z1,mat,a,bevel=.12):
        """Chamfered polygonal prism; radial coordinates x, tangential y."""
        cx=sum(x for x,y in xy)/len(xy); cy=sum(y for x,y in xy)/len(xy)
        h=(z1-z0)*.18
        rings=[]
        for z,scale in [(z0,1-bevel),(z0+h,1),(z1-h,1),(z1,1-bevel)]:
            ring=[]
            for x,y in xy:
                u=cx+(x-cx)*scale; v=cy+(y-cy)*scale
                ring.append((u*cos(a)-v*sin(a),u*sin(a)+v*cos(a),z))
            rings.append(ring)
        self.rings(label,rings,mat)
    def arc(self,label,r0,r1,z0,z1,angle,sweep,mat,n=24):
        # Rectangular beveled annular sector, no open surfaces.
        b=min(.18,(r1-r0)*.2,(z1-z0)*.25)
        profile=[(r0+b,z0),(r1-b,z0),(r1,z0+b),(r1,z1-b),
                 (r1-b,z1),(r0+b,z1),(r0,z1-b),(r0,z0+b)]
        rings=[]
        for i in range(n+1):
            a=angle+sweep*i/n
            rings.append([(r*cos(a),r*sin(a),z) for r,z in profile])
        self.rings(label,rings,mat)
    def bolt(self,label,r,theta,z,size=.95,mat='Steel'):
        c=(r*cos(theta),r*sin(theta))
        # Dark counterbore, chamfered hex head, central socket plug.
        self.lathe(label+" / seat",[(size*1.22,z-.09),(size*1.22,z+.08),(size,z+.13)],'DarkSteel',n=24,center=c)
        self.lathe(label+" / hex",[(size*.84,z+.07),(size,z+.19),(size,z+.36),(size*.80,z+.49)],mat,n=6,center=c,phase=theta,smooth=False)
        self.lathe(label+" / socket",[(size*.39,z+.485),(size*.39,z+.505)],'DarkSteel',n=6,center=c,phase=theta+pi/6,smooth=False)
    def make(self):
        me=bpy.data.meshes.new(self.name+"_Machined")
        me.from_pydata(self.vertices,[],self.faces)
        me.update()
        if me.validate(verbose=False): raise RuntimeError(self.name+" invalid data")
        used=list(dict.fromkeys(self.mats))
        for m in used: me.materials.append(materials[m])
        indices={m:i for i,m in enumerate(used)}
        for p,m,s in zip(me.polygons,self.mats,self.smooth):
            p.material_index=indices[m]; p.use_smooth=s
        bm=bmesh.new(); bm.from_mesh(me)
        bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
        bad=sum(not e.is_manifold for e in bm.edges)
        deg=sum(f.calc_area()<1e-13 for f in bm.faces)
        bm.to_mesh(me); bm.free()
        if bad or deg: raise RuntimeError(f"{self.name} bad topology: {bad} edges, {deg} faces")
        obj=bpy.data.objects.new(self.name,me)
        col=bpy.data.collections.new(self.name); scene.collection.children.link(col); col.objects.link(obj)
        for label,verts in self.groups.items():
            obj.vertex_groups.new(name=label[:63]).add(verts,1,'REPLACE')
        obj["OriginalDesign"]="Prestige modular underbody; original procedural machining"
        obj["Units"]="metres; pivot at base centre"
        return obj

def ratchet(kind):
    a=Asset("Ratchet_"+kind)
    # Separate silhouette: balanced 4-lobe, defensive 6-lobe, asymmetric 3-wing.
    lobes,accent,outer,h,mid={"Core":(4,'Blue',23.5,6.25,20.3),
                            "Anchor":(6,'Gold',24.0,7.0,21.0),
                            "Feather":(3,'Teal',23.0,5.7,19.4)}[kind]
    def wave(r,z,t,j):
        strength=max(0,min(1,(r-13)/8))
        if kind=='Feather':
            shape=(.58*cos(lobes*t-.35)+.27*cos(2*lobes*t-.65)+.15*sin(lobes*t))
            return r+strength*2.0*shape
        return r+strength*(1.0 if kind=='Core' else .85)*cos(lobes*t)
    # Integral solid core with stepped rim, bright bevel, dark seam and upper flange.
    a.lathe("Lower machined chassis",[(12,0),(17.3,0),(mid-.6,.48),(mid,1.0),(mid,1.48),
        (mid-.45,1.72),(mid-.45,2.0),(mid,2.27),(mid,2.60),(mid-.5,2.92),(16.7,3.10),(13,3.10)],
        'Steel',n=144,wave=wave,segments=['DarkSteel','Steel','Steel','Titanium','DarkSteel',
        'DarkSteel','Steel','Steel','Titanium','Steel','Steel'])
    a.lathe("Upper structural shell",[(13,2.95),(17.0,2.95),(mid-.4,3.38),(mid-.4,h-1.22),
        (mid-1.2,h-.85),(16.3,h-.55),(13,h-.55)],'Titanium',n=144,wave=wave,
        segments=['DarkSteel','Titanium','Titanium','Steel','Steel','Titanium'])
    a.annulus("Upper lock shoulder",8.0,14.0,h-.85,h-.12,'Steel')
    a.lathe("Centre lock interface",[(5.6,0),(8.6,0),(9.8,.4),(9.8,1.3),(8.4,1.7),(7.3,h-.45),
        (6.9,h-.1),(5.6,h-.1)],'DarkSteel',n=72,closed=True,
        segments=['DarkSteel','Steel','Steel','Titanium','DarkSteel','Steel','Steel','DarkSteel'])
    a.annulus("Inner accent",6.8,8.9,h-.48,h-.08,accent,n=72)
    for i in range(lobes):
        t=TAU*i/lobes
        # Distinct external impact/locking lugs: hard clamp, broad anchor, swept feather.
        if kind=="Core":
            poly=[(18.0,-4.1),(21.1,-3.5),(23.3,-1.8),(23.3,1.8),(21.0,3.5),(18.0,4.1)]
        elif kind=="Anchor":
            poly=[(18,-3.8),(22,-3.3),(23.8,-1.6),(23.8,1.6),(22,3.3),(18,3.8)]
        else:
            poly=[(17,-5.0),(20.5,-4.5),(23.0,-2.1),(22.6,1.7),(19.0,4.6),(17,3.0)]
        a.radial(f"Lug {i+1}",poly,1.25,h-.88,'Steel',t)
        a.radial(f"Lug inlay {i+1}",[(18.1,-2.3),(21.5,-1.5),(21.5,1.5),(18.1,2.3)],h-.95,h-.60,accent,t,.18)
        a.arc(f"Recessed colored grip {i+1}",mid-.7,mid+.25,2.0,2.6,t+.15,TAU/lobes-.30,accent,n=18)
        a.bolt(f"Lock fastener {i+1}",15.0,t+pi/lobes,h-.62,.83,'Gold' if kind=='Anchor' else 'Steel')
        # Small raised latch shoulders around the keyed opening.
        a.radial(f"Inner bayonet tab {i+1}",[(6.4,-1.15),(8.9,-1.15),(9.3,-.65),(9.3,.65),(8.9,1.15),(6.4,1.15)],h-.62,h,'Gold' if kind=='Anchor' else 'Titanium',t)
    # Narrow witness-ring and three fine directional marks.
    a.annulus("Witness line",10.4,10.8,h-.18,h-.025,'DarkSteel',72)
    return a.make()

def tip(kind):
    a=Asset("Tip_"+kind)
    # Functional floor-contact silhouettes: aggressive flat, broad rounded, tapered point.
    accent={"Rush":"Red","Orbit":"Violet","Glide":"Cyan"}[kind]
    profile={
      "Rush":[(3.15,0),(3.70,.18),(3.70,.60),(3.2,.91),(2.6,1.15),(2.75,2.3),(5.0,3.05),(6.3,3.85)],
      "Orbit":[(.68,0),(1.8,.13),(2.65,.5),(3.20,1.10),(3.40,1.72),(3.2,2.32),(2.68,2.8),(4.5,3.33),(6.0,3.85)],
      "Glide":[(.55,0),(.88,.15),(1.22,.58),(1.50,1.25),(2.0,2.1),(3.15,2.9),(5.1,3.5),(6.1,4.1)]
    }[kind]
    h={"Rush":9.4,"Orbit":9.8,"Glide":10.0}[kind]
    rad={"Rush":8.9,"Orbit":8.6,"Glide":8.3}[kind]
    # The floor face is a separate wear-resistant insert; dark drive body and machined shoulder.
    a.lathe("Contact insert",profile,'White' if kind=='Glide' else 'Titanium',n=72,
            segments=['White' if kind=='Glide' else 'Steel']* (len(profile)-1))
    a.lathe("Spindle shoulder",[(4.9,3.45),(6.6,3.45),(rad-.45,4.03),(rad,4.44),(rad,5.15),
        (rad-.25,5.4),(rad-.25,6.0),(rad,6.3),(rad,6.8),(rad-.5,7.15),(6.3,7.48),(5.8,7.48)],
        'Steel',segments=['DarkSteel','Steel','Steel','Steel','Titanium','DarkSteel','Steel','Steel','Steel','Titanium','Steel'])
    a.annulus("Anodized identification ring",rad-.7,rad-.05,5.42,5.96,accent,96)
    a.lathe("Upper keyed coupler",[(4.35,7.34),(5.8,7.34),(6.0,7.72),(6.0,h-.28),(5.67,h),(4.35,h)],
        'Titanium',n=72,closed=True,segments=['DarkSteel','Steel','Titanium','Steel','Steel','DarkSteel'])
    a.annulus("Coupler collar",4.35,5.15,h-.27,h-.04,'Gold' if kind=='Rush' else accent,72)
    count={"Rush":4,"Orbit":6,"Glide":3}[kind]
    for i in range(count):
        t=TAU*i/count
        # Raised chamfered keyed tabs, deliberately below upper plane.
        a.radial(f"Key lug {i+1}",[(5.1,-1.1),(7.15,-.85),(7.5,-.45),(7.5,.45),(7.15,.85),(5.1,1.1)],
            7.38,h-.35,'DarkSteel',t,.15)
        a.arc(f"Grip marker {i+1}",rad-.72,rad-.30,6.78,7.12,t-.12,.24,accent,8)
        if kind=="Rush":
            a.radial(f"Racing fin {i+1}",[(5.6,-1.25),(7.2,-1),(7.35,.40),(5.9,.9)],4.12,4.7,'Red',t)
        elif kind=="Orbit":
            a.bolt(f"Micro fastener {i+1}",6.75,t,7.0,.4,'Steel')
        else:
            a.radial(f"Spindle brace {i+1}",[(3.2,-.8),(5.45,-.72),(6.15,0),(5.2,.72),(3.2,.8)],3.1,3.85,'Steel',t)
    return a.make()

def pedestal():
    a=Asset("Showcase_Pedestal")
    a.lathe("Weighted foundation",[(48,0),(54,0),(57.4,.8),(58,1.55),(58,2.5),(57.6,3.05),
        (54.7,3.25),(53.5,4.0),(52.0,4.2),(48,4.2)],'DarkSteel',n=160,
        segments=['DarkSteel','Titanium','Steel','Steel','Titanium','DarkSteel','Titanium','Steel','DarkSteel'])
    a.lathe("Floating main body",[(48,3.5),(51.7,3.5),(54.5,4.65),(54.5,5.6),(53.4,6.0),
        (53.4,7.35),(52.9,8.05),(50.7,8.8),(48.5,9.05),(46,9.05)],'Titanium',n=160,
        segments=['DarkSteel','Steel','Steel','Titanium','DarkSteel','DarkSteel','Steel','Steel','Titanium'])
    a.annulus("Continuous light channel",53.15,53.72,6.25,7.05,'Cyan',160)
    a.lathe("Upper chamfered stage",[(43.5,8.25),(47.7,8.25),(51,9.4),(52.0,10.4),(52.0,11.5),
        (50.8,12.55),(47.0,13.5),(42.5,13.5)],'Steel',n=160,
        segments=['DarkSteel','Titanium','Steel','Steel','Titanium','Steel','DarkSteel'])
    a.lathe("Central dark display platter",[(37.4,12.8),(42.1,12.8),(43.1,13.35),(43.1,14.25),
        (42.4,14.65),(36.6,14.65),(35.9,15)],'DarkSteel',n=160,
        segments=['DarkSteel','Titanium','Titanium','Steel','DarkSteel','DarkSteel'])
    a.annulus("Outer emissive halo",43.6,45.1,13.05,13.52,'Cyan',160)
    a.annulus("Inner registration halo",28.0,28.40,14.66,14.94,'Teal',144)
    a.annulus("Fine centre witness ring",12.0,12.22,14.75,14.94,'Titanium',96)
    for i in range(8):
        t=TAU*i/8
        a.radial(f"Foundation shoulder {i+1}",[(51.0,-4.5),(55.4,-3.9),(57.1,-2.1),
            (57.1,2.1),(55.4,3.9),(51,4.5)],2.9,5.4,'Steel',t,.10)
        a.radial(f"Foundation indicator {i+1}",[(54.2,-2.0),(56.0,-1.5),(56.0,1.5),(54.2,2.0)],5.2,5.55,'Cyan',t)
        a.arc(f"Stage arc {i+1}",46.4,48.6,13.3,13.74,t+.12,TAU/8-.24,'Cyan',18)
        a.bolt(f"Stage lock {i+1}",39.3,t+pi/8,14.05,.85,'Steel')
        a.radial(f"Platter marking {i+1}",[(30.7,-.38),(33.7,-.38),(33.7,.38),(30.7,.38)],14.65,14.88,'White',t)
        for j in range(3):
            a.arc(f"Vent {i+1}.{j+1}",54.45,54.8,4.76,5.24,t+.14+j*.1,.045,'DarkSteel',4)
    return a.make()

objects=[ratchet(k) for k in ("Core","Anchor","Feather")]+[tip(k) for k in ("Rush","Orbit","Glide")]+[pedestal()]
def bounds(mesh_objects):
    points=[obj.matrix_world@v.co for obj in mesh_objects for v in obj.data.vertices]
    return {"radius":max(math.hypot(p.x,p.y) for p in points),
            "z_min":min(p.z for p in points),"z_max":max(p.z for p in points),
            "x_min":min(p.x for p in points),"x_max":max(p.x for p in points),
            "y_min":min(p.y for p in points),"y_max":max(p.y for p in points)}
def assert_dims(name,b):
    rmin,rmax,hmin,hmax=(.023,.024,.0055,.007) if name.startswith("Ratchet") else (
        (.008,.009,.009,.010) if name.startswith("Tip") else (.057,.059,.0149,.0151))
    if not (rmin-1e-7 <= b["radius"] <= rmax+1e-7 and hmin-1e-7 <= b["z_max"] <= hmax+1e-7
            and abs(b["z_min"])<1e-7): raise ValueError(f"{name}: out of requested bounds {b}")
records=[]
for obj in objects:
    bpy.context.view_layer.update()
    b=bounds([obj]); assert_dims(obj.name,b)
    bpy.ops.object.select_all(action='DESELECT')
    obj.select_set(True); bpy.context.view_layer.objects.active=obj
    target=OUT/(obj.name+".fbx")
    bpy.ops.export_scene.fbx(filepath=str(target), use_selection=True, object_types={'MESH'},
        axis_forward='-Z',axis_up='Y',global_scale=1,apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_UNITS',use_space_transform=True,add_leaf_bones=False,
        mesh_smooth_type='FACE', use_mesh_modifiers=True, bake_anim=False)
    record={"name":obj.name,"source_bounds_m":b,"vertices":len(obj.data.vertices),
        "faces":len(obj.data.polygons),"materials":[m.name for m in obj.data.materials],
        "fbx_bytes":target.stat().st_size,"sha256":hashlib.sha256(target.read_bytes()).hexdigest()}
    records.append(record); print("PRESTIGE_EXPORTED",json.dumps(record),flush=True)
# Save editable source before importing FBX copies or making the studio preview.
bpy.ops.object.select_all(action='DESELECT')
objects[0].select_set(True); bpy.context.view_layer.objects.active=objects[0]
# The coincident base pivots are intentional. Each asset has a separate collection;
# use Local View / collection isolation to inspect an individual object.
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE/"Prestige_Underbody.blend"))
# Reimport round trip and verify original coordinate dimensions and material slots.
for record in records:
    before=set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=str(OUT/(record["name"]+".fbx")))
    added=[o for o in bpy.data.objects if o not in before]
    meshes=[o for o in added if o.type=='MESH']
    bpy.context.view_layer.update()
    b=bounds(meshes); assert_dims(record["name"],b)
    for k,v in record["source_bounds_m"].items():
        if abs(v-b[k])>2e-6: raise RuntimeError(f"FBX transform drift: {record['name']} {k} {v} {b[k]}")
    slots=sorted({m.name.split('.')[0] for o in meshes for m in o.data.materials if m})
    if slots!=sorted(record["materials"]): raise RuntimeError(f"Material drift {record['name']} {slots}")
    record["reimport_bounds_m"]=b; record["reimport_materials"]=slots
    for o in added: bpy.data.objects.remove(o,do_unlink=True)
    print("PRESTIGE_REIMPORT_OK",record["name"],flush=True)
(SOURCE/"Prestige_Underbody_validation.json").write_text(json.dumps(records,indent=2),encoding="utf-8")
print("PRESTIGE_EXPORT_VALIDATED",len(records),flush=True)

if "--no-render" not in sys.argv:
    # Camera-facing layout uses individually enlarged assets for inspection; not scale comparison.
    preview=bpy.data.scenes.new("Studio contact sheet")
    preview.unit_settings.system='METRIC'
    bpy.context.window.scene=preview
    world=bpy.data.worlds.new("Studio charcoal")
    world.use_nodes=True
    world.node_tree.nodes['Background'].inputs[0].default_value=(.012,.019,.035,1)
    world.node_tree.nodes['Background'].inputs[1].default_value=.55
    preview.world=world
    camera_data=bpy.data.cameras.new("Studio ortho")
    camera=bpy.data.objects.new("Studio ortho",camera_data); preview.collection.objects.link(camera)
    camera.location=(0,-.75,1.25)
    camera.rotation_euler=(-camera.location).to_track_quat('-Z','Y').to_euler()
    camera_data.type='ORTHO'; camera_data.ortho_scale=.455; preview.camera=camera
    q=camera.rotation_euler.to_quaternion()
    right=q@Vector((1,0,0)); up=q@Vector((0,1,0)); facing=q@Vector((0,0,1))
    def position(x,y,depth=0): return right*x+up*y+facing*depth
    def area(name,loc,energy,color,size):
        d=bpy.data.lights.new(name,'AREA'); d.energy=energy; d.color=color; d.shape='DISK'; d.size=size
        o=bpy.data.objects.new(name,d); preview.collection.objects.link(o); o.location=loc
        o.rotation_euler=(-o.location).to_track_quat('-Z','Y').to_euler()
    area("Large cool key",(-.21,-.32,.50),25,(.80,.90,1),.35)
    area("Warm rim",(.28,.27,.40),32,(1,.78,.54),.26)
    area("Front fill",(.12,-.35,.16),12,(.64,.82,1),.27)
    area("Top softbox",(-.2,.15,.50),18,(.92,.96,1),.25)
    def label(name,txt,x,y,size=.006,color=(.7,.82,.96,1)):
        key="StudioText"+str(color)
        mat=bpy.data.materials.get(key)
        if not mat:
            mat=bpy.data.materials.new(key); mat.use_nodes=True
            tree=mat.node_tree; tree.nodes.clear()
            out=tree.nodes.new('ShaderNodeOutputMaterial'); emit=tree.nodes.new('ShaderNodeEmission')
            emit.inputs[0].default_value=color; emit.inputs[1].default_value=2.4
            tree.links.new(emit.outputs[0],out.inputs[0])
        d=bpy.data.curves.new(name,'FONT'); d.body=txt; d.align_x='CENTER'; d.size=size
        o=bpy.data.objects.new(name,d); preview.collection.objects.link(o)
        o.location=position(x,y,.03); o.rotation_euler=camera.rotation_euler; d.materials.append(mat)
    label("Heading","PRESTIGE   /   MODULAR HARDWARE",0,.113,.012,(.80,.91,1,1))
    label("Subtitle","ORIGINAL  •  MACHINED ALLOY  •  BLADE INTERFACE",0,.101,.0052,(.31,.56,.79,1))
    coords=[(-.16,.052),(-.055,.052),(.05,.052),(-.16,-.060),(-.055,-.060),(.05,-.060),(.157,.018)]
    for obj,(x,y),record in zip(objects,coords,records):
        copy=obj.copy(); copy.data=obj.data; preview.collection.objects.link(copy)
        # Three-quarter view; show front and contact profile of the tips.
        radius=record['source_bounds_m']['radius']; scale=(.037 if obj.name!='Showcase_Pedestal' else .047)/radius
        copy.scale=(scale,scale,scale)
        copy.location=position(x,y)-Vector((0,0,record['source_bounds_m']['z_max']*scale*.45))
        copy.rotation_euler[2]=.22 if obj.name.startswith("Ratchet") else .12
        if obj.name.startswith("Tip"): copy.rotation_euler[0]=-1.57
        caption_offset=.059 if obj.name=="Showcase_Pedestal" else .044
        label(obj.name+" label",obj.name.replace('_','  /  ').upper(),x,y-caption_offset,.0064,(.79,.9,1,1))
        dims=f"Ø {radius*2000:.1f} mm   |   H {record['source_bounds_m']['z_max']*1000:.1f} mm"
        label(obj.name+" dimensions",dims,x,y-caption_offset-.009,.0044,(.42,.65,.82,1))
    label("Note","INDIVIDUALLY ENLARGED FOR INSPECTION",0,-.123,.0046,(.38,.56,.73,1))
    preview.render.engine='CYCLES'; preview.cycles.device='CPU'; preview.cycles.samples=24
    preview.cycles.use_denoising=True
    preview.render.resolution_x=1600; preview.render.resolution_y=940; preview.render.resolution_percentage=100
    preview.render.threads_mode='FIXED'; preview.render.threads=2
    preview.render.image_settings.file_format='PNG'
    preview.view_settings.view_transform='AgX'
    preview.view_settings.exposure=-1.25
    preview.render.filepath=str(SOURCE/"Prestige_Underbody_Contact.png")
    bpy.ops.render.render(write_still=True)
    print("PRESTIGE_CONTACT_RENDERED",preview.render.filepath,flush=True)
