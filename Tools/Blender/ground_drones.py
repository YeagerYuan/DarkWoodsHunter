"""Rebuild the two ground projectiles in an empty Blender session.

blender -b --factory-startup -P Tools/Blender/ground_drones.py -- <output directory>
Dimensions in mm. +Y is towards the player before FBX conversion. Eight UV
slots are shared by both machines and both polarity variants in Unity.
"""
import bpy
import bmesh
import sys
import json
from math import cos, sin, tau, pi, radians
from mathutils import Vector as V, Matrix
from pathlib import Path

out = Path(sys.argv[sys.argv.index("--") + 1]).resolve()
out.mkdir(parents=True, exist_ok=True)
if not bpy.app.background:
    raise RuntimeError("Run in a separate background job")
bpy.ops.wm.read_factory_settings(use_empty=True)
X, Y, Z = V((1,0,0)), V((0,1,0)), V((0,0,1))
rubber, iron, nickel, brass, ivory, paint, light, glass = range(8)
parts = {}
# Preview the same two-row swatch layout as the in-game Lit material.
mat_preview = bpy.data.materials.new("Polarity")
mat_preview.use_nodes = True
tree = mat_preview.node_tree
albedo = tree.nodes.new("ShaderNodeTexImage")
albedo.interpolation = "Closest"
img = bpy.data.images.new("Enamel", width=4, height=2, alpha=True)
img.pixels = [k for rgb in [(21,23,27),(54,60,70),(163,179,190),(207,137,60),
                            (241,226,193),(216,28,18),(255,82,50),(12,18,26)]
              for k in [*(v/255 for v in rgb),1]]
img.pack()
albedo.image = img
tree.links.new(albedo.outputs["Color"],tree.nodes.get("Principled BSDF").inputs["Base Color"])


def part(name, pivot=(0,0,0)):
    global verts, faces, slots
    verts, faces, slots = [], [], []
    parts[name] = (V(pivot), verts, faces, slots)


def loft(rows, mat, closed=True):
    start, width = len(verts), len(rows[0])
    for i, row in enumerate(rows):
        verts.extend(row)
        if i == 0:
            continue
        a = start + (i-1)*width
        for j in range(width if closed else width-1):
            k = (j+1) % width
            faces.append((a+j, a+k, a+k+width, a+j+width))
            slots.append(mat[i-1] if isinstance(mat,list) else mat)
    for i in [0,len(rows)-1]:
        faces.append(tuple(start+i*width+j for j in range(width)))
        slots.append(mat[0 if i == 0 else -1] if isinstance(mat,list) else mat)


def rotate(axis):
    return Z.rotation_difference(V(axis).normalized()).to_matrix()


def lathe(center, axis, profile, mat, n=24):
    # profile is a series of (axial offset, radius) pairs
    m = rotate(axis)
    rim = [m @ V((cos(t*tau/n),sin(t*tau/n),0)) for t in range(n)]
    loft([[V(center)+m@Z*z+v*r for v in rim] for z,r in profile],mat)


def disk(center, axis, r, h, mat, n=18, bevel=1):
    b=min(bevel,r*.25,h*.32)
    lathe(center,axis,[(-h/2,r-b),(-h/2+b,r),(h/2-b,r),(h/2,r-b)],mat,n)


def rod(a,b,r,mat,n=8):
    v=V(b)-V(a)
    lathe((V(a)+V(b))/2,v,[(-v.length/2,r),(v.length/2,r)],mat,n)


def block(p,size,mat,b=1,rot=None):
    x,y,z=(v/2 for v in size)
    b=min(x*.48,y*.48,z*.55,b)
    m=rot if rot is not None else Matrix.Identity(3)
    def row(d,h):
        u,v=x-d,y-d
        return [V(p)+m@V((a,w,h)) for a,w in
                [(-u+b,-v),(u-b,-v),(u,-v+b),(u,v-b),(u-b,v),(-u+b,v),(-u,v-b),(-u,-v+b)]]
    loft([row(b*.55,-z),row(0,-z+b),row(0,z-b),row(b*.7,z)],mat)


def radial(a):
    return V((sin(a),cos(a),0))


