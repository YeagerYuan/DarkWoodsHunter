"""Add leaf twist bones and reweight the unmodified 05 mesh in its bind space.
Only normalized four-influence linear blend skinning is used. Keep existing rest
matrices, game paths, hidden metarig, Rigify controls and wrist support intact.
"""
import math
import bpy
import numpy as np

# Tuples are (legacy-compatible suffix, multiplier of axial angle, origin along shaft).
FORE=((3,.125,.26),(4,.25,.36),(5,.375,.43),(1,.5,.46),
      (6,19/30,.695),(7,23/30,.782),(2,.90,.83))
UPPER=((2,-.53/3,.624),(3,-1.06/3,.48),(1,-.53,.33))
EPS=.001002

def names(stem,side,items):
    return [stem+side]+[f"{stem}_twist_{k:02d}"+side for k,_,_ in items]

def expand(rig):
    before={b.name:np.array(b.matrix_local) for b in rig.data.bones}
    assert len(before)==58
    ctx=bpy.context
    if ctx.object and ctx.object.mode!='OBJECT':bpy.ops.object.mode_set(mode='OBJECT')
    bpy.ops.object.select_all(action='DESELECT')
    rig.hide_set(False);rig.select_set(True);ctx.view_layer.objects.active=rig
    bpy.ops.object.mode_set(mode='EDIT')
    eb=rig.data.edit_bones
    added=[]
    for side in ('_l','_r'):
        for stem,items,source in [('lowerarm',FORE,'hand'),('upperarm',UPPER,'upperarm')]:
            base=eb[stem+side]
            for num,gain,start in items:
                name=f'{stem}_twist_{num:02d}'+side
                if name in before:continue
                b=eb.new(name)
                b.head=base.head+base.vector*start
                b.tail=base.head+base.vector*(start+.064)
                b.parent=base;b.use_connect=False;b.use_deform=True;b.roll=base.roll
                rig.data.collections['Support.'+side[-1].upper()].assign(b)
                added.append((name,source+side,gain))
    bpy.ops.object.mode_set(mode='OBJECT')
    for name,source,gain in added:
        p=rig.pose.bones[name];p.bone.color.palette='THEME09'
        p.lock_rotation=p.lock_location=p.lock_scale=(True,True,True)
        c=p.constraints.new('TRANSFORM')
        c.name=f'Y  ×  {gain:.5g}  /  {source}'
        c.target=rig;c.subtarget=source;c.owner_space=c.target_space='LOCAL'
        c.map_from=c.map_to='ROTATION';c.from_rotation_mode='SWING_TWIST_Y'
        c.to_euler_order='XYZ';c.mix_mode_rot='REPLACE'
        for end,value in [('min',-math.pi),('max',math.pi)]:
            setattr(c,'from_'+end+'_y_rot',value)
            setattr(c,'to_'+end+'_y_rot',value*gain)
    ctx.view_layer.update()
    err=max(np.max(abs(np.array(rig.data.bones[k].matrix_local)-m)) for k,m in before.items())
    print('Rest matrix max element delta',err,'added',len(added),flush=True)
    assert err<1.e-6 and len(rig.data.bones)==72
    rig.select_set(False);rig.hide_set(True)

def read(o):
    groups=[x.name for x in o.vertex_groups]
    w=np.zeros((len(o.data.vertices),len(groups)))
    for v in o.data.vertices:
        for x in v.groups:w[v.index,x.group]=x.weight
    return {key:col for key,col in zip(groups,w.T)}

def xyz(o):
    x=np.empty((len(o.data.vertices),3),np.float32)
    o.data.vertices.foreach_get('co',x.ravel())
    return x.astype(float)

def split(q,count,boundary=False):
    """Quadratic B-spline in angle space; flatten cyclic fluctuations in radius.
    For the upper arm, keep zero compensation at the 05 shoulder and elbow endpoints.
    """
    x=np.clip(q,-.5,count+.5);j=np.floor(x+.5).astype('i');d=x-j
    out=np.zeros((len(x),count+1))
    rows=np.arange(len(x))
    for i,val in ((j-1,.5*(.5-d)**2),(j,.75-d*d),(j+1,.5*(.5+d)**2)):
        out[rows,i.clip(0,count)]+=val
    if boundary:
        for ix in (0,count):
            mask=abs(x-ix)<.5
            delta=abs(x[mask]-ix)
            out[mask]=0;out[mask,ix]=1-delta;out[mask,1 if ix==0 else ix-1]=delta
    return out

