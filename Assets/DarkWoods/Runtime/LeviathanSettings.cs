using UnityEngine;
namespace DarkWoods
{
    [CreateAssetMenu(menuName="极性/利维坦")]
    public sealed class LeviathanSettings : ScriptableObject
    {
        [Header("第一阶段 · 生命与节奏（时间为秒，距离为米）")]
        [Min(1)] public float 核心生命=480;
        [Min(0)] public float 入场等待=3, 轮间休息=2;
        [Min(.1f)] public float 上浮时间=5, 下潜时间=4;
        [Header("巨鲸体量")]
        [Tooltip("控制头舱、鳍、尾部和外圈装甲。核心与蓝盾用下面的实际半径独立控制。")]
        [Range(1,10)] public float 鲸体倍率=6;
        [Min(24)] public float 鲸首离中线=34;
        [Range(1,12)] public float 核心半径=7;
        [Min(0)] public float 核心伤害倍率=3;
        [Min(0)] public float 核心高度=19;
        [Header("甲板水柱")]
        [Range(1,60)] public int 水柱数量=15;
        [Range(1,6)] public int 水柱波数=2;
        public bool 首圈锁定玩家=true;
        [Min(.1f)] public float 水柱预警=2, 水柱持续=.7f, 水柱半径=2.3f, 水柱高度=11;
        [Min(0)] public float 水柱伤害=24, 水柱间隔=.5f;
        [Header("海面浮标 · 蓝色数量不超过总数")]
        [Range(1,80)] public int 浮标总数=16;
        [Range(0,40)] public int 蓝光数量=4;
        [Min(.1f)] public float 浮标半径=1.15f, 蓝标生命=1, 浮出时间=1, 拦截时间=6;
        [Min(0)] public float 浮标高度=2.8f;
        [Min(18)] public float 浮标离中线=25;
        [Min(0)] public float 追踪弹伤害=15, 追踪弹转速=95;
        [Min(.1f)] public float 追踪弹速度=9;
        [Header("横贯甲板的激光")]
        [Range(0,23)] public float 预警线最大纵向偏移=14;
        [Min(.1f)] public float 激光宽度=3.6f, 激光预警=4, 激光持续=4;
        [Min(0)] public float 激光伤害=85;
        [Min(.1f)] public float 激光伤害间隔=1;
        [Min(.1f)] public float 破盾所需累计反射秒数=2.5f, 护盾半径=11, 破盾僵直=8;
        [Tooltip("只在打破护盾且核心暴露结束后生效，普通下潜始终保留破损。")]
        [Range(0,1)] public float 僵直结束重建比例=1;
    }
}