def arc(a,b,inner,outer,z0,z1,mat,n=12,bevel=1):
    # Open sector with a chamfered top, built from closed sections.
    d=min(bevel,(outer-inner)*.38,(z1-z0)*.4)
    profile=[(inner,z0),(outer,z0),(outer,z1-d),(outer-d,z1),(inner+d,z1),(inner,z1-d)]
    loft([[radial(a+(b-a)*i/n)*r+Z*z for r,z in profile] for i in range(n+1)],mat)


def shell(profile,mat,n=20):
    # Longitudinal sections. y, half width, centre height, half height.
    def signed(x):
        return (abs(x)**.79)*(1 if x>0 else -1)
    loft([[V((w*signed(cos(t*tau/n)),y,z+h*signed(sin(t*tau/n)))) for t in range(n)]
          for y,w,z,h in profile],mat)


def wheel_pair(name,y,z,r,x,w):
    part(name,(0,y,z))
    for s in [-1,1]:
        c=V((s*x,y,z))
        normal=X*s
        disk(c,normal,r,w,rubber,20,4)
        disk(c+normal*(w*.5),normal,r*.76,5,iron,20,1.2)
        disk(c+normal*(w*.5+2.8),normal,r*.56,3,nickel,16)
        disk(c+normal*(w*.5+4),normal,r*.43,3,iron,16)
        disk(c+normal*(w*.5+6),normal,r*.21,5,brass,8)
        for t in range(5):
            a=t*tau/5
            v=V((0,cos(a),sin(a)))
            rod(c+normal*(w*.5+5.5)+v*(r*.46),c+normal*(w*.5+5.5)+v*(r*.63),r*.047,paint,5)


def mouse():
    part("Rat")
    shell([(-232,46,-25,31),(-182,106,-18,58),(-96,113,-5,73),
           (92,101,-13,55),(171,83,-19,44),(240,62,-14,41),(282,32,-18,24)],iron)
    # Two-piece arched back with a raised spine and inset vent band.
    shell([(-240,44,2,24),(-224,82,7,43),(-181,113,14,62),
           (-122,125,19,78),(-62,124,22,84),(-35,120,24,82)],paint)
    shell([(-45,116,22,80),(-22,116,24,78)],rubber)
    shell([(-27,121,24,82),(16,120,28,77),(64,113,29,66),
           (109,105,27,54),(141,88,22,46)],paint)
    for i in range(6):
        y=-171+i*21
        z=82+i*5.8-(i-3)**2*.93
        block((0,y,z),(79-i*3,12,9),rubber,2,Matrix.Rotation(.26,3,'X'))
        block((0,y+.3,z+4.6),(68-i*3,3.2,4.2),nickel,1,Matrix.Rotation(.26,3,'X'))
    block((0,21,99),(44,84,12),iron,4,Matrix.Rotation(-.105,3,'X'))
    for i in range(3):
        block((0,-4+i*19,108-i*2),(31,8,4),light,1)
    # Visor between lower jaw and sloped forehead.
    shell([(113,80,0,53),(165,96,5,60),(228,86,1,49),
           (280,59,-8,36),(318,32,-16,22)],glass)
    shell([(127,84,38,28),(180,94,43,32),(226,85,35,29),
           (278,58,16,22),(309,33,2,14)],paint)
    shell([(153,81,-33,19),(226,80,-35,23),(277,58,-33,17),(310,29,-32,9)],nickel)
    # A recessed forehead rail and three ivory chevrons on the bevel.
    slope=Matrix.Rotation(-.405,3,'X')
    block((0,254,49),(42,78,13),iron,4,slope)
    for i in range(3):
        block((0,231+14*i,66-6*i),(29-4*i,6,5),ivory,1,slope)
    block((0,276,47),(15,9,5),light,1,slope)
    for y,z,r,x in [(-106,-70,17,113),(138,-88,13,91)]:
        rod((-x,y,z),(x,y,z),r,nickel,10)
        for s in [-1,1]:
            rod((s*(x-29),y,z),(s*(x-48),y-16,-32),r*.86,iron,8)
    disk((0,319,-16),Y,24,29,iron,12,4)
    disk((0,334,-16),Y,17,9,nickel,12,2)
    disk((0,340,-16),Y,12,10,light,12)
    for s in [-1,1]:
        # Optical modules, side scoops and folded chevrons.
        n=V((.61*s,.77,.18)).normalized()
        c=V((70*s,259,4))
        disk(c,n,22,23,rubber,14,3)
        disk(c+n*12,n,17,5,brass,14)
        disk(c+n*15,n,13,6,light,14)
        block((106*s,44,-19),(17,157,36),iron,5)
        block((115*s,43,-12),(4,111,11),light,1)
        block((105*s,-111,-3),(17,145,23),nickel,4)
        for y in (-108,-76,-11,54):
            disk((s*117,y,32),X*s,5,22,brass,6)
        # Rounded dish ears, black isolation boots and glowing annular receivers.
        c=V((88*s,147,103))
        n=V((.29*s,.89,.35)).normalized()
        rod((s*63,126,38),c,23,iron,12)
        lathe(c,n,[(-23,19),(-18,38),(-10,50),(4,52),(10,48),(12,44)],
              [iron,nickel,paint,paint,nickel],24)
        disk(c+n*12,n,40,4,rubber,24)
        disk(c+n*15,n,33,4,light,24)
        disk(c+n*18,n,26,4,iron,20)
        disk(c+n*21,n,16,7,paint,16)
        disk(c+n*25,n,6,5,brass,8)
    # Armoured segmented cable.
    p=V((0,-211,-10))
    for i in range(10):
        q=V((14*sin((i+1)*.42),-237-i*26,-18-5.7*i-10*sin(i*.45)))
        n=(q-p).normalized()
        r=20-i*.9
        rod(p,q,r*.76,rubber)
        disk((p+q)/2,n,r,(q-p).length*.76,paint if i%3!=1 else iron,10,2)
        disk(p,n,r+1,4,brass if i%3==1 else nickel,10)
        p=q
    disk(p,n,12,15,iron,10)
    disk(p+10*n,n,9,9,light,10)
    wheel_pair("Drive",-106,-70,60,113,45)
    wheel_pair("Steer",138,-88,42,91,34)

