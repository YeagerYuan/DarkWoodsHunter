using System;
using System.Collections.Generic;
using UnityEngine;

namespace DarkWoods
{
    public enum EncounterSignal { 自动, 普通门或怪物门全开, 普通门或怪物门关闭, 进入位置区域, 颜色门全开 }

    [Serializable]
    public class WaveCondition
    {
        public EncounterSignal 条件;
        public PassageDoor 双扇门;
        public PlayerRegion 位置触发点;
        public ColorGate 颜色门;

        public void Listen(Action action, bool enable)
        {
            switch (条件)
            {
                case EncounterSignal.普通门或怪物门全开 when 双扇门:
                    if (enable) 双扇门.Opened += action; else 双扇门.Opened -= action; break;
                case EncounterSignal.普通门或怪物门关闭 when 双扇门:
                    if (enable) 双扇门.Closed += action; else 双扇门.Closed -= action; break;
                case EncounterSignal.进入位置区域 when 位置触发点:
                    if (enable) 位置触发点.Entered += action; else 位置触发点.Entered -= action; break;
                case EncounterSignal.颜色门全开 when 颜色门:
                    if (enable) 颜色门.FullyOpened += action; else 颜色门.FullyOpened -= action; break;
            }
        }
    }

    [Serializable]
    public class GateGroup
    {
        public MonsterData 怪物;
        [Min(1)] public int 数量 = 1;
        [Tooltip("可拖入空物体指定站位，留空时使用门前默认位置。")] public Transform 出生位置;
        public Vector3 每只间距 = new Vector3(1.3f, 0, 0);
    }

    [Serializable]
    public class GateWave
    {
        public string 名称;
        [Tooltip("上一波清空后才接受该事件。自动表示清空后立即生成。")] public WaveCondition 开始条件 = new();
        public List<GateGroup> 怪物清单 = new();
    }

    [RequireComponent(typeof(PassageDoor)), AddComponentMenu("DarkWoods/怪物门波次")]
    public class MonsterGate : MonoBehaviour
    {
        public WaveCondition 遭遇启动条件 = new();
        public List<GateWave> 波次 = new();
        public GameObject 骷髅标志;
        public bool Unlocked { get; private set; }
        public int WavesStarted { get; private set; }
        public string Status => !started ? "战斗门已锁定" : living.Exists(Alive) ? "清除本波敌人" : "等待波次触发";
        readonly List<Monster> living = new();
        Arena arena;
        bool started, initialized;
        WaveCondition waiting;
        static bool Alive(Monster monster) => monster && monster.health > 0;

        void OnEnable()
        {
            if (!started) 遭遇启动条件.Listen(Activate, true);
            if (waiting != null) waiting.Listen(OnNextSignal, true);
        }
        void OnDisable()
        {
            遭遇启动条件.Listen(Activate, false);
            if (waiting != null) waiting.Listen(OnNextSignal, false);
        }
        void Start()
        {
            foreach (var a in FindObjectsByType<Arena>(FindObjectsSortMode.None))
                if (a.gameObject.scene == gameObject.scene) { arena = a; break; }
            initialized = true;
            if (骷髅标志) 骷髅标志.SetActive(true);
            if (遭遇启动条件.条件 == EncounterSignal.自动) Activate();
        }
        public void Activate()
        {
            if (started || !isActiveAndEnabled) return;
            started = true;
            遭遇启动条件.Listen(Activate, false);
            WatchNext();
        }
        void WatchNext()
        {
            if (waiting != null) waiting.Listen(OnNextSignal, false);
            waiting = WavesStarted < 波次.Count ? 波次[WavesStarted].开始条件 : null;
            if (waiting != null) waiting.Listen(OnNextSignal, true);
        }
        void OnNextSignal()
        {
            if (initialized && started && !Unlocked && !living.Exists(Alive)) BeginWave();
        }
        void Update()
        {
            if (!arena || !started || Unlocked || living.Exists(Alive)) return;
            if (WavesStarted == 波次.Count)
            {
                Unlocked = true;
                if (骷髅标志) 骷髅标志.SetActive(false);
            }
            else if (waiting == null || waiting.条件 == EncounterSignal.自动) BeginWave();
        }
        void BeginWave()
        {
            if (!arena || WavesStarted >= 波次.Count) return;
            var wave = 波次[WavesStarted++];
            living.Clear();
            foreach (var group in wave.怪物清单)
            {
                if (group == null || !group.怪物) continue;
                var anchor = group.出生位置 ? group.出生位置 : transform;
                Vector3 origin = group.出生位置 ? anchor.position : transform.TransformPoint(new Vector3(0, .7f, -4));
                for (int i = 0; i < group.数量; i++)
                {
                    var unit = arena.Spawn(group.怪物, origin + anchor.rotation * (group.每只间距 * i));
                    if (unit) { unit.transform.rotation = anchor.rotation; living.Add(unit); }
                }
            }
            arena.wave = WavesStarted;
            Hunter.Current?.WaveChanged(WavesStarted);
            WatchNext();
        }
    }
}
