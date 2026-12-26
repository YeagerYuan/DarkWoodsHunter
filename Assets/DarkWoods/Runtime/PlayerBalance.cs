using UnityEngine;

namespace DarkWoods
{
    [System.Serializable]
    public class WeaponSettings
    {
        [InspectorName("基础伤害")] public float damage = 35;
        [InspectorName("爆头倍率")] public float headshot = 2.5f;
        [InspectorName("每分钟射速")] public float rpm = 450;
        [InspectorName("全自动连发")] public bool fullAuto = false;
        [InspectorName("弹匣容量（0沿用全局）")] public int magCapacity = 0;
        [InspectorName("后坐力幅度")] public float recoil = 0.055f;
        [InspectorName("衰减起点（米）")] public float dropStart = 15;
        [InspectorName("衰减终点（米）")] public float dropEnd = 30;
        [InspectorName("远距离伤害比例")] public float minDamage = .4f;
        [InspectorName("切换时间")] public float draw = 1.2f;
        [InspectorName("战术换弹时间")] public float reload = 1.25f;
        [InspectorName("空仓换弹时间")] public float emptyReload = 1.65f;
    }
    [CreateAssetMenu(menuName="极性/玩家与战斗数值")]
    public class PlayerBalance : ScriptableObject
    {
        [Header("死亡与复活")]
        [Min(0), Tooltip("最后一击到开始淡出之间的灰白故障画面时间，单位为秒。")]
        public float 死亡故障时长=4;
        // 枚举值与背包物品编号一致，两个下拉框只列出本色可用的枪械。
        public enum RedGun
        {
            置壹算子=(int)Item.红枪, 壹之反转=(int)Item.壹之反转, 沙漠之蝎=(int)Item.沙漠之蝎红,
            远望=(int)Item.红狙, 红色步枪=(int)Item.红色步枪
        }
        public enum BlueGun
        {
            归零算子=(int)Item.蓝枪, 零之顺转=(int)Item.零之顺转, 沙漠之蝎=(int)Item.沙漠之蝎蓝,
            远望=(int)Item.蓝狙, 蓝色步枪=(int)Item.蓝色步枪
        }
        public enum StartingSlot { 红色枪械, 蓝色枪械, 刀 }
        [Header("初始装备")]
        public RedGun 默认红色枪械=RedGun.置壹算子;
        public BlueGun 默认蓝色枪械=BlueGun.归零算子;
        public StartingSlot 开局手持武器=StartingSlot.红色枪械;
        [Min(0), Tooltip("红、蓝各自携带的备用弹药数量，不含已装入弹匣的子弹。")]
        public int 每色初始备弹=24;

        [Header("战斗界面"), Min(0)] public float 敌人标签显示距离 = 18f;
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
        [Header("冲锋枪 · 沙漠之蝎")]
        public WeaponSettings 沙漠之蝎红 = new WeaponSettings
        {
            damage = 14, headshot = 2.2f, rpm = 900, fullAuto = true, magCapacity = 24, recoil = 0.026f,
            dropStart = 12, dropEnd = 26, minDamage = .45f, draw = .65f, reload = 1.05f, emptyReload = 1.35f
        };
        public WeaponSettings 沙漠之蝎蓝 = new WeaponSettings
        {
            damage = 14, headshot = 2.2f, rpm = 900, fullAuto = true, magCapacity = 24, recoil = 0.026f,
            dropStart = 12, dropEnd = 26, minDamage = .45f, draw = .65f, reload = 1.05f, emptyReload = 1.35f
        };
        [Header("步枪")]
        [Range(0,3)] public float 步枪弹道倍率=1;
        public WeaponSettings 红色步枪=Carbine(),蓝色步枪=Carbine();
        static WeaponSettings Carbine()=>new WeaponSettings
        {
            damage=23,headshot=2.2f,magCapacity=30,rpm=660,fullAuto=true,recoil=.035f,
            draw=.82f,dropStart=30,dropEnd=85,minDamage=.65f,reload=1.85f,emptyReload=2.25f
        };
        [Header("冲刺滑铲")]
        [Min(.05f)] public float 滑铲时长 = .72f;
        [Min(.1f)] public float 滑铲初速 = 9f;
        [Min(0)] public float 滑铲体力消耗 = 15f, 滑铲冷却 = .85f;
        [Header("护盾与武器")]
        public float 正面防护角度=120, 直线弹消耗=15, 追踪弹消耗=25, 破盾时长=1.5f;
        public int 弹匣容量=12;
        public WeaponSettings 远望红=Marksman(), 远望蓝=Marksman();
        static WeaponSettings Marksman() => new WeaponSettings { damage=85,headshot=3,magCapacity=5,rpm=44.44f,recoil=.14f,draw=1,dropStart=90,dropEnd=165,minDamage=.84f,reload=2.8f,emptyReload=2.8f };
        [Min(2)] public float 港区重摔高度=8;
        public WeaponSettings 红枪=new WeaponSettings(), 蓝枪=new WeaponSettings(), 刀=new WeaponSettings { damage=60,rpm=125,draw=.45f };
        [Header("急救与背包")]
        public Vector2Int 战术区=new Vector2Int(4,4), 仓储区=new Vector2Int(10,12);
        public float 治疗时间=3.5f, 治疗量=75, 打断伤害=20;
    }
}
