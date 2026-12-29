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
        [Tooltip("可拖入空物体指定站位，留空时使用门前默认位置。同波次同一点位多个可移动怪会自动依次生成并让位。")] public Transform 出生位置;
        [Tooltip("可移动怪同点多只时会依次生成并自动让位；仅当固定不动怪同组多只时按此间距错开。")] public Vector3 每只间距 = new Vector3(1.3f, 0, 0);
    }

    [Serializable]
    public class GateWave
    {
        public string 名称;
        [Min(0), Tooltip("上一波清空后、下一波生成前的休息时间。首波忽略，0 表示立即衔接。")]
        public float 整备秒数;
        [Tooltip("上一波清空后才接受该事件。自动表示整备结束后出怪。")] public WaveCondition 开始条件 = new();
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
        [Tooltip("可选。调试时传送到此处并沿标记朝向开战。留空时在战区内寻找可站立的地面。")]
        public Transform 调试落点;
        public event Action<MonsterGate> Completed;
        public bool IsPrimary => 角色 == GateRole.主门;
        public MonsterGate Primary => IsPrimary ? this :
            主门 && 主门.IsPrimary && 主门.gameObject.scene == gameObject.scene ? 主门 : null;
        public EncounterReward Reward => IsPrimary ? GetComponent<EncounterReward>() : null;

        public WaveCondition 遭遇启动条件 = new();
        [HideInInspector] public List<EncounterSpawnPoint> 绑定的出生点 = new();
        [Min(.5f), Tooltip("同一波次同一点位依次出怪时，前一只离开出生点至少该距离（米）后再生成下一只，避免模型重叠。")]
        public float 同点让位距离 = 2.0f;
        [Min(.5f), Tooltip("前一只被地形或玩家挡住无法移开时的最长等待秒数，超时后在附近无重叠空位生成下一只。")]
        public float 同点最长等待 = 3.0f;
        [Tooltip("主门按这里的顺序和条件生成怪物。清空后不生成任何波次。")]
        public List<GateWave> 波次 = new();
        public GameObject 骷髅标志;
        bool cleared, externalMet;
        internal bool EncounterActive => isActiveAndEnabled && IsPrimary && started && !cleared;
        internal HypnosPort.Room PortRoom { get; set; }
        public bool Unlocked => IsPrimary ? cleared : Primary && 主门.cleared;
        public int WavesStarted { get; private set; }
        public int TotalWaves => IsPrimary ? 波次.Count : Primary ? 主门.TotalWaves : 0;
        public bool HasPendingSpawns => spawnQueues.Exists(q => q.pending.Count > 0);
        public int PendingSpawnCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < spawnQueues.Count; i++) count += spawnQueues[i].pending.Count;
                return count;
            }
        }
        public string Status => !IsPrimary ? (Primary ? 主门.Status : "请检查主门绑定") : !started ? "战斗门已锁定" : (living.Exists(Alive) || HasPendingSpawns) ? $"清除第 {WavesStarted}/{Mathf.Max(1, TotalWaves)} 波敌人" : 等待外部达成 && !externalMet && WavesStarted >= TotalWaves ? "等待训练达成" : "等待波次触发";
        readonly List<Monster> living = new();
        readonly List<SpawnQueue> spawnQueues = new();
        Arena arena;
        bool started, initialized, nextSignaled;
        float readyAt;
        internal bool Resting => readyAt > Time.time;
        WaveCondition waiting;
        static bool Alive(Monster monster) => monster && monster.health > 0;

        sealed class SpawnEntry
        {
            public GateGroup group;
            public Quaternion rotation;
            public Vector3 position;
        }

        sealed class SpawnQueue
        {
            public Vector3 origin;
            public Quaternion rotation;
            public readonly Queue<SpawnEntry> pending = new();
            public Monster lastSpawned;
            public MonsterData lastData;
            public Vector3 lastSpawnPos;
            public float waitElapsed;
            public int spawnedCount;
        }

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
                    var group = entry.ToGroup(point.transform);
                    // 锁定的巨构序章里一名静止守卫嵌在顶板内，正下方是立柱。
                    // 仅在运行时兼容这一个原始站位，保留关卡编辑器后续调整。
                    if (Application.isPlaying && gameObject.scene.name == "新手教程关_巨构版" &&
                        !group.允许移动 && group.局部偏移 == Vector3.zero &&
                        (point.transform.position - new Vector3(42.024f, 13.624f, 118.866f)).sqrMagnitude < .0001f)
                    {
                        var clear = new Vector3(40.1f, 6.067f, 120.8f);
                        group.局部偏移 = Quaternion.Inverse(point.transform.rotation) * (clear - point.transform.position);
                    }
                    波次[wave-1].怪物清单.Add(group);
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
            if (Hunter.Current && Hunter.Current.Prologue) Hunter.Current.encounterBoundary?.RegisterTutorialGate(this);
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
            readyAt = 0;
            spawnQueues.Clear();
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

        internal void OpenSubmittedGroup()
        {
            if (IsPrimary && Unlocked) OpenGroup(false);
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
            if (!IsPrimary || !initialized || !started || cleared) return;
            if (PortRoom?.Away == true && (HasPendingSpawns || WavesStarted < TotalWaves))
            {
                // 保留同点出兵队列和剩余整备时间。末波已清空仍可正常结算。
                if (readyAt > 0) readyAt += Time.deltaTime;
                return;
            }
            TickSpawnQueues();
            if (living.Exists(Alive) || HasPendingSpawns) return;
            if (!arena && !等待外部达成) return;
            if (WavesStarted > 0 && WavesStarted < TotalWaves && 波次[WavesStarted].整备秒数 > 0)
            {
                if (readyAt == 0) readyAt = Time.time + 波次[WavesStarted].整备秒数;
                if (Resting) return;
            }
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

        static bool CanStepAside(GateGroup group)
        {
            if (group == null || !group.怪物) return false;
            if (!group.允许移动 || group.移速倍率 <= .01f || group.怪物.移速 <= .01f) return false;
            if (group.怪物.name.Contains("Dummy")) return false;
            return group.怪物.种类 is Family.工蜂 or Family.射击敌人 or Family.共享单车;
        }

        static float BodyRadius(MonsterData data)
        {
            if (!data) return .58f;
            return data.种类 switch
            {
                Family.共享单车 => .95f,
                Family.叹息之柱 or Family.叹息之塔 => 2.2f,
                Family.叹息之石 or Family.蜂王 => 1.15f,
                _ => .58f
            };
        }

        static float FlatDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        bool IsSpotOccupied(Vector3 pos, MonsterData incoming, Monster ignore = null)
        {
            float incomingR = BodyRadius(incoming);
            void CheckList(IReadOnlyList<Monster> list, ref bool occupied)
            {
                if (occupied || list == null) return;
                for (int i = 0; i < list.Count; i++)
                {
                    var m = list[i];
                    if (!Alive(m) || m == ignore) continue;
                    if (Mathf.Abs(m.transform.position.y - pos.y) > 1.8f) continue;
                    float minGap = incomingR + BodyRadius(m.data) + .18f;
                    if (FlatDistance(m.transform.position, pos) < minGap)
                    {
                        occupied = true;
                        return;
                    }
                }
            }
            bool hit = false;
            CheckList(living, ref hit);
            if (!hit && arena) CheckList(arena.Monsters, ref hit);
            return hit;
        }

        bool IsDirectionClear(Vector3 origin, Vector3 dir, float distance, MonsterData data, out float clearDist, Monster ignore = null)
        {
            bool bike = data && data.种类 == Family.共享单车;
            bool flying = data && data.近战追踪;
            float radius = bike ? .36f : .30f;
            Vector3 castStart = origin + Vector3.up * (bike ? .68f : .42f);
            clearDist = distance;
            var hits = Physics.SphereCastAll(castStart, radius, dir, distance, -1, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                var h = hits[i];
                if (!h.collider || (ignore && h.transform.IsChildOf(ignore.transform))
                    || h.collider.GetComponentInParent<Hunter>() || h.collider.GetComponentInParent<EnemyBolt>())
                    continue;
                if (h.distance > 0f && h.normal.y > .45f && h.point.y <= origin.y + (bike ? .42f : .35f))
                    continue;
                if (h.distance < clearDist) clearDist = h.distance;
            }
            if (!flying && clearDist > .35f)
            {
                int samples = Mathf.Max(2, Mathf.CeilToInt(clearDist / .75f));
                for (int s = 1; s <= samples; s++)
                {
                    float d = clearDist * s / samples;
                    Vector3 p = origin + dir * d + Vector3.up * .9f;
                    bool hasFloor = false;
                    var floorHits = Physics.RaycastAll(p, Vector3.down, bike ? 2.15f : 2.75f, -1, QueryTriggerInteraction.Ignore);
                    for (int k = 0; k < floorHits.Length; k++)
                    {
                        var fh = floorHits[k];
                        if (!fh.collider || fh.normal.y <= .45f || fh.collider.GetComponentInParent<Monster>()
                            || fh.collider.GetComponentInParent<Hunter>() || fh.collider.GetComponentInParent<EnemyBolt>())
                            continue;
                        hasFloor = true;
                        break;
                    }
                    if (!hasFloor)
                    {
                        clearDist = Mathf.Max(0f, d - .75f);
                        break;
                    }
                }
            }
            return clearDist >= distance - .05f;
        }

        float NearestMonsterDistance(Vector3 point, Monster ignore = null)
        {
            float best = float.PositiveInfinity;
            void Scan(IReadOnlyList<Monster> list)
            {
                if (list == null) return;
                for (int i = 0; i < list.Count; i++)
                {
                    var m = list[i];
                    if (!Alive(m) || m == ignore) continue;
                    if (Mathf.Abs(m.transform.position.y - point.y) > 2.2f) continue;
                    float d = FlatDistance(m.transform.position, point);
                    if (d < best) best = d;
                }
            }
            Scan(living);
            if (arena) Scan(arena.Monsters);
            return best;
        }

        Vector3 PickStepAsideDirection(SpawnQueue queue, MonsterData data, float targetDist, Monster ignore = null)
        {
            Vector3 fwd = queue.rotation * Vector3.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
            fwd.Normalize();

            // 奇偶次交替优先右/左扇形散开，避免同点怪物全部挤向同一侧。
            float sign = (queue.spawnedCount % 2 == 0) ? 1f : -1f;
            float[] baseAngles = { 90f, 60f, -90f, -60f, 120f, -120f, 30f, -30f, 0f, 150f, -150f, 180f };

            Vector3 bestDir = Quaternion.Euler(0f, 90f * sign, 0f) * fwd;
            float bestScore = float.NegativeInfinity;
            float minCrowding = BodyRadius(data) * 2f + .35f;

            for (int i = 0; i < baseAngles.Length; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, baseAngles[i] * sign, 0f) * fwd;
                dir.y = 0f;
                dir.Normalize();
                bool full = IsDirectionClear(queue.origin, dir, targetDist, data, out float clearDist, ignore);
                Vector3 dest = queue.origin + dir * Mathf.Max(.4f, clearDist);
                float crowdDist = NearestMonsterDistance(dest, ignore);
                // 优先完全无阻挡且落点远离已存在怪物的方向，并略微偏好左右横移（索引靠前）。
                float crowdScore = Mathf.Min(crowdDist, targetDist * 1.4f);
                float score = (full ? 100f : clearDist * 20f) + crowdScore * 12f - i * .35f;
                if (crowdDist < minCrowding) score -= 35f;
                if (score > bestScore)
                {
                    bestScore = score;
                    bestDir = dir;
                }
                if (full && crowdDist >= minCrowding + .6f && i <= 3)
                    return dir;
            }
            return bestDir;
        }

        Vector3 FindClearNearbyPosition(Vector3 origin, Quaternion rotation, MonsterData data)
        {
            if (!IsSpotOccupied(origin, data)) return origin;
            Vector3 fwd = rotation * Vector3.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
            fwd.Normalize();

            float baseRadius = Mathf.Max(BodyRadius(data) * 2f + .35f, 1.4f);
            float[] rings = { baseRadius, baseRadius * 1.45f, baseRadius * 1.95f };
            float[] angles = { 90f, -90f, 45f, -45f, 135f, -135f, 0f, 180f };
            for (int r = 0; r < rings.Length; r++)
            {
                for (int a = 0; a < angles.Length; a++)
                {
                    Vector3 dir = Quaternion.Euler(0f, angles[a], 0f) * fwd;
                    if (!IsDirectionClear(origin, dir, rings[r], data, out _)) continue;
                    Vector3 candidate = origin + dir * rings[r];
                    if (!IsSpotOccupied(candidate, data)) return candidate;
                }
            }
            return origin + (rotation * Vector3.right) * baseRadius;
        }

        Monster SpawnUnit(GateGroup group, Vector3 position, Quaternion rotation)
        {
            var unit = arena.Spawn(group.怪物, position);
            if (!unit) return null;
            unit.transform.rotation = rotation;
            unit.spawnSettings = group;
            unit.BindPortRoom(PortRoom);
            if (group.初始颜色 == SpawnPolarity.红色) unit.startingColor = 0;
            if (group.初始颜色 == SpawnPolarity.蓝色) unit.startingColor = 1;
            unit.health *= Mathf.Max(.01f, group.生命倍率);
            living.Add(unit);
            return unit;
        }

        void TickSpawnQueues()
        {
            if (!arena || spawnQueues.Count == 0) return;
            if (DevDebugController.FrozenAI) return;
            float dt = Time.deltaTime;
            float configuredClear = Mathf.Max(.5f, 同点让位距离);
            float maxWait = Mathf.Max(.5f, 同点最长等待);

            for (int i = 0; i < spawnQueues.Count; i++)
            {
                var q = spawnQueues[i];
                if (q.pending.Count == 0) continue;

                var next = q.pending.Peek();
                bool ready = q.spawnedCount == 0;
                Vector3 spawnPos = next.position;

                if (ready && q.spawnedCount == 0 && IsSpotOccupied(spawnPos, next.group.怪物))
                    spawnPos = FindClearNearbyPosition(spawnPos, next.rotation, next.group.怪物);

                if (!ready)
                {
                    q.waitElapsed += dt;
                    float minBodyGap = BodyRadius(q.lastData) + BodyRadius(next.group.怪物) + .18f;
                    float requiredClear = Mathf.Max(configuredClear, minBodyGap);
                    bool prevCleared = !Alive(q.lastSpawned)
                        || FlatDistance(q.lastSpawned.transform.position, q.lastSpawnPos) >= requiredClear;

                    if (prevCleared && !IsSpotOccupied(spawnPos, next.group.怪物))
                    {
                        ready = true;
                    }
                    else if (q.waitElapsed >= maxWait)
                    {
                        // 超时兜底：若出生点仍被占据，在附近找无重叠空位，既不卡死波次也不叠模。
                        spawnPos = FindClearNearbyPosition(spawnPos, next.rotation, next.group.怪物);
                        ready = true;
                    }
                }

                if (!ready) continue;

                q.pending.Dequeue();
                var unit = SpawnUnit(next.group, spawnPos, next.rotation);
                q.lastSpawned = unit;
                q.lastData = next.group.怪物;
                q.lastSpawnPos = spawnPos;
                q.waitElapsed = 0f;

                if (unit && q.pending.Count > 0 && CanStepAside(next.group))
                {
                    var upcoming = q.pending.Peek().group.怪物;
                    float minBodyGap = BodyRadius(next.group.怪物) + BodyRadius(upcoming) + .18f;
                    float targetStep = Mathf.Max(configuredClear, minBodyGap) + .35f;
                    Vector3 dir = PickStepAsideDirection(q, next.group.怪物, targetStep, unit);
                    unit.BeginSpawnStepAside(spawnPos, dir, targetStep, Mathf.Max(1.2f, maxWait * .85f));
                }

                q.spawnedCount++;
            }

            spawnQueues.RemoveAll(q => q.pending.Count == 0);
        }

        SpawnQueue FindOrCreateQueue(Vector3 position, Quaternion rotation, MonsterData data)
        {
            float mergeRadius = Mathf.Max(1.15f, BodyRadius(data) * 2f + .15f);
            for (int i = 0; i < spawnQueues.Count; i++)
            {
                var q = spawnQueues[i];
                if (Mathf.Abs(q.origin.y - position.y) <= 1.8f && FlatDistance(q.origin, position) <= mergeRadius)
                    return q;
            }
            var created = new SpawnQueue { origin = position, rotation = rotation };
            spawnQueues.Add(created);
            return created;
        }

        void BeginWave(List<GateGroup> preview = null)
        {
            int total = TotalWaves;
            if (!arena || WavesStarted >= total) return;
            nextSignaled = false;
            readyAt = 0;
            int waveNumber = ++WavesStarted;
            living.Clear();
            spawnQueues.Clear();

            foreach (var group in preview ?? 波次[waveNumber-1].怪物清单)
            {
                if (group == null || !group.怪物 || group.数量 <= 0) continue;
                var anchor = group.出生位置 ? group.出生位置 : transform;
                var origin = group.出生位置 ? anchor.position : transform.TransformPoint(new Vector3(0,.7f,-4));
                var basePosition = origin + anchor.rotation * group.局部偏移;
                bool sequential = CanStepAside(group);

                for(int i=0;i<group.数量;i++)
                {
                    if (sequential)
                    {
                        var queue = FindOrCreateQueue(basePosition, anchor.rotation, group.怪物);
                        queue.pending.Enqueue(new SpawnEntry
                        {
                            group = group,
                            rotation = anchor.rotation,
                            position = basePosition
                        });
                    }
                    else
                    {
                        Vector3 spacing = group.每只间距.sqrMagnitude > .01f ? group.每只间距 : new Vector3(1.5f, 0, 0);
                        var position = basePosition + anchor.rotation * (spacing * i);
                        if (IsSpotOccupied(position, group.怪物))
                            position = FindClearNearbyPosition(position, anchor.rotation, group.怪物);
                        SpawnUnit(group, position, anchor.rotation);
                    }
                }
            }

            // 首只立即可见，同点后续怪物在各自前一只移开后依次出现。
            TickSpawnQueues();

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
