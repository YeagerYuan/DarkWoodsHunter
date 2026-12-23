using System;
using System.Collections.Generic;
using UnityEngine;

namespace DarkWoods
{
    public enum GateRole { 主门, 次门 }
    public enum EncounterSignal { 自动, 普通门或怪物门全开, 普通门或怪物门关闭, 进入位置区域, 颜色门全开, 外部调用 }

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

    [DisallowMultipleComponent, RequireComponent(typeof(PassageDoor)), AddComponentMenu("DarkWoods/怪物门波次")]
    public class MonsterGate : MonoBehaviour
    {
        public GateRole 角色;
        public MonsterGate 主门;
        public bool 通关自动开门, 等待外部达成;
        public Transform 战区中心;
        public event Action<MonsterGate> Completed;
        public bool IsPrimary => 角色 == GateRole.主门;
        public MonsterGate Primary => IsPrimary ? this :
            主门 && 主门.IsPrimary && 主门.gameObject.scene == gameObject.scene ? 主门 : null;
        public EncounterReward Reward => IsPrimary ? GetComponent<EncounterReward>() : null;

        public WaveCondition 遭遇启动条件 = new();
        [Tooltip("绑定所有由本怪物门控制的怪物出生点。各出生点可为每只怪配置所属波次（1, 2, 3...）和详细倍率。")]
        public List<EncounterSpawnPoint> 绑定的出生点 = new();
        [Tooltip("按顺序配置第 1、2、3... 波的触发条件。若波次数量少于出生点最大波次，超出部分将在上波清空后自动触发。")]
        public List<GateWave> 波次 = new();
        public GameObject 骷髅标志;
        bool cleared, externalMet;
        public bool Unlocked => IsPrimary ? cleared : Primary && 主门.cleared;
        public int WavesStarted { get; private set; }
        public int TotalWaves
        {
            get
            {
                if (!IsPrimary) return Primary ? 主门.TotalWaves : 0;
                int max = 波次.Count;
                foreach (var point in 绑定的出生点)
                    if (point) max = Mathf.Max(max, point.MaxWave);
                return max;
            }
        }
        public string Status => !IsPrimary ? (Primary ? 主门.Status : "请检查主门绑定") : !started ? "战斗门已锁定" : living.Exists(Alive) ? $"清除第 {WavesStarted}/{Mathf.Max(1, TotalWaves)} 波敌人" : 等待外部达成 && !externalMet && WavesStarted >= TotalWaves ? "等待训练达成" : "等待波次触发";
        readonly List<Monster> living = new();
        Arena arena;
        bool started, initialized, nextSignaled;
        WaveCondition waiting;
        static bool Alive(Monster monster) => monster && monster.health > 0;

