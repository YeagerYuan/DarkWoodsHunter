using System;
using System.Collections.Generic;
using UnityEngine;

namespace DarkWoods
{
    public enum SpawnPolarity { 依原型或随机, 红色, 蓝色 }

    [Serializable]
    public class EncounterMonster
    {
        public MonsterData 怪物类型;
        [Min(1), Tooltip("绑定到怪物门时生效：指定该怪物在第几波次生成（从 1 开始）。")]
        public int 所属波次 = 1;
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
        public enum Trigger { 关卡开始, 颜色门全开, 区域验证门开启 }
        public Trigger 生成时机;
        public ColorGate 颜色门;
        public DevZoneGate 区域验证门;
        public List<EncounterMonster> 怪物清单 = new List<EncounterMonster> { new EncounterMonster() };
        Arena arena;
        public bool HasSpawned { get; private set; }
        public MonsterGate BoundGate { get; private set; }
        public bool ControlledByGate => BoundGate != null;

        public int MaxWave
        {
            get
            {
                int max = 0;
                foreach (var entry in 怪物清单)
                    if (entry != null && entry.怪物类型)
                        max = Mathf.Max(max, Mathf.Max(1, entry.所属波次));
                return max;
            }
        }

        internal bool Waiting => isActiveAndEnabled && !ControlledByGate && !HasSpawned &&
            ((生成时机 == Trigger.颜色门全开 && 颜色门) || (生成时机 == Trigger.区域验证门开启 && 区域验证门)) &&
            怪物清单.Exists(e => e != null && e.怪物类型 && e.怪物类型.外观);

        internal void BindGate(MonsterGate gate)
        {
            BoundGate = gate;
            Unsubscribe();
        }

        internal void Initialize(Arena owner)
        {
            arena = owner;
            if (ControlledByGate) { Unsubscribe(); return; }
            if (isActiveAndEnabled) Arm();
        }

        void OnEnable()
        {
            if (arena && !ControlledByGate) Arm();
        }
        void OnDisable() => Unsubscribe();

        void Arm()
        {
            if (ControlledByGate || HasSpawned) return;
            Unsubscribe();
            switch (生成时机)
            {
                case Trigger.颜色门全开:
                    if (!颜色门) return;
                    if (!颜色门.HasOpened) { 颜色门.Opened += Spawn; return; }
                    break;
                case Trigger.区域验证门开启:
                    if (!区域验证门) return;
                    if (!区域验证门.HasOpened) { 区域验证门.Opened += Spawn; return; }
                    break;
            }
            Spawn();
        }

        void Unsubscribe()
        {
            if (颜色门) 颜色门.Opened -= Spawn;
            if (区域验证门) 区域验证门.Opened -= Spawn;
        }

        Monster SpawnEntry(Arena owner, EncounterMonster entry)
        {
            if (entry == null || !entry.怪物类型 || !owner) return null;
            var unit = owner.Spawn(entry.怪物类型, transform.position + transform.rotation * entry.局部偏移);
            if (!unit) return null;
            unit.transform.rotation = transform.rotation;
            unit.spawnSettings = entry;
            if (entry.初始颜色 == SpawnPolarity.红色) unit.startingColor = 0;
            else if (entry.初始颜色 == SpawnPolarity.蓝色) unit.startingColor = 1;
            unit.health *= Mathf.Max(.01f, entry.生命倍率);
            return unit;
        }

        void Spawn()
        {
            if (ControlledByGate || HasSpawned || !arena) return;
            Unsubscribe();
            foreach (var entry in 怪物清单)
                if (SpawnEntry(arena, entry)) HasSpawned = true;
        }

        internal int SpawnWave(Arena owner, int waveNumber, List<Monster> sink)
        {
            if (!owner || waveNumber < 1) return 0;
            arena = owner;
            int spawned = 0;
            foreach (var entry in 怪物清单)
            {
                if (entry == null || !entry.怪物类型) continue;
                if (Mathf.Max(1, entry.所属波次) != waveNumber) continue;
                var unit = SpawnEntry(owner, entry);
                if (unit)
                {
                    sink?.Add(unit);
                    spawned++;
                    HasSpawned = true;
                }
            }
            return spawned;
        }

        void OnDrawGizmos()
        {
            Gizmos.color = 生成时机 == Trigger.关卡开始 ? new Color(.45f, 1f, .55f) : new Color(1f, .7f, .15f);
            Gizmos.DrawWireSphere(transform.position, .25f);
            foreach (var entry in 怪物清单)
            {
                if (entry == null) continue;
                int wave = Mathf.Max(1, entry.所属波次);
                Gizmos.color = wave == 1 ? new Color(.45f, 1f, .55f) :
                    wave == 2 ? new Color(1f, .72f, .15f) :
                    wave == 3 ? new Color(1f, .32f, .32f) : new Color(.45f, .72f, 1f);
                var p = transform.position + transform.rotation * entry.局部偏移;
                Gizmos.DrawLine(transform.position, p);
                Gizmos.DrawWireCube(p, new Vector3(.5f, .65f, .5f));
                Gizmos.DrawRay(p, transform.forward * .9f);
            }
        }
    }
}