def sweeper():
    part("Sweeper")
    lathe((0,0,0),Z,[(-75,152),(-68,214),(-54,233),(-32,241),
          (-17,242),(-11,241),(8,236),(12,226)], [iron,iron,rubber,nickel,rubber,iron,iron],48)
    # Isolated front bumper with light pipe, rear traction ring.
    for start,end in [(-1.2,1.2),(1.23,tau-1.23)]:
        count=24 if start<0 else 36
        arc(start,end,232,248,-39,9,paint,count,3)
        arc(start+.016,end-.016,243,250,-27,-12,rubber,count)
        arc(start+.075,end-.075,247,252,-23,-16,light,count)
    arc(-.46,.46,239,254,-33,-1,glass,15,3)
    for k in range(-2,3):
        a=k*.151
        disk(radial(a)*255-Z*16,radial(a),10 if not k else 7,4,brass if not k else iron,12)
        disk(radial(a)*258-Z*16,radial(a),7 if not k else 4,5,light,12)
    # Enamel lid with six service panels, gasket, bolts and porcelain index bars.
    disk((0,0,9),Z,231,12,nickel,48,2)
    disk((0,0,15),Z,215,6,rubber,48)
    for i in range(6):
        a=i*tau/6
        arc(a-.508,a+.508,163,231,14,26,paint,10,4)
        for j in [-1,1]:
            pos=radial(a+j*.414)*212+Z*26.6
            disk(pos,Z,6,4.2,iron,8,.5)
            disk(pos+Z*3,Z,3.5,4,brass,6,.5)
        arc(a-.28,a+.28,216,223,23,28,light,7,.5)
    disk((0,0,19),Z,159,10,brass,48)
    disk((0,0,23),Z,151,11,paint,48,3)
    # Scanner on an offset pedestal. Recess below cap exposes a 360 degree sensor.
    c=V((0,-51,29))
    for z,r,h,mat in [(0,83,9,iron),(6,71,9,nickel),(13,63,11,glass),
                      (13,66,5,light),(23,70,9,iron),(28,62,7,paint),(32,32,5,iron),(35,17,4,light)]:
        disk(c+Z*z,Z,r,h,mat,32,2)
    block((0,83,29),(107,48,7),iron,3)
    for i in [-1,0,1]:
        disk((i*32,83,34),Z,11,4,nickel if i else light,12)
        if i:
            disk((i*32,83,36),Z,7,3,rubber,12)
    for s in (-1,1):
        for t in range(5):
            a=s*(1.38+t*.102)
            block(radial(a)*183+Z*26,(10,27,5),iron,1,Matrix.Rotation(-a,3,'Z'))
        for t in range(3):
            a=s*(.09+t*.095)
            block(radial(a)*194+Z*26,(10,34,3),ivory,1,Matrix.Rotation(-a+.39,3,'Z'))
        disk((s*151,-43,-64),X*s,31,42,rubber,16,3)
        p=V((s*126,128,-76))
        disk(p+Z*14,Z,32,38,iron,12)
    for s in (-1,1):
        p=V((s*126,128,-76))
        part("BrushL" if s<0 else "BrushR",p)
        disk(p,Z,24,22,brass,14)
        for i in range(3):
            for j in range(-2,3):
                n=radial(tau*i/3+.075*j)
                tip=p+radial(tau*i/3+.103*j+.19*s)*(62-abs(j))+Z*(-15)
                rod(p+8*n,tip,3 if j else 4,iron if j%2 else nickel,5)
            rod(p,p+radial(tau*i/3+.14*s)*43-Z*8,7,paint,6)