        // 只接受直接指向同场景主门的绑定。检查链时绝不递归访问 Primary。
        public string BindingError()
        {
            if (!IsPrimary)
            {
                if (!主门) return "次门未绑定主门。";
                if (主门 == this) return "次门不能绑定自身。";
                var seen = new HashSet<MonsterGate>();
                for (var g = this; g && !g.IsPrimary; g = g.主门)
                    if (!seen.Add(g)) return "次门存在循环绑定。";
                if (!主门.IsPrimary) return "次门不能绑定另一扇次门。";
                if (!Primary) return "主次门必须位于同一场景。";
                return null;
            }
            var points = new HashSet<EncounterSpawnPoint>();
            foreach (var p in 绑定的出生点)
            {
                if (!p) return "出生点列表中有空引用。";
                if (!points.Add(p)) return $"出生点「{p.name}」重复。";
            }
            if (points.Count == 0) return null;
            foreach (var other in FindObjectsByType<MonsterGate>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (other != this && other.IsPrimary)
                    foreach (var p in other.绑定的出生点)
                        if (p && points.Contains(p)) return $"出生点「{p.name}」也绑定到主门「{other.name}」。";
            return null;
        }

        void Awake()
        {
            BindSpawnPoints();
        }

        internal void BindSpawnPoints()
        {
            // 角色切换时旧清单仍会序列化。阻止遗留点以独立出生点的方式开局刷怪。
            // 同一点已移交主门时，优先使用主门，与组件初始化顺序无关。
            foreach (var point in 绑定的出生点)
                if (point && (!point.BoundGate || (IsPrimary && !point.BoundGate.IsPrimary)))
                    point.BindGate(this);
        }

        void OnEnable()
        {
            if (!IsPrimary || cleared) return;
            BindSpawnPoints();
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
            string error = BindingError();
            if (error != null)
            {
                Debug.LogError($"{name}：{error}", this);
                enabled = false;
                return;
            }
            if (IsPrimary) HarbourWorld.WhenReady(InitializeGate);
            else if (Unlocked && !GetComponent<PassageDoor>().Opening) OpenPanel(true);
        }

        void InitializeGate()
        {
            if (!this || cleared) return;
            foreach (var a in FindObjectsByType<Arena>(FindObjectsSortMode.None))
                if (HarbourWorld.SameWorld(a.gameObject, gameObject)) { arena = a; break; }
            BindSpawnPoints();
            initialized = true;
            if (骷髅标志) 骷髅标志.SetActive(true);
            if (遭遇启动条件.条件 == EncounterSignal.自动 || 遭遇启动条件.IsAlreadySatisfied()) Activate();
        }

        public void Activate()
        {
            if (!IsPrimary || cleared || started || !isActiveAndEnabled) return;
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

        public void SetExternalConditionMet()
        {
            if (IsPrimary && started && !cleared && 等待外部达成) externalMet = true;
        }

        void StopWaves()
        {
            externalMet = false;
            foreach (var m in living)
                if (m) { m.CleanupSummons(); m.health = 0; m.gameObject.SetActive(false); Destroy(m.gameObject); }
            living.Clear();
            WavesStarted = 0;
            nextSignaled = false;
            if (waiting != null) { waiting.Listen(OnNextSignal, false); waiting = null; }
        }

        public void ResetEncounter()
        {
            if (!IsPrimary || cleared || !started) return;
            StopWaves();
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

        public void RestoreCompleted() => RestoreCompleted(null);

        public void RestoreCompleted(EncounterReward.State state)
        {
            if (!IsPrimary) return;
            if (!cleared)
            {
                cleared = true;
                遭遇启动条件.Listen(Activate, false);
                StopWaves();
                WavesStarted = TotalWaves;
                OpenGroup(true);
            }
            Reward?.Restore(state);
        }

        void OpenGroup(bool restoring)
        {
            bool auto = 通关自动开门 || restoring;
            foreach (var gate in FindObjectsByType<MonsterGate>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (gate == this || gate.Primary != this) continue;
                gate.OpenPanel(restoring);
                auto = true;
            }
            if (auto) OpenPanel(restoring);
            else if (骷髅标志) 骷髅标志.SetActive(false);
        }

        void OpenPanel(bool restoring)
        {
            if (骷髅标志) 骷髅标志.SetActive(false);
            var door = GetComponent<PassageDoor>();
            if (restoring) door.RestoreOpen();
            else door.OpenAutomatically();
        }

        void OnNextSignal()
        {
            if (!initialized || !started || Unlocked) return;
            // 保留旧门对一次性开关信号的记忆。进波始终由 Update 在清场后执行。
            nextSignaled = true;
        }

        void Update()
        {
            if (!IsPrimary || !initialized || !started || cleared || living.Exists(Alive)) return;
            if (!arena && !等待外部达成) return;
            if (WavesStarted >= TotalWaves)
            {
                if (等待外部达成 && !externalMet) return;
                cleared = true;
                OpenGroup(false);
                Reward?.TryGrant();
                Completed?.Invoke(this);
            }
            else if (waiting == null || waiting.条件 == EncounterSignal.自动 || nextSignaled || waiting.IsAlreadySatisfied())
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
            if (!IsPrimary) return;
            Gizmos.color = new Color(1f, 0.35f, 0.15f, 0.85f);
            foreach (var point in 绑定的出生点)
                if (point) Gizmos.DrawLine(transform.position + Vector3.up * 1.8f, point.transform.position + Vector3.up * 0.25f);
        }
    }
}
