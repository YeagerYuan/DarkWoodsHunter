using System;
using UnityEngine;
namespace DarkWoods
{
    public enum Family { 工蜂, 叹息之石, 叹息之柱, 叹息之塔, 蜂王, 射击敌人 }
    public enum FieldResponse { 依怪物类型, 可以位移, 固定不动 }
    public enum Shot { 直线, 空中追踪, 机械鼠, 领域 }
    [Serializable] public class AttackChoice { public float 权重=1, 冷却, 弹速倍率=1, 预警=-1; }
    [Serializable] public class Emitter { public string 名称; public Vector3 挂点; public Shot 弹种; public float 速度=6.5f, 转向=120, 间隔=.3f; public int 数量=1; public int 极性=-1; }
    [Serializable] public class Step { public string 发射器; public bool 并行; public float 延迟, 倍速=1; public int 数量; }
    [Serializable] public class Phase { public int 轮数=2; public float 生命比例=1, 预备=1.25f, 休息=1.7f, 暴露=7, 预警=2.5f; public Step[] 序列=Array.Empty<Step>(); }
    [CreateAssetMenu(menuName="极性/怪物原型")]
    public class MonsterData : ScriptableObject
    {
        public string 名称; public Family 种类; public GameObject 外观; public FieldResponse 力场位移;
        public float 装甲抵抗=1,核心伤害=65; public float 生命=120, 移速=3.5f, 弹速=12, 伤害=18, 开火间隔=2.5f, 预警=.6f, 连发间隔=.2f, 换色间隔=4;
        public int 连发=1;
        public AttackChoice[] 弹种={new AttackChoice{权重=65},new AttackChoice{权重=25,冷却=3,弹速倍率=.62f},new AttackChoice{权重=10,冷却=4,弹速倍率=.4f}};
        public Vector3[] 核心挂点=Array.Empty<Vector3>(); public Emitter[] 发射器=Array.Empty<Emitter>(); public Phase[] 阶段=Array.Empty<Phase>();
        public Vector3Int 蜂群数量=new Vector3Int(2,3,4), 共鸣次数=new Vector3Int(1,2,3);
        public Vector3 共鸣预警=new Vector3(3.8f,3.3f,2.8f);
        public float 蜂王暴露=7, 共鸣半宽=1.05f, 共鸣速度=12.5f, 共鸣伤害=42;
    }
}
