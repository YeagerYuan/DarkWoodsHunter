using System;
using System.Collections.Generic;
using UnityEngine;

namespace DarkWoods
{
    [Serializable]
    public class EncounterMonster
    {
        public MonsterData 怪物类型;
        [Tooltip("相对出生点的位置，随出生点旋转。")] public Vector3 局部偏移;
        public bool 允许移动 = true, 允许攻击 = true;
        [Min(.01f)] public float 生命倍率 = 1;
        [Min(0)] public float 移速倍率 = 1, 伤害倍率 = 1;
        [Min(.01f)] public float 弹速倍率 = 1;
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
        internal bool Waiting => isActiveAndEnabled && !HasSpawned &&
            ((生成时机 == Trigger.颜色门全开 && 颜色门) || (生成时机 == Trigger.区域验证门开启 && 区域验证门)) &&
            怪物清单.Exists(e => e != null && e.怪物类型 && e.怪物类型.外观);

        internal void Initialize(Arena owner)
        {
            arena = owner;
            if (isActiveAndEnabled) Arm();
        }

        void OnEnable() { if (arena) Arm(); }
        void OnDisable() => Unsubscribe();

        void Arm()
        {
            if (HasSpawned) return;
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

        void Spawn()
        {
            if (HasSpawned || !arena) return;
            Unsubscribe();
            foreach (var entry in 怪物清单)
            {
                if (entry == null || !entry.怪物类型) continue;
                var unit = arena.Spawn(entry.怪物类型, transform.position + transform.rotation * entry.局部偏移);
                if (!unit) continue;
                unit.transform.rotation = transform.rotation;
                unit.spawnSettings = entry;
                unit.health *= Mathf.Max(.01f, entry.生命倍率);
                HasSpawned = true;
            }
        }

        void OnDrawGizmos()
        {
            Gizmos.color = 生成时机 == Trigger.关卡开始 ? new Color(.45f,1f,.55f) : new Color(1f,.7f,.15f);
            Gizmos.DrawWireSphere(transform.position, .25f);
            foreach (var entry in 怪物清单)
            {
                if (entry == null) continue;
                var p = transform.position + transform.rotation * entry.局部偏移;
                Gizmos.DrawLine(transform.position,p);
                Gizmos.DrawWireCube(p, new Vector3(.5f,.65f,.5f));
                Gizmos.DrawRay(p,transform.forward*.9f);
            }
        }
    }
}
