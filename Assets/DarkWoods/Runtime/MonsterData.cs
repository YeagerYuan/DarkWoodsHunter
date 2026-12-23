using System;
using UnityEngine;
namespace DarkWoods
{
    public enum Family { [InspectorName("巡逻机器人")] 工蜂, 叹息之石, 叹息之柱, 叹息之塔, 蜂王, 射击敌人, 共享单车 }
    public enum FieldResponse { 依怪物类型, 可以位移, 固定不动 }
    public enum Shot { 直线, 空中追踪, 机械鼠, 领域, 近战 }
    [Serializable] public class AttackChoice { public float 权重=1, 冷却, 弹速倍率=1, 预警=-1; }
    [Serializable] public class Emitter { public string 名称; public Vector3 挂点; public Shot 弹种; public float 速度=6.5f, 转向=120, 间隔=.3f; public int 数量=1; public int 极性=-1; }
    [Serializable] public class Step { public string 发射器; public bool 并行; public float 延迟, 倍速=1; public int 数量; }
    [Serializable] public class Phase { public int 轮数=2; public string 阶段名="阶段一"; [Min(1)] public float 阶段生命=100; public float 预备=1.25f, 休息=1.7f, 暴露=7, 预警=2.5f; public Step[] 序列=Array.Empty<Step>(); }
    [CreateAssetMenu(menuName="极性/怪物原型")]
    public class MonsterData : ScriptableObject
    {
        public string 名称; public Family 种类; public GameObject 外观; public FieldResponse 力场位移;
        [Min(0), Tooltip("刚出生后原地僵直、不行动的时间（秒），方便玩家反应。每个怪物可单独调整。")]
        public float 出生僵直时间 = 1f;
        [Tooltip("-1 为随机/可变色；0 为固定红色单色；1 为固定蓝色单色。")]
        public int 固定极性 = -1;
        public float 装甲抵抗=1,核心伤害=65; public float 生命=120, 移速=3.5f, 弹速=12, 伤害=18, 开火间隔=2.5f, 预警=.6f, 连发间隔=.2f, 换色间隔=4;
        public int 连发=1;
        [Header("近战冲撞参数（共享单车等近战怪）")]
        [Min(.5f)] public float 近战攻击距离 = 1.75f;
        [Min(.1f)] public float 近战攻击冷却 = 1.15f;
        [Min(0f)] public float 近战击退力度 = 7.5f;
        public AttackChoice[] 弹种={new AttackChoice{权重=65},new AttackChoice{权重=25,冷却=3,弹速倍率=.62f},new AttackChoice{权重=10,冷却=4,弹速倍率=.4f}};
        public Vector3[] 核心挂点=Array.Empty<Vector3>(); public Emitter[] 发射器=Array.Empty<Emitter>(); public Phase[] 阶段=Array.Empty<Phase>();
        public Vector3Int 蜂群数量=new Vector3Int(2,3,4), 共鸣次数=new Vector3Int(1,2,3);
        public Vector3 共鸣预警=new Vector3(3.8f,3.3f,2.8f);
        public float 蜂王暴露=7, 共鸣半宽=1.05f, 共鸣速度=12.5f, 共鸣伤害=42;
    }
}
