"""Derive an editable 06 master or a fitted 06 rifle review from the corresponding 05."""
import os,sys,json
from pathlib import Path
import bpy
from mathutils import Matrix as M,Vector as V,Euler
from math import radians as r,tan
sys.path.insert(0,str(Path(__file__).parent))
from twist06 import expand,reweight
from shoulder06 import info,set_arm,update
from sleeve06 import rebind
assert bpy.app.background
D=Path(os.environ['D'])
s=bpy.context.scene
rig=s.objects["Arms05"];ctrl=s.objects["Arms05_CTRL"];mesh=s.objects["Arms05_Mesh"]
rifle='SKM_Rifle' in s.objects
assert len(bpy.data.actions)==0
expand(rig)
w=reweight(rig,mesh)
update(ctrl)
rig['dwh_version']=6
rig['dwh_bake']='保留全部 72 根骨骼的层级。将扭转辅助骨随每个动作采样，腕部辅助骨也要包含位移和缩放。'
for c in s.collection.children:
    if '05 · ' in c.name:c.name=c.name.replace('05 · ','06 · ')
def replace(t,edits,new=None,filename=None):
    p=bpy.data.texts[t];txt=p.as_string()
    for old,b in edits:
        assert old in txt,old
        txt=txt.replace(old,b)
    p.clear();p.write(txt);p.cursor_set(0);p.use_module=False
    if new:p.name=new
    if filename:(D/filename).write_text(txt)
    return txt

def view(pos,rot):
    mat=Euler(tuple(r(a) for a in rot)).to_matrix()
    return [*(-(mat@V(pos))),*mat.to_euler()]
def detail(pos,tgt,width):
    F=(V(tgt)-V(pos)).normalized();X=F.cross(V((0,0,1))).normalized();Z=X.cross(F)
    R=M((X,F,Z));return [*(-(R@V(tgt))+V((0,width/(2*tan(r(56.5/2))*2700/1480),0))),*R.to_euler()]

if not rifle:
    out=D/'双臂_女性_06.blend'
    s.name='Arms 06   /   双臂工作室 · 扭转修订'
    replace('05 · 双臂面板.py',[('05 双臂工作室','06 双臂工作室'),('双臂 05','双臂 06'),('05   /   双臂工作室 · 腕肘修订','06   /   双臂工作室 · 扭转修订')],'06 · 双臂面板.py','双臂面板_06.py')
    replace('05 · 控制器默认值.py',[('05 · 双臂面板.py','06 · 双臂面板.py')])
    replace('00 · 05 使用说明',[('05      女性','06      女性'),('腕肘修订','扭转修订'),('双臂 05','双臂 06'),('05 · 双臂面板.py','06 · 双臂面板.py'),('05.command','06.command'),('58 根骨','72 根骨')],'00 · 06 使用说明')
    ctrl.hide_set(False);ctrl.select_set(True);bpy.context.view_layer.objects.active=ctrl
    bpy.ops.object.mode_set(mode='POSE')
else:
    out=D/'零号摄影棚_示例步枪_06.blend'
    t=replace('步枪试镜.py',[
      ("[('70','双臂展示'),('73','持枪近景'),('1','原始眼位'),('34','右袖检视'),","[('87','第一人称'),('73','持枪近景'),('70','双臂展示'),('1','原始眼位'),('92','左臂侧面'),('34','右袖检视'),"),
      ("view(s, '70')","view(s, '87')"),("双臂 05   /   Rigify","双臂 06   /   Rigify"),
      ("        if action=='RESET':","        if action=='BEFORE':\n            apply_grip(s,s['dwh06_previous'])\n            show_rig(context,SKIN)\n            return {'FINISHED'}\n        if action=='RESET':"),
      ("        btn(ui,'恢复初始握姿','RESET')","        row=ui.row(align=True)\n        btn(row,'05 肩肘位置','BEFORE')\n        btn(row,'恢复 06 握姿','RESET')\n        ui.label(text='72 骨 · 线性蒙皮 · 每点最多 4 骨')"),
      ("            ui.label(text=f'{name}臂    {upper:.1f}  +  {lower:.1f} mm')","            b=s.objects[GAME].pose.bones['hand_'+side]\n            q=(b.bone.matrix_local.inverted()@b.parent.bone.matrix_local@b.parent.matrix.inverted()@b.matrix).to_quaternion()\n            roll=math.degrees(q.to_swing_twist('Y')[1])\n            ui.label(text=f'{name}臂   {upper:.1f} + {lower:.1f} mm   /   扭转 {roll:+.1f}°')")],
      '步枪试镜_06.py','步枪试镜_06.py')
    ns={'__name__':'panel'};exec(compile(t,'panel','exec'),ns)
    s.name='零号摄影棚   /   02 示例步枪 × 双臂 06'
    s['内部说明']='06 线性蒙皮。N → 试镜。「05 肩肘位置」只替换姿势，始终使用 06 权重。按「恢复 06 握姿」返回。'
    s['dwh06_previous']=ns['grip_pose'](s)
    old=info(rig)
    set_arm(rig,ctrl,(-4,3,-25),-43)
    s['dwh02_static']=ns['grip_pose'](s)
    (D/'验证'/'肩肘.json').write_text(json.dumps([old,info(rig)],indent=2))
    rebind(rig,bpy.data.collections['霜线右臂'])
    fg=ns['model'](s)
    fg['dwh_pose_table']['87']=view((-.082,-.094,.179),(5,-7,7.5))
    fg['dwh_pose_table']['92']=detail((-.97,.44,.09),(-.077,.375,-.049),.704)
    ns['view'](s,'87')
    mesh.select_set(True);bpy.context.view_layer.objects.active=mesh
    s.render.filepath='//预览/自定义06.png'
    for a in bpy.context.screen.areas:
        if a.type=='VIEW_3D':
            sp=a.spaces.active;sp.show_region_ui=True
            sp.region_3d.view_camera_zoom=11
        if a.type=='TEXT_EDITOR':a.spaces.active.text=bpy.data.texts['步枪试镜_06.py']
update(ctrl)
assert not bpy.data.libraries and all(i.packed_file for i in bpy.data.images if i.type=='IMAGE')
assert not out.exists(),str(out)
bpy.context.preferences.filepaths.save_version=0
bpy.context.preferences.filepaths.file_preview_type='NONE'
bpy.ops.wm.save_as_mainfile(filepath=str(out),compress=True)
