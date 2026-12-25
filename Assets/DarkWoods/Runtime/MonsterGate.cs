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
    public class GateGroup : SpawnSettings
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
        [Tooltip("本波只生成这里列出的怪物。出生位置可重复使用。")]
        public List<GateGroup> 怪物清单 = new();
    }

    [DisallowMultipleComponent, RequireComponent(typeof(PassageDoor)), AddComponentMenu("DarkWoods/怪物门波次")]
    public partial class MonsterGate : MonoBehaviour
    {
        public GateRole 角色;
        public MonsterGate 主门;
        public bool 通关自动开门, 等待外部达成;
        public Transform 战区中心;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        [Tooltip("可选。调试时传送到此处并沿标记朝向开战。留空时在战区内寻找可站立的地面。")]
        public Transform 调试落点;
#endif
        public event Action<MonsterGate> Completed;
        public bool IsPrimary => 角色 == GateRole.主门;
        public MonsterGate Primary => IsPrimary ? this :
            主门 && 主门.IsPrimary && 主门.gameObject.scene == gameObject.scene ? 主门 : null;
        public EncounterReward Reward => IsPrimary ? GetComponent<EncounterReward>() : null;

        public WaveCondition 遭遇启动条件 = new();
        [HideInInspector] public List<EncounterSpawnPoint> 绑定的出生点 = new();
        [Tooltip("主门按这里的顺序和条件生成怪物。清空后不生成任何波次。")]
        public List<GateWave> 波次 = new();
        public GameObject 骷髅标志;
        bool cleared, externalMet;
        public bool Unlocked => IsPrimary ? cleared : Primary && 主门.cleared;
        public int WavesStarted { get; private set; }
        public int TotalWaves => IsPrimary ? 波次.Count : Primary ? 主门.TotalWaves : 0;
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
            foreach(var wave in 波次)
                foreach(var group in wave.怪物清单)
                    if(group.出生位置 && group.出生位置.gameObject.scene != gameObject.scene)
                        return "怪物出生位置必须与主门在同一场景。";
            return null;
        }

        public bool HasLegacyRoster => 绑定的出生点.Exists(p=>p && p.怪物清单.Exists(e=>e!=null && e.怪物类型));

        // 迁移只允许写入尚无配置的主门。已有怪物的波次绝不和旧点混合。
        public bool ImportLegacyRoster()
        {
            if (!IsPrimary || !HasLegacyRoster || 波次.Exists(w=>w.怪物清单.Count!=0)) return false;
            var taken = new HashSet<EncounterSpawnPoint>();
            foreach(var point in 绑定的出生点)
            {
                if (!point || !taken.Add(point)) continue;
                foreach(var entry in point.怪物清单)
                {
                    if(entry==null || !entry.怪物类型)continue;
                    int wave=Mathf.Max(1,entry.所属波次);
                    while(波次.Count<wave)波次.Add(new GateWave{名称=$"第 {波次.Count+1} 波"});
                    波次[wave-1].怪物清单.Add(entry.ToGroup(point.transform));
                }
            }
            绑定的出生点.Clear();
            return true;
        }

        void Awake()
        {
            // 两张由用户维护的教学场景保留原始序列化布局。
            if (gameObject.scene.name is "新手教程关" or "新手教程关_巨构版") ImportLegacyRoster();
        }

        void OnEnable()
        {
            if (!IsPrimary || cleared) return;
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
            if(Time.timeScale<=0)return;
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

        void BeginWave(List<GateGroup> preview = null)
        {
            int total = TotalWaves;
            if (!arena || WavesStarted >= total) return;
            nextSignaled = false;
            int waveNumber = ++WavesStarted;
            living.Clear();

            foreach (var group in preview ?? 波次[waveNumber-1].怪物清单)
            {
                if (group == null || !group.怪物) continue;
                var anchor = group.出生位置 ? group.出生位置 : transform;
                var origin = group.出生位置 ? anchor.position : transform.TransformPoint(new Vector3(0,.7f,-4));
                for(int i=0;i<group.数量;i++)
                {
                    var position=origin + anchor.rotation * (group.局部偏移 + group.每只间距*i);
                    var unit=arena.Spawn(group.怪物,position);
                    if (!unit) continue;
                    unit.transform.rotation=anchor.rotation;
                    unit.spawnSettings=group;
                    if(group.初始颜色==SpawnPolarity.红色)unit.startingColor=0;
                    if(group.初始颜色==SpawnPolarity.蓝色)unit.startingColor=1;
                    unit.health*=Mathf.Max(.01f,group.生命倍率);
                    living.Add(unit);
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
            foreach(var wave in 波次)
                foreach(var group in wave.怪物清单)
                    if(group.出生位置)Gizmos.DrawLine(transform.position + Vector3.up*1.8f,group.出生位置.position);
        }
    }
}
