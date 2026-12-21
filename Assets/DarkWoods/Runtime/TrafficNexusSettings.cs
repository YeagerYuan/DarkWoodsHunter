using System;
using UnityEngine;

namespace DarkWoods
{
    [CreateAssetMenu(menuName="DarkWoods/交通中枢怪",fileName="交通中枢怪")]
    public sealed class TrafficNexusSettings : ScriptableObject
    {
        public enum Opponent { 自行车, 重型自行车 }
        [Serializable] public sealed class Squad
        {
            public Opponent 种类;
            [Range(0,20)] public int 数量=4;
            [Min(.1f)] public float 追击米每秒=5.8f;
            [Min(1)] public float 生命=20;
            [Min(0)] public float 接触伤害=9;
            [Tooltip("车头朝本地 +Z。留空使用 B03 红车或 B04 蓝车，自定义时只取静态网格。")] public GameObject 外观;
        }
        [Serializable] public sealed class Crossing
        {
            [Min(1)] public float 绿灯秒数=12;
            [Range(0,60)] public int 两侧车辆总数=10;
            [Min(1)] public float 车速米每秒=17;
            [Range(0,1)] public float 红车概率=.5f;
            [Min(1)] public float 车身生命=80;
            [Min(0)] public float 撞击伤害=18;
            [Tooltip("车头朝 +Z，落地点为原点。留空使用 C03 红车或 C04 蓝车，自定义时只取静态网格。")]
            public GameObject[] 车型=Array.Empty<GameObject>();
        }
        [Serializable] public sealed class Phase
        {
            public string 阶段名="阶段一";
            [Min(1)] public float 阶段生命=220;
            [Min(.5f)] public float 黄灯秒数=4;
            [Tooltip("依次使用列表里的过街配置，用完循环。进入新阶段后从第一项开始。")]
            public Crossing[] 每轮车流={new()};
            public Squad[] 对面怪物=Array.Empty<Squad>();
        }
        public float 最大生命=>Remaining(0);
        public float Remaining(int first)
        {
            float sum=0;
            if(阶段!=null)for(int i=first;i<阶段.Length;i++)
                if(阶段[i]!=null)sum+=Mathf.Max(1,阶段[i].阶段生命);
            return sum;
        }
        [Min(1)] public float 首次准备秒数=5;
        [Min(0)] public float 轰炸扣血=1;
        [Header("同色车辆反弹")]
        [Min(0)] public float 格挡消耗体力=14;
        [Range(.18f,2)] public float 弹飞时间=.74f;
        [Range(5,70)] public float 反弹容许夹角=28;
        [Header("高空护罩与过载")]
        [Min(1)] public int 击破所需车辆=3;
        [Min(.5f)] public float 瘫痪秒数=10;
        [Min(10)] public float 升空高度=23;
        [Min(5)] public float 瘫痪高度=6.6f;
        [Min(1)] public float 升降速度=16;
        [Min(0)] public int 破盾补给红弹=12;
        [Min(.5f)] public float 二阶段预警=2.45f,三阶段预警=2.25f;
        [Header("越界惩罚")]
        [Range(0,6)] public float 撞飞米数=2.8f;
        [Min(.15f)] public float 追踪弹间隔=1.05f;
        [Min(1)] public float 追踪弹速度=17;
        [Min(0)] public float 追踪弹伤害=7;
        [Tooltip("只在换灯时已进入新安全区才发放，优先放入战术区。")]
        [Range(0,60)] public int 过街奖励红弹=12;
        public Phase[] 阶段={
            new(){阶段生命=1000},
            new(){阶段名="阶段二",阶段生命=600,黄灯秒数=3.5f,
                每轮车流=new[]{new Crossing{绿灯秒数=11,两侧车辆总数=14,车速米每秒=20}}},
            new(){阶段名="阶段三",阶段生命=600,黄灯秒数=3.5f,
                每轮车流=new[]{new Crossing{绿灯秒数=11,两侧车辆总数=16,车速米每秒=26}},
                对面怪物=new[]{new Squad{数量=1,追击米每秒=4.8f,接触伤害=7},
                    new Squad{种类=Opponent.重型自行车,数量=1,追击米每秒=4.1f,接触伤害=7,生命=30}}}
        };
        public int SelectPhase(float health)
        {
            int last=-1;
            if(阶段!=null)for(int i=0;i<阶段.Length;i++)
            {
                if(阶段[i]==null)continue;
                last=i;
                if(health>Remaining(i+1))return i;
            }
            return last;
        }
    }
}
