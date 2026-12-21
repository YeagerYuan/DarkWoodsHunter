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

        public bool IsAlreadySatisfied()
        {
            return 条件 switch
            {
                EncounterSignal.颜色门全开 => 颜色门 && 颜色门.HasOpened && !颜色门.限时门,
                EncounterSignal.普通门或怪物门全开 => 双扇门 && 双扇门.FullyOpen,
                EncounterSignal.进入位置区域 => 位置触发点 && 位置触发点.IsInside,
                _ => false
            };
        }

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
        [Tooltip("可选旧清单。推荐改用「绑定的出生点」并在出生点里指定所属波次。")]
        public List<GateGroup> 怪物清单 = new();
    }

    [RequireComponent(typeof(PassageDoor)), AddComponentMenu("DarkWoods/怪物门波次")]
    public class MonsterGate : MonoBehaviour
    {
        public WaveCondition 遭遇启动条件 = new();
        [Tooltip("绑定所有由本怪物门控制的怪物出生点。各出生点可为每只怪配置所属波次（1, 2, 3...）和详细倍率。")]
        public List<EncounterSpawnPoint> 绑定的出生点 = new();
        [Tooltip("按顺序配置第 1、2、3... 波的触发条件。若波次数量少于出生点最大波次，超出部分将在上波清空后自动触发。")]
        public List<GateWave> 波次 = new();
        public GameObject 骷髅标志;
        public bool Unlocked { get; private set; }
        public int WavesStarted { get; private set; }
        public int TotalWaves
        {
            get
            {
                int max = 波次.Count;
                foreach (var point in 绑定的出生点)
                    if (point) max = Mathf.Max(max, point.MaxWave);
                return max;
            }
        }
        public string Status => !started ? "战斗门已锁定" : living.Exists(Alive) ? $"清除第 {WavesStarted}/{Mathf.Max(1, TotalWaves)} 波敌人" : "等待波次触发";
        readonly List<Monster> living = new();
        Arena arena;
        bool started, initialized, nextSignaled;
        WaveCondition waiting;
        static bool Alive(Monster monster) => monster && monster.health > 0;

        void Awake()
        {
            BindSpawnPoints();
        }

        internal void BindSpawnPoints()
        {
            foreach (var point in 绑定的出生点)
                if (point) point.BindGate(this);
        }

        void OnEnable()
        {
            BindSpawnPoints();
            if (!started) 遭遇启动条件.Listen(Activate, true);
            if (waiting != null) waiting.Listen(OnNextSignal, true);
        }

        void OnDisable()
        {
            遭遇启动条件.Listen(Activate, false);
            if (waiting != null) waiting.Listen(OnNextSignal, false);
        }

        void Start() => HarbourWorld.WhenReady(InitializeGate);

        void InitializeGate()
        {
            if (!this) return;
            foreach (var a in FindObjectsByType<Arena>(FindObjectsSortMode.None))
                if (HarbourWorld.SameWorld(a.gameObject, gameObject)) { arena = a; break; }
            BindSpawnPoints();
            initialized = true;
            if (骷髅标志) 骷髅标志.SetActive(true);
            if (遭遇启动条件.条件 == EncounterSignal.自动 || 遭遇启动条件.IsAlreadySatisfied()) Activate();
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
            if (waiting != null)
            {
                waiting.Listen(OnNextSignal, true);
                if (waiting.IsAlreadySatisfied()) nextSignaled = true;
            }
        }

        public void ResetEncounter()
        {
            if (Unlocked || !started || !initialized) return;
            foreach (var m in living)
                if (m) { m.CleanupSummons(); m.health = 0; m.gameObject.SetActive(false); Destroy(m.gameObject); }
            living.Clear();
            WavesStarted = 0;
            nextSignaled = false;
            if (waiting != null) { waiting.Listen(OnNextSignal, false); waiting = null; }
            if (遭遇启动条件.条件 == EncounterSignal.自动 || 遭遇启动条件.IsAlreadySatisfied())
            {
                started = true;
                WatchNext();
                if (waiting != null && waiting.IsAlreadySatisfied()) nextSignaled = true;
            }
            else
            {
                started = false;
                遭遇启动条件.Listen(Activate, true);
            }
        }

        void OnNextSignal()
        {
            if (!initialized || !started || Unlocked) return;
            if (!living.Exists(Alive)) BeginWave();
            else nextSignaled = true;
        }

        void Update()
        {
            if (!arena || !started || Unlocked || living.Exists(Alive)) return;
            if (WavesStarted >= TotalWaves)
            {
                Unlocked = true;
                if (骷髅标志) 骷髅标志.SetActive(false);
            }
            else if (waiting == null || waiting.条件 == EncounterSignal.自动 || nextSignaled)
            {
                nextSignaled = false;
                BeginWave();
            }
        }

        void BeginWave()
        {
            int total = TotalWaves;
            if (!arena || WavesStarted >= total) return;
            nextSignaled = false;
            int waveNumber = ++WavesStarted;
            living.Clear();

            // 1. 从所有绑定的怪物出生点刷出属于本波次的怪物
            foreach (var point in 绑定的出生点)
                if (point && point.gameObject.activeInHierarchy)
                    point.SpawnWave(arena, waveNumber, living);

            // 2. 向后兼容旧的波次怪物清单
            if (waveNumber - 1 < 波次.Count)
            {
                var wave = 波次[waveNumber - 1];
                if (wave != null && wave.怪物清单 != null)
                {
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
                }
            }

            arena.wave = WavesStarted;
            Hunter.Current?.WaveChanged(WavesStarted);
            WatchNext();
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.35f, 0.15f, 0.85f);
            foreach (var point in 绑定的出生点)
                if (point) Gizmos.DrawLine(transform.position + Vector3.up * 1.8f, point.transform.position + Vector3.up * 0.25f);
        }
    }
}