def build(name, data, scale, bias):
    pivot, vs, fs, ids = data
    def conv(v):
        a=(v*scale+bias)*.001
        return V((a.x,-a.y,a.z))
    origin=conv(pivot) if pivot.length else V((0,0,0))
    mesh=bpy.data.meshes.new(name)
    mesh.from_pydata([conv(v)-origin for v in vs],[],fs)
    mesh.materials.append(mat_preview)
    ob=bpy.data.objects.new(name,mesh)
    ob.location=origin
    bpy.context.collection.objects.link(ob)
    # Palette UVs keep all hard-surface finishes in one draw per moving piece.
    uv=mesh.uv_layers.new(name="Palette")
    for poly,slot in zip(mesh.polygons,ids):
        # Planar mapping by dominant axis within the swatch, inset by 25%.
        omit=max(range(3),key=lambda i:abs(poly.normal[i]))
        u,v=[i for i in range(3) if i!=omit]
        for i in poly.loop_indices:
            co=mesh.vertices[mesh.loops[i].vertex_index].co
            uv.data[i].uv=((slot%4+.5+co[u]*.45)/4,(slot//4+.5+co[v]*.45)/2)
    bm=bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    bmesh.ops.triangulate(bm,faces=list(bm.faces))
    for f in bm.faces:
        f.smooth=True
    for e in bm.edges:
        e.smooth=e.calc_face_angle(0)<radians(34)
    assert all(e.is_manifold and e.is_contiguous for e in bm.edges)
    assert all(f.calc_area()>1e-12 for f in bm.faces)
    bm.to_mesh(mesh)
    bm.free()
    mesh.update()
    assert not mesh.validate()
    print(name,len(mesh.polygons),"tris",list(ob.location))
    return ob


def body(fn,size,low):
    parts.clear()
    fn()
    vs=[v for p,l,f,ids in parts.values() for v in l]
    minimum=V(min(v[i] for v in vs) for i in range(3))
    maximum=V(max(v[i] for v in vs) for i in range(3))
    scale=V(size[i]/(maximum[i]-minimum[i]) for i in range(3))
    bias=V(low)-minimum*scale
    models=[build(name,data,scale,bias) for name,data in parts.items()]
    bpy.ops.object.select_all(action='DESELECT')
    for ob in models:
        ob.select_set(True)
    bpy.context.view_layer.objects.active=models[0]
    bpy.context.view_layer.update()
    dest=out/(models[0].name+".fbx")
    result=bpy.ops.export_scene.fbx(filepath=str(dest),use_selection=True,object_types={'MESH'},
        use_mesh_modifiers=False,mesh_smooth_type='EDGE',apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_UNITS',axis_forward='-Z',axis_up='Y',
        bake_space_transform=True,bake_anim=False,add_leaf_bones=False)
    assert "FINISHED" in result
    for ob in models:
        ob.location.x+=-.35 if fn==mouse else .35


body(mouse,(290,834,280),(-145,-489,-130))
body(sweeper,(495.76,499.88,145.5),(-247.88,-247.88,-95))
bpy.context.scene.unit_settings.system='METRIC'
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(out/"GroundDrones.blend"))
print("@@JSON@@"+json.dumps({"ok":True,"output":str(out)}))
