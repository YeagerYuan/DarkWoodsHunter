using UnityEngine;

namespace DarkWoods
{
    [System.Serializable]
    public class WeaponSettings
    {
        [InspectorName("基础伤害")] public float damage = 35;
        [InspectorName("爆头倍率")] public float headshot = 2.5f;
        [InspectorName("每分钟射速")] public float rpm = 450;
        [InspectorName("衰减起点（米）")]public float dropStart=15;
        [InspectorName("衰减终点（米）")]public float dropEnd=30;
        [InspectorName("远距离伤害比例")]public float minDamage=.4f;
        [InspectorName("切换时间")] public float draw = 1.2f;
        [InspectorName("战术换弹时间")] public float reload = 1.25f;
        [InspectorName("空仓换弹时间")] public float emptyReload = 1.65f;
    }
    [CreateAssetMenu(menuName="极性/玩家与战斗数值")]
    public class PlayerBalance : ScriptableObject
    {
        [Header("生命与移动")]
        public float 生命上限=100, 体力上限=100, 奔跑每秒消耗=12, 跳跃消耗=20, 每秒恢复=16;
        public Vector3 持枪走跑蹲=new Vector3(3.3f,6.5f,1.9f), 持刀走跑蹲=new Vector3(3.9f,6.5f,2.3f);
        public float 下蹲过渡=.3f, 切换移速=1.5f, 换弹移速=1.8f, 举盾移速系数=.48f;
        [Range(.05f,.85f)] public float 最大台阶高度 = .48f;
        [Range(5,80)] public float 最大步行坡度 = 52;
        [Min(.1f)] public float 冲刺距离 = 4.5f;
        [Min(.02f)] public float 冲刺时长 = .22f;
        [Header("质量球发射器")]
        public AttractionSettings 零之顺转 = new AttractionSettings { rpm = 100 };
        public OrbSettings 壹之反转 = new OrbSettings { rpm = 100 };
        [Header("冲刺滑铲")]
        [Min(.05f)] public float 滑铲时长 = .72f;
        [Min(.1f)] public float 滑铲初速 = 9f;
        [Min(0)] public float 滑铲体力消耗 = 15f, 滑铲冷却 = .85f;
        [Header("护盾与武器")]
        public float 正面防护角度=120, 直线弹消耗=15, 追踪弹消耗=25, 破盾时长=1.5f;
        public int 弹匣容量=12, 每色初始备弹=24;
        public WeaponSettings 红枪=new WeaponSettings(), 蓝枪=new WeaponSettings(), 刀=new WeaponSettings { damage=60,rpm=125,draw=.45f };
        [Header("急救与背包")]
        public Vector2Int 战术区=new Vector2Int(3,3), 仓储区=new Vector2Int(4,4);
        public float 治疗时间=3.5f, 治疗量=75, 打断伤害=20;
    }
}
