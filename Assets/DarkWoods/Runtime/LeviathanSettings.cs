using UnityEngine;
namespace DarkWoods
{
    [CreateAssetMenu(menuName="极性/利维坦")]
    public sealed class LeviathanSettings : ScriptableObject
    {
        [Header("巨鲸体量 · 全阶段共用")]
        [Range(1,10)] public float 鲸体倍率=6;
        [Range(1,12)] public float 核心半径=7;
        [Min(0)] public float 核心高度=19;
        public LeviathanPhase[] 阶段={new LeviathanPhase()};
        public int Count=>阶段?.Length??0;
    }

    [System.Serializable]
    public sealed class LeviathanPhase
    {
        public string 阶段名="第一阶段";
        public Group[] 开场召唤=System.Array.Empty<Group>();
        public Vector3[] 召唤点=System.Array.Empty<Vector3>();
        [Header("生命与节奏（时间为秒，距离为米）")]
        [Min(1)] public float 核心生命=480;
        [Min(0)] public float 入场等待=3, 轮间休息=2;
        [Min(.1f)] public float 上浮时间=5, 下潜时间=4;
        [Min(24)] public float 鲸首离中线=34;
        [Min(0)] public float 核心伤害倍率=3;
        [Header("甲板水柱")]
        [Tooltip("按露天主甲板的俯视面积计算，重叠处只计一次。0 跳过水柱。极端密度会调整实际半径。")]
        [Range(0,100)] public float 水柱覆盖率=20;
        [Range(1,6)] public int 水柱波数=2;
        public bool 首圈锁定玩家=true;
        [Min(.1f)] public float 水柱预警=2, 水柱持续=.7f, 水柱半径=2.3f, 水柱高度=11;
        [Min(0)] public float 水柱伤害=24, 水柱间隔=.5f;
        [Header("海面孵化仓 · 蓝色数量不超过总数")]
        [Tooltip("末波水柱开始预警时升仓。喷发与拦截各自计时，两者都结束后才开始鲸鱼上浮。")]
        public bool 水柱与孵化仓同时出现;
        [Tooltip("米/秒。蓝白仓浮出后沿所在舷水平往返，0 为静止。")]
        [Min(0)] public float 孵化仓移动速度;
        [Range(1,80)] public int 浮标总数=16;
        [Range(0,40)] public int 蓝光数量=4;
        [Min(.1f)] public float 浮标半径=1.15f, 蓝标生命=1, 浮出时间=1, 拦截时间=6;
        [Min(0)] public float 浮标最低高度=.45f, 浮标高度=1.9f;
        [Min(18)] public float 浮标离中线=25;
        [Tooltip("存活蓝仓和误击的白仓各孵化一只，留空则不孵化。")]
        public MonsterData 孵化怪物;
        [Header("横贯甲板的激光")]
        [Range(0,23)] public float 预警线最大纵向偏移=14;
        [Min(.1f)] public float 激光宽度=3.6f;
        [Tooltip("开火前提前显示标识的秒数，和上浮同时倒计时。超过上浮时间时从水下提前预告。")]
        [Min(.1f)] public float 激光预警=4;
        [Min(.1f)] public float 激光持续=4;
        [Min(0)] public float 激光伤害=85;
        [Min(.1f)] public float 激光伤害间隔=1;
        [Header("跃起扫射")]
        public bool 跃起扫射;
        [Tooltip("每轮从一侧跃到另一侧，鲸首离中线决定起落距离。")]
        public bool 跨船跃击;
        [Tooltip("眼睛相对接光圆阵沿船长方向的距离，留出仰视瞄准角度。")]
        [Range(6,20)] public float 跨船纵向偏移=14;
        [Range(1,20)] public float 扫射半程=5;
        [Min(0)] public float 跃起高度=17;
        [Min(0)] public float 鲸体游动半程=24;
        [Min(.5f)] public float 落点半径=2.5f;
        [Header("独眼护盾")]
        public const float MaxReflectionThreshold=99;
        [Tooltip("体力百分比必须严格高于门槛，否则举蓝盾仍会受伤。上限 99% 保证满体力可以反射。")]
        [Range(0,MaxReflectionThreshold)] public float 反射体力门槛=60;
        [Min(.1f)] public float 破盾所需累计反射秒数=2.5f, 护盾半径=11, 破盾僵直=8;
        [Tooltip("只在打破护盾且核心暴露结束后生效，普通下潜始终保留破损。")]
        [Range(0,1)] public float 僵直结束重建比例=1;
    }
}