def conserve(w,keys,q):
    """Only redistribute the original weights for this shaft. Preserve joint transitions."""
    total=sum(w[k] for k in keys if k in w)
    slots=4-sum((v>0).astype(int) for k,v in w.items() if k not in keys)
    n=len(keys)-1
    new=split(q,n,keys[0].startswith("upperarm"))
    limited=(slots<3)&(total>0)
    # Reserve slots for clavicle, wrist, hand and elbow blending.
    if limited.any():
        row=np.where(limited)[0]
        x=new[row]@np.arange(n+1)
        x=np.where(slots[row]==1,np.rint(x),x)
        i=np.minimum(np.floor(x).astype('i'),n-1)
        new[row]=0;new[row,i]=1-(x-i);new[row,i+1]=x-i
    new*=total[:,None]
    bins=new.argmax(axis=1)
    new[new<EPS]=0
    new[np.arange(len(q)),bins]+=total-new.sum(axis=1)
    w.update(zip(keys,new.T))

def normalized(w):
    labels=list(w)
    v=np.stack(list(w.values()),axis=1)
    v[v<.001]=0
    assert np.max((v>0).sum(axis=1))<=4
    assert v.sum(axis=1).min()>.99
    v/=v.sum(axis=1,keepdims=True)
    return dict(zip(labels,v.T))

def reweight(rig,mesh):
    x=xyz(mesh);weights=read(mesh);w={k:v for k,v in weights.items() if k in rig.data.bones}
    assert np.allclose(sum(w.values()),1.0,atol=1e-6)
    for side in ('_l','_r'):
        up=names('upperarm',side,UPPER)
        fore=names('lowerarm',side,FORE)
        # Reserve clearance in the antecubital fold, even at the largest shape.
        # Inner crease weights become closer to symmetric through the hinge.
        u=rig.data.bones[up[0]].matrix_local.to_3x3()
        f=rig.data.bones[fore[0]]
        tangent=(u.col[1]+f.matrix_local.to_3x3().col[1]).normalized()
        y=x-np.array(f.head_local)
        axial=y@np.array(tangent)
        inside=y@np.array(u.col[2].cross(tangent).normalized())
        def smooth(t):
            x=t.clip(0,1)
            return x*x*(3-2*x)
        inner=smooth((inside-.013)/.015)
        pocket=inner*(1-smooth((abs(axial)-.009)/.012))
        delta=.052*(w[fore[0]]-w[up[0]])*pocket
        w[fore[0]]-=delta
        w[up[0]]+=delta
        # Distribute a little more of the high-flexion contact strip to the half-angle leaf.
        contact=smooth((-axial-.033)/.03)*(1-smooth((-axial-.109)/.045))*inner
        extra=.052*w[up[0]]*contact
        w['elbow_helper'+side]+=extra
        w[up[0]]-=extra
        # Keep the 05 artist's upper arm compensation profile, reduce the gaps.
        q=3*w[up[-1]]/np.maximum(w[up[0]]+w[up[-1]],1e-9)
        # Avoid reversing the compensation field at the shoulder cap.
        t=(x-np.array(rig.data.bones[up[0]].head_local))@np.array(rig.data.bones[up[0]].matrix_local.to_3x3().col[1])/rig.data.bones[up[0]].length
        blend=np.clip((.38-t)/.17,0,1)
        q+=blend*blend*(3-2*blend)*(2.88-.95*np.clip(t,0,.4)-q)
        # Keep the deep elbow contact patch out of the counter-rotation zone.
        ease=np.clip((.68-t)/.20,0,1)
        q*=ease*ease*(3-2*ease)
        # A raised shoulder needs the deltoid to travel with the humerus.
        # Ease out the clavicle at the cap, retaining the original band on the inner rim.
        ratio=np.clip((t+.07)/.34,0,1)
        ck='clavicle'+side
        transfer=.91*ratio*ratio*(3-2*ratio)*w[ck]
        w[ck]=w[ck]-transfer
        w[up[0]]=w[up[0]]+transfer
        conserve(w,up,q)
        b=rig.data.bones[fore[0]]
        inv=np.array(b.matrix_local.inverted())
        t=(x@inv[1,:3]+inv[1,3])/b.length
        # Smooth rotation per unit of rest length, ease the last ring into the wrist.
        q=np.interp(t,[.228,.274,.640,.93,.99],[-.5,0,4,7,7.5])
        conserve(w,fore,q)
    w=normalized(w)
    for k,v in w.items():
        if k in weights and np.allclose(v,weights[k],atol=2.e-7,rtol=0):continue
        vg=mesh.vertex_groups.get(k) or mesh.vertex_groups.new(name=k)
        if k in weights:vg.remove(np.flatnonzero(weights[k]).tolist())
        for i in np.flatnonzero(v):vg.add([int(i)],float(v[i]),'REPLACE')
    assert all(m.type!='ARMATURE' or (m.object==rig and not m.use_deform_preserve_volume) for m in mesh.modifiers)
    print('Arms',len(x),'groups',len(w),'max influences',max(sum((v>0).astype(int) for v in w.values())),flush=True)
    return w
