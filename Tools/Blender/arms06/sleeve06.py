"""Rebind the fitted suit in its posed space so folds, seams and hard plates stay aligned."""
from twist06 import FORE,UPPER,read,xyz,names,conserve
import numpy as np
import bpy

def skin_matrix(w,transforms):
    return np.einsum('ij,jkl->ikl',np.column_stack(list(w.values())),np.stack([transforms[k] for k in w]),optimize=True)

def clean(w):
    # Integer bins keep adjacent panels repeatable, preserving unit sums exactly.
    a=np.column_stack(list(w.values()))
    a[a<.0011]=0
    assert np.min(a.sum(1))>.99 and max((a>0).sum(1))<=4
    q=np.rint(a/a.sum(1)[:,None]*8192).astype('i')
    q[np.arange(len(a)),q.argmax(1)]+=8192-q.sum(1)
    assert q[q>0].min()>=9
    return {k:v/8192 for k,v in zip(w,q.T) if v.any()}

def write(o,w):
    for vg in list(o.vertex_groups):
        if vg.name not in w:o.vertex_groups.remove(vg)
    for k,values in w.items():
        vg=o.vertex_groups.get(k)
        if not vg:vg=o.vertex_groups.new(name=k)
        else:vg.remove(range(len(values)))
        rows=np.flatnonzero(values)
        rows=rows[np.argsort(values[rows])]
        starts=np.flatnonzero(np.r_[True,np.diff(values[rows])!=0])
        for i,j in zip(starts,np.r_[starts[1:],len(rows)]):
            vg.add(rows[i:j].tolist(),float(values[rows[i]]),'REPLACE')

def rebind(rig,suit):
    bpy.context.view_layer.update()
    transforms={b.name:np.array(b.matrix@b.bone.matrix_local.inverted())[:3] for b in rig.pose.bones}
    fore=names('lowerarm','_r',FORE);up=names('upperarm','_r',UPPER)
    b=rig.data.bones[up[0]]
    inv=np.array(b.matrix_local.inverted())
    count=0;points=0;worst=0;usage=set()
    for o in suit.all_objects:
        if o.type!='MESH':continue
        assert o.parent==rig and o.data.users==1 and o.modifiers[0].type=='ARMATURE'
        assert not o.modifiers[0].use_deform_preserve_volume
        assert np.max(abs(np.array(o.matrix_local)-np.eye(4)))<1.e-6
        x=xyz(o);w=read(o)
        old=skin_matrix(w,transforms)/sum(w.values())[:,None,None]
        target=np.einsum('ijk,ik->ij',old[:,:,:3],x)+old[:,:,3]
        # Keep the cloth-specific wrap at the cuff. Use nearby new support bones to
        # reproduce the artwork's original average rotation, even on rigid trims.
        if any(k in w for k in fore):
            mass=sum(w[k] for k in fore if k in w)
            moment=sum(w.get(k,0)*a for k,(_,a,t) in zip(fore[1:],FORE))
            q=np.interp(moment/np.maximum(mass,1.e-12),[0,.5,.9],[0,4,7])
            conserve(w,fore,q)
        if up[0] in w:
            t=(x@inv[1,:3]+inv[1,3])/b.length
            if o.name.startswith(('扣件','扣舌','扣 ·','肩袢 · 压框','侧袢 /')) or np.ptp(t)<.055:
                t.fill(t.mean())
            q=np.interp(t,[-.1,.18,.28,.4,.5,.65,.78],[2.88,2.71,2.59,1.90,1.41,.39,0])
            conserve(w,up,q)
        w=clean(w)
        tr=skin_matrix(w,transforms)
        pos=np.linalg.solve(tr[:,:,:3],(target-tr[:,:,3])[:,:,None])[:,:,0].astype('f')
        err=np.max(np.linalg.norm(np.einsum('ijk,ik->ij',tr[:,:,:3],pos)+tr[:,:,3]-target,axis=1))
        worst=max(worst,err);assert err<1.e-6
        write(o,w)
        o.data.vertices.foreach_set('co',pos.ravel())
        o.data.update()
        points+=len(x);usage.update(w);count+=1
    print('Fitted',count,points,'bones',len(usage),'max mm',worst*1000,sorted(usage),flush=True)
    assert set(fore+up)<=usage
    bpy.context.view_layer.update()
