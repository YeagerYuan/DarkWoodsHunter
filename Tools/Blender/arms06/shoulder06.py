from mathutils import Vector as V, Euler, Quaternion as Q
from math import degrees as deg,radians as rad
import bpy

def update(ctrl):
    ctrl.update_tag()
    bpy.context.view_layer.update()

def angles(p):
    q=(p.bone.matrix_local.inverted()@p.parent.bone.matrix_local@p.parent.matrix.inverted()@p.matrix).to_quaternion()
    sw,tw=q.to_swing_twist('Y')
    return round(deg(sw.angle),3),round(deg(tw),3)

def position(v):
    return [round(1000*x,3) for x in v]

def info(rig):
    a,f,h=(rig.pose.bones[n+'_l'] for n in ('upperarm','lowerarm','hand'))
    return dict(shoulder=position(a.head),elbow=position(f.head),wrist=position(h.head),
        upper=angles(a),fore=angles(h),elbowFlex=round(deg(a.vector.angle(f.vector)),2),wristFlex=round(deg(f.vector.angle(h.vector)),2))

def set_arm(rig,ctrl,clav,pole):
    """Keep the hand + rifle fixed. Solve the elbow pole around the shoulder–hand axis."""
    bones=ctrl.pose.bones
    prop=bones['upper_arm_parent.L']
    assert prop['IK_Stretch']==0 and prop['IK_FK']==0 and prop['pole_vector']
    sh=bones['clavicle.L']
    m=(Euler(tuple(rad(a) for a in clav)).to_matrix()@sh.bone.matrix_local.to_3x3()).to_4x4()
    m.translation=sh.bone.head_local
    sh.matrix=m
    update(ctrl)
    base=rig.pose.bones['upperarm_l'].head.copy()
    target=bones['hand_ik.L'].head.copy()
    axis=(target-base).normalized()
    ep=bones['upper_arm_ik_target.L']
    tmp=ep.matrix.copy()
    tmp.translation=base.lerp(target,.48)+Q(axis,rad(pole))@V((-.52,-.02,-1)).normalized()*.55
    ep.matrix=tmp
    update(ctrl)
    print('Left arm',clav,pole,info(rig),flush=True)
