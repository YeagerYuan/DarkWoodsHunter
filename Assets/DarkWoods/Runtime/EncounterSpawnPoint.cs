using System;
using System.Collections.Generic;
using UnityEngine;

namespace DarkWoods
{
    public enum SpawnPolarity { 依原型或随机, 红色, 蓝色 }

    [Serializable]
    public class EncounterMonster : SpawnSettings
    {
        public MonsterData 怪物类型;
        public int 所属波次 = 1;
        public GateGroup ToGroup(Transform anchor) => new GateGroup {
            怪物=怪物类型, 出生位置=anchor, 初始颜色=初始颜色, 局部偏移=局部偏移,
            允许移动=允许移动, 允许攻击=允许攻击, 生命倍率=生命倍率, 移速倍率=移速倍率,
            伤害倍率=伤害倍率, 弹速倍率=弹速倍率, 出生僵直覆写=出生僵直覆写
        };
    }

    [Serializable]
    public class SpawnSettings
    {
        public SpawnPolarity 初始颜色 = SpawnPolarity.依原型或随机;
        [Tooltip("相对出生点的位置，随出生点旋转。")] public Vector3 局部偏移;
        public bool 允许移动 = true, 允许攻击 = true;
        [Min(.01f)] public float 生命倍率 = 1;
        [Min(0)] public float 移速倍率 = 1, 伤害倍率 = 1;
        [Min(.01f)] public float 弹速倍率 = 1;
        [Tooltip("小于 0 时沿用怪物原型上的出生僵直时间；大于等于 0 时覆盖（秒）。")]
        public float 出生僵直覆写 = -1f;
    }

    [AddComponentMenu("DarkWoods/怪物出生点")]
    public class EncounterSpawnPoint : MonoBehaviour
    {
        // 只供导入旧资产。场景中的出生点仅标明位置和朝向，不监听事件也不生成怪物。
        [HideInInspector] public List<EncounterMonster> 怪物清单 = new();

        void OnDrawGizmos()
        {
            Gizmos.color=new Color(.45f, 1f, .55f);
            Gizmos.DrawWireSphere(transform.position,.25f);
            Gizmos.DrawRay(transform.position,transform.forward*.9f);
        }
    }
}
