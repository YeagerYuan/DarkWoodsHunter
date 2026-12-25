using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace DarkWoods
{
    // 灰潮港红/蓝汽车怪物（基于潮汐 09 外观）：
    // 在 9×9 城市马路上按 GTA 风格自由巡航（靠右行驶、路口随机转向、遇障碍减速礼让，不主动攻击玩家）。
    // 仅受同色子弹伤害，受击后惊慌加速逃窜，打爆后原地爆炸并掉落可配置的奖励物资。
    [DisallowMultipleComponent]
    public sealed class TrafficCarMonster : MonoBehaviour
    {
        public static readonly List<TrafficCarMonster> All = new();

        [Header("极性与数值")]
        [Tooltip("0 = 红色汽车怪物，1 = 蓝色汽车怪物")]
        [Range(0, 1)] public int 极性;
        internal readonly DamageBar hitBar = new();
        public float 生命 = 120f;
        public float 最大生命 = 120f;
        public TrafficCarConfig 配置;

        public bool Dead => dead;
        public bool Panicking => !dead && Time.time < panicUntil;

        // 道路网格导航状态（9×9 路口索引 0..8）
        int targetGx, targetGz, laneIndex;
        Vector2Int travelDir; // (±1,0) 或 (0,±1)
        readonly List<Vector3> pathPts = new();
        int pathIdx;

        float currentSpeed; // m/s
        float panicUntil;
        float honkCooldown;
        float blockedTimer;
        float ignoreTrafficUntil;
        bool dead;
        float deadAt;
        Vector3 sinkStart, scaleStart;
        Rigidbody wreckBody;

        readonly List<Transform> wheelHubs = new();
        readonly List<Renderer> bodyRenderers = new();
        readonly List<Renderer> glowRenderers = new();
        GameObject brakeLightObj;
        AudioSource audioSrc;
        Material bodyMat, glowMat;

        static readonly string[] PaintNames = { "车体与扰流板", "左舱门", "右舱门" };
        static readonly string[] WheelNames = { "前左轮", "前右轮", "后左轮", "后右轮" };
        static readonly string[] UnseenInteriorPrefixes = { "时速屏", "动力", "舱内饰板", "方向盘", "流媒体后视镜" };
        static readonly RaycastHit[] roadHits = new RaycastHit[32];
        static readonly RaycastHit[] groundHits = new RaycastHit[16];

        void OnEnable()
        {
            if (!All.Contains(this)) All.Add(this);
        }

        void OnDisable() => All.Remove(this);

        void OnDestroy()
        {
            if (bodyMat) Destroy(bodyMat);
            if (glowMat) Destroy(glowMat);
        }

        public void Initialize(int polarity, TrafficCarConfig cfg, int startGx, int startGz, Vector2Int dir, int lane = 1, float along = .5f)
        {
            极性 = Mathf.Clamp(polarity, 0, 1);
            配置 = cfg;
            最大生命 = 生命 = cfg ? Mathf.Max(20f, cfg.基础生命) : 120f;
            travelDir = dir;
            laneIndex = lane;
            targetGx = Mathf.Clamp(startGx + dir.x, 0, HarbourRoadGraph.Lines - 1);
            targetGz = Mathf.Clamp(startGz + dir.y, 0, HarbourRoadGraph.Lines - 1);
            if (targetGx == startGx && targetGz == startGz)
            {
                travelDir = -dir;
                targetGx = Mathf.Clamp(startGx + travelDir.x, 0, HarbourRoadGraph.Lines - 1);
                targetGz = Mathf.Clamp(startGz + travelDir.y, 0, HarbourRoadGraph.Lines - 1);
            }

            Vector3 p0 = LanePoint(startGx, startGz, travelDir);
            Vector3 p1 = LanePoint(targetGx, targetGz, travelDir);
            Vector3 spawn = Vector3.Lerp(p0, p1, Mathf.Clamp(along,.22f,.72f));
            spawn.y = GroundY(spawn);
            var fwd = new Vector3(travelDir.x, 0, travelDir.y);
            transform.SetPositionAndRotation(spawn, Quaternion.LookRotation(fwd, Vector3.up));

            StripPlayerVehicleBits();
            BuildPolarityLook();
            EnsureCollider();
            BuildStraightSegment(spawn, p1);
            currentSpeed = (cfg ? cfg.巡航速度 : 34f) / 3.6f * Random.Range(0.75f, 1.0f);
        }

        void StripPlayerVehicleBits()
        {
            foreach (var tc in GetComponentsInChildren<TideCar>(true)) { tc.enabled = false; Destroy(tc); }
            foreach (var src in GetComponentsInChildren<AudioSource>(true)) Destroy(src);
            foreach (var ap in GetComponentsInChildren<TideCarAutopilot>(true)) Destroy(ap);
            foreach (var wc in GetComponentsInChildren<WheelCollider>(true)) Destroy(wc);
            foreach (var obs in GetComponentsInChildren<NavMeshObstacle>(true)) Destroy(obs);
            foreach (var rb in GetComponentsInChildren<Rigidbody>(true)) Destroy(rb);
            foreach (var col in GetComponentsInChildren<Collider>(true)) Destroy(col);
            foreach (var l in GetComponentsInChildren<Light>(true)) l.enabled = false;
            foreach (var cam in GetComponentsInChildren<Camera>(true)) Destroy(cam);
        }

        void BuildPolarityLook()
        {
            wheelHubs.Clear();
            bodyRenderers.Clear();
            glowRenderers.Clear();

            Color paint = new Color(.52f,.54f,.53f,1f);
            Color glow = Effects.Polar(极性);
            var lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            bodyMat = new Material(lit);
            bodyMat.SetColor("_BaseColor", paint);
            if (bodyMat.HasProperty("_Metallic")) bodyMat.SetFloat("_Metallic", .55f);
            if (bodyMat.HasProperty("_Smoothness")) bodyMat.SetFloat("_Smoothness", .72f);
            bodyMat.EnableKeyword("_EMISSION");
            bodyMat.SetColor("_EmissionColor", glow * .015f);

            glowMat = new Material(lit);
            glowMat.SetColor("_BaseColor", glow);
            glowMat.EnableKeyword("_EMISSION");
            glowMat.SetColor("_EmissionColor", glow * 3.8f);

            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (!r) continue;
                string n = r.name;
                bool isInterior = false;
                for (int k = 0; k < UnseenInteriorPrefixes.Length; k++)
                    if (n.StartsWith(UnseenInteriorPrefixes[k])) { isInterior = true; break; }
                if (isInterior) { Destroy(r.gameObject); continue; }

                r.gameObject.SetActive(true);
                if (System.Array.IndexOf(WheelNames, n) >= 0) { wheelHubs.Add(r.transform); continue; }
                if (System.Array.IndexOf(PaintNames, n) >= 0)
                {
                    // 潮汐 09 车身为多材质网格：精确替换「潮汐蓝」主车漆与「琥珀烤漆」饰条，保留黑饰件与玻璃！
                    var mats = r.sharedMaterials;
                    bool changed = false;
                    for (int m = 0; m < mats.Length; m++)
                    {
                        string mn = mats[m] ? mats[m].name : "";
                        if (mn.Contains("潮汐蓝")) { mats[m] = bodyMat; changed = true; }
                        else if (mn.Contains("琥珀烤漆") || mn.Contains("日行灯")) { mats[m] = glowMat; changed = true; }
                    }
                    if (!changed && mats.Length > 0) mats[0] = bodyMat;
                    r.sharedMaterials = mats;
                    bodyRenderers.Add(r);
                }
                else if (n == "矩阵灯" || n == "倒车灯带")
                {
                    r.sharedMaterial = glowMat;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    glowRenderers.Add(r);
                }
                else if (n == "制动光条")
                {
                    brakeLightObj = r.gameObject;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    brakeLightObj.SetActive(false);
                }
            }

            // 车顶极性示廓灯条（雾中远距离也可一眼分辨红车 / 蓝车）
            if (!transform.Find("极性顶灯"))
            {
                var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                bar.name = "极性顶灯";
                bar.transform.SetParent(transform, false);
                bar.transform.localPosition = new Vector3(0f, 1.56f, .05f);
                bar.transform.localScale = new Vector3(1.12f, .11f, .24f);
                Destroy(bar.GetComponent<Collider>());
                var br = bar.GetComponent<Renderer>();
                br.sharedMaterial = glowMat;
                glowRenderers.Add(br);
            }

            audioSrc = gameObject.AddComponent<AudioSource>();
            audioSrc.spatialBlend = 1f;
            audioSrc.minDistance = 4f;
            audioSrc.maxDistance = 48f;
            audioSrc.playOnAwake = false;
        }

        void EnsureCollider()
        {
            var box = gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, .78f, 0f);
            box.size = new Vector3(2.08f, 1.38f, 4.65f);
        }

        // 仅允许同色子弹伤害；异色子弹弹开
        public bool Hit(int bulletColor, float damage, Vector3 hitPoint)
        {
            if (dead) return false;
            if (bulletColor != 极性) return false;

            if(damage>0)hitBar.Hit(生命/Mathf.Max(1,最大生命));
            生命 = Mathf.Max(0f, 生命 - damage);
            panicUntil = Time.time + (配置 ? 配置.逃窜持续秒 : 8f);


            if (生命 <= 0f)
            {
                Explode();
                return true;
            }

            // 受击惊慌：按喇叭并加速逃离
            PlayHonk(.65f);
            return true;
        }

        void Explode()
        {
            dead = true;
            deadAt = Time.time;

            Vector3 blastCenter = transform.position + Vector3.up * 1.1f;
            Color polar = Effects.Polar(极性);
            CombatVfx.Burst(blastCenter, new Color(1f, .46f, .08f), 28, .22f);
            CombatVfx.Burst(blastCenter + Vector3.up * .4f, polar, 22, .16f);

            var sfx = Resources.Load<AudioClip>("FieldAudio/Impact") ?? Resources.Load<AudioClip>("FieldAudio/Head");
            if (sfx && audioSrc) { audioSrc.pitch = .58f; audioSrc.PlayOneShot(sfx, 1f); }

            // 焦黑残骸外观
            if (bodyMat)
            {
                bodyMat.SetColor("_BaseColor", new Color(.10f, .10f, .11f));
                bodyMat.SetColor("_EmissionColor", Color.black);
            }
            if (glowMat)
            {
                glowMat.SetColor("_BaseColor", new Color(.15f, .15f, .15f));
                glowMat.SetColor("_EmissionColor", Color.black);
            }
            if (brakeLightObj) brakeLightObj.SetActive(false);

            // 炸飞翻滚物理残骸
            wreckBody = gameObject.AddComponent<Rigidbody>();
            wreckBody.mass = 900f;
            wreckBody.linearVelocity = transform.forward * Mathf.Max(3f, currentSpeed * .65f) + Vector3.up * 5.2f;
            wreckBody.angularVelocity = new Vector3(Random.Range(-1.8f, 1.8f), Random.Range(-2.5f, 2.5f), Random.Range(-1.8f, 1.8f));

            SpawnLootDrops();
        }

        void SpawnLootDrops()
        {
            if (!配置) return;
            var table = 极性 == 0 ? 配置.红色掉落表 : 配置.蓝色掉落表;
            if (table == null || table.Count == 0) return;

            var arena = FindFirstObjectByType<Arena>();
            int dropped = 0;
            for (int i = 0; i < table.Count; i++)
            {
                var rule = table[i];
                if (rule == null || Random.value > rule.掉落概率) continue;
                int qty = Random.Range(Mathf.Max(1, rule.最小数量), Mathf.Max(rule.最小数量, rule.最大数量) + 1);
                float angle = dropped * 2.15f + Random.Range(-.35f, .35f);
                float radius = 2.4f + (dropped % 3) * .7f;
                Vector3 dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                Vector3 origin = transform.position + Vector3.up * .7f;
                Vector3 pos = transform.position + dir * radius;
                if (Physics.Raycast(origin, dir, out var wall, radius + .35f, ~0, QueryTriggerInteraction.Ignore)
                    && !wall.transform.IsChildOf(transform)
                    && !wall.collider.GetComponentInParent<TrafficCarMonster>()
                    && !wall.collider.GetComponentInParent<HarbourBreakable>())
                {
                    pos = wall.point - dir * .55f;
                }
                pos.y = GroundY(pos) + .12f;

                SpawnSingleDrop(rule, qty, pos);
                dropped++;
            }
            if (dropped > 0 && arena) arena.RefreshObjects();
        }

        void SpawnSingleDrop(LootDropRule rule, int count, Vector3 pos)
        {
            GameObject prefab = rule.自定义预制体 ? rule.自定义预制体 : 配置.PrefabFor(rule.物品);
            GameObject go;
            if (prefab)
            {
                go = Instantiate(prefab, pos, Quaternion.Euler(0, Random.Range(0f, 360f), 0));
                if (go.scene != gameObject.scene) UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, gameObject.scene);
                var ao = go.GetComponent<ArenaObject>() ?? go.AddComponent<ArenaObject>();
                if (rule.物品 == Item.急救包) ao.类型 = Role.急救包;
                else { ao.类型 = Role.散落物资; ao.散落类型 = rule.物品; ao.散落数量 = count; }
            }
            else
            {
                // 弹药或无预制体物资：生成醒目的极性补给盒（可直接按 [E] 拾取）
                go = new GameObject($"掉落_{rule.物品.Label()}");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, gameObject.scene);
                go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, Random.Range(0f, 360f), 0));

                Color tint = rule.物品 == Item.红弹 ? Effects.Polar(0)
                    : rule.物品 == Item.蓝弹 ? Effects.Polar(1)
                    : new Color(.25f, .92f, .48f);

                var crate = Effects.Shape("物资盒", PrimitiveType.Cube, go.transform, new Vector3(0, .16f, 0), new Vector3(.44f, .30f, .32f), tint, true);
                crate.GetComponent<Collider>().isTrigger = true;
                Effects.Shape("光带", PrimitiveType.Cube, go.transform, new Vector3(0, .32f, 0), new Vector3(.46f, .05f, .10f), Color.white, false);

                var ao = go.AddComponent<ArenaObject>();
                ao.类型 = Role.散落物资;
                ao.散落类型 = rule.物品;
                ao.散落数量 = count;
            }
        }

        void Update()
        {
            if (dead)
            {
                float t = Time.time - deadAt - 5.2f;
                if (t < 0) return;
                if (wreckBody && !wreckBody.isKinematic)
                {
                    wreckBody.isKinematic = true;
                    foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
                    sinkStart = transform.position;
                    scaleStart = transform.localScale;
                }
                float u = Mathf.Clamp01(t / 1.3f);
                transform.position = sinkStart + Vector3.down * (u * u * 1.8f);
                transform.localScale = scaleStart * (1f - u * .8f);
                if (u >= 1f) Destroy(gameObject);
                return;
            }

            // 逃窜期闪烁车顶警示灯
            if (glowMat)
            {
                float boost = Panicking ? (2.8f + 3.2f * Mathf.Abs(Mathf.Sin(Time.time * 12f))) : 3.4f;
                glowMat.SetColor("_EmissionColor", Effects.Polar(极性) * boost);
            }

            DriveTrafficStep(Time.deltaTime);
        }

        void DriveTrafficStep(float dt)
        {
            if (dt <= 0f || pathPts.Count == 0) return;

            Vector3 pos = transform.position;
            Vector3 flatPos = new(pos.x, 0, pos.z);
            while (pathIdx < pathPts.Count - 1 && Vector3.Distance(flatPos, pathPts[pathIdx]) < 3.6f)
                pathIdx++;

            // 接近当前路段终点（路口）→ 自动拼接下一段右行路线与平缓弯道
            float approach = HarbourGrid.HalfWidth(HarbourGrid.Line(travelDir.x != 0 ? targetGx : targetGz), travelDir.x == 0) + 4f;
            if ((flatPos - pathPts[pathPts.Count - 1]).sqrMagnitude < approach * approach)
                AdvanceToNextIntersection();

            Vector3 aim = pathPts[Mathf.Min(pathIdx, pathPts.Count - 1)];
            Vector3 toAim = aim - flatPos;
            float distToAim = toAim.magnitude;
            Vector3 desiredDir = distToAim > 0.05f ? toAim / distToAim : transform.forward;
            desiredDir.y = 0;
            if (desiredDir.sqrMagnitude < 0.001f) desiredDir = transform.forward;
            desiredDir.Normalize();

            // 计算期望巡航 / 逃窜车速
            float baseKph = Panicking ? (配置 ? 配置.逃窜速度 : 62f) : (配置 ? 配置.巡航速度 : 34f);
            float turnAngle = Vector3.Angle(transform.forward, desiredDir);
            float targetSpeed = (baseKph / 3.6f) * Mathf.Lerp(1f, 0.48f, Mathf.InverseLerp(8f, 55f, turnAngle));

            // 前方 GTA 式避障：礼让玩家、玩家载具、其他交通车、建筑墙体（绝不主动撞人）
            float clearance = CheckRoadAhead(Mathf.Clamp(5.5f + currentSpeed * 0.85f, 5.5f, 15f), out bool hitPlayerOrCar, out bool hitOtherTraffic);
            if (clearance <= 0f)
            {
                targetSpeed = 0f;
                blockedTimer += dt;
                if (hitPlayerOrCar && blockedTimer > 0.6f && Time.time > honkCooldown)
                {
                    PlayHonk(.45f);
                    honkCooldown = Time.time + 3.2f;
                }
                if (!hitPlayerOrCar && hitOtherTraffic && blockedTimer > 4.0f)
                {
                    // 仅对交通车互顶启用短暂穿透脱困，严格保持原车道与路口索引不漂移
                    ignoreTrafficUntil = Time.time + 2.5f;
                    blockedTimer = 0f;
                }
                else if (!hitPlayerOrCar && blockedTimer > 8.0f)
                {
                    var h = Hunter.Current;
                    if (!h || (h.transform.position - transform.position).sqrMagnitude > 28f * 28f)
                    {
                        Destroy(gameObject);
                        return;
                    }
                    blockedTimer = 0f;
                }
            }
            else
            {
                targetSpeed *= clearance;
                blockedTimer = 0f;
            }

            float accel = targetSpeed > currentSpeed ? (Panicking ? 11.5f : 5.2f) : 13.5f;
            currentSpeed = Mathf.MoveTowards(currentSpeed, targetSpeed, accel * dt);
            if (brakeLightObj) brakeLightObj.SetActive(targetSpeed < currentSpeed - 0.8f || currentSpeed < 0.5f);

            // 平滑转向与前进
            if (currentSpeed > 0.15f)
            {
                float maxTurnRate = Mathf.Lerp(115f, 165f, Mathf.InverseLerp(2f, 14f, currentSpeed));
                var targetRot = Quaternion.LookRotation(desiredDir, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, maxTurnRate * dt);

                Vector3 next = pos + transform.forward * (currentSpeed * dt);
                next.y = Mathf.Lerp(pos.y, GroundY(next), Mathf.Clamp01(dt * 18f));
                transform.position = next;

                // 车轮按行进距离自转（车轮半径约 0.39m）
                float deg = (currentSpeed * dt / 0.39f) * Mathf.Rad2Deg;
                for (int i = 0; i < wheelHubs.Count; i++)
                    if (wheelHubs[i]) wheelHubs[i].Rotate(deg, 0f, 0f, Space.Self);
            }
        }

        float CheckRoadAhead(float range, out bool hitPlayer, out bool hitTraffic)
        {
            hitPlayer = false;
            hitTraffic = false;
            Vector3 origin = transform.position + Vector3.up * 0.9f + transform.forward * 2.45f;
            Vector3 half = new(.95f, .52f, .25f);
            int hitCount = Physics.BoxCastNonAlloc(origin, half, transform.forward, roadHits, transform.rotation, range, ~0, QueryTriggerInteraction.Ignore);
            float closest = range;
            bool skipTraffic = Time.time < ignoreTrafficUntil;
            for (int i = 0; i < hitCount; i++)
            {
                var h = roadHits[i];
                if (!h.collider || h.collider.transform.IsChildOf(transform)) continue;
                if (h.collider.GetComponentInParent<HarbourBreakable>()) continue;
                var otherTraffic = h.collider.GetComponentInParent<TrafficCarMonster>();
                if (otherTraffic && (otherTraffic.Dead || skipTraffic)) continue;
                bool isPlayer = h.collider.GetComponentInParent<Hunter>() || h.collider.GetComponentInParent<TideCar>();
                if (h.distance < closest)
                {
                    closest = h.distance;
                    hitPlayer = isPlayer;
                    hitTraffic = otherTraffic != null;
                }
            }
            if (closest < 3.6f) return 0f;
            if (closest < range) return Mathf.InverseLerp(3.6f, range, closest);
            return 1f;
        }

        void AdvanceToNextIntersection()
        {
            int cx = targetGx, cz = targetGz;
            Vector2Int forward = travelDir;
            Vector2Int right = new(forward.y, -forward.x);
            Vector2Int left = new(-forward.y, forward.x);

            var choices = new List<(Vector2Int dir, float weight)>();
            void TryAdd(Vector2Int d, float w)
            {
                int nx = cx + d.x, nz = cz + d.y;
                if (nx >= 0 && nx < HarbourRoadGraph.Lines && nz >= 0 && nz < HarbourRoadGraph.Lines)
                    choices.Add((d, w));
            }
            TryAdd(forward, 0.55f);
            TryAdd(right, 0.25f);
            TryAdd(left, 0.20f);
            if (choices.Count == 0) TryAdd(-forward, 1f);

            float total = 0f;
            foreach (var c in choices) total += c.weight;
            float roll = Random.value * total;
            Vector2Int nextDir = choices[0].dir;
            foreach (var c in choices) { roll -= c.weight; if (roll <= 0f) { nextDir = c.dir; break; } }

            Vector3 prevEnd = LanePoint(cx, cz, travelDir);
            if (nextDir != travelDir) laneIndex = Random.Range(0, HarbourGrid.LaneCount(HarbourGrid.Line(nextDir.x != 0 ? cz : cx), nextDir.x != 0));
            Vector3 nextStart = LanePoint(cx, cz, nextDir);
            int nextGx = cx + nextDir.x, nextGz = cz + nextDir.y;
            Vector3 nextEnd = LanePoint(nextGx, nextGz, nextDir);

            pathPts.Clear();
            pathIdx = 0;

            if (nextDir != travelDir)
            {
                // 二次贝塞尔平缓转弯弧线
                Vector3 fwd3 = new(travelDir.x, 0, travelDir.y);
                Vector3 nxt3 = new(nextDir.x, 0, nextDir.y);
                // 以两条实际车道的交点为控制点，外侧车道右转时不切入人行道。
                Vector3 ctrl = prevEnd + Vector3.Project(nextStart - prevEnd, fwd3);
                float enter = HarbourGrid.HalfWidth(HarbourGrid.Line(travelDir.x != 0 ? cx : cz), travelDir.x == 0) + 2f;
                float exit = HarbourGrid.HalfWidth(HarbourGrid.Line(nextDir.x != 0 ? cx : cz), nextDir.x == 0) + 2f;
                Vector3 pIn = prevEnd - fwd3 * enter;
                Vector3 pOut = nextStart + nxt3 * exit;
                pathPts.Add(pIn);
                for (int k = 1; k <= 5; k++)
                {
                    float t = k / 5f, omt = 1 - t;
                    pathPts.Add(omt * omt * pIn + 2 * omt * t * ctrl + t * t * pOut);
                }
                AddLineSamples(pOut, nextEnd);
            }
            else
            {
                AddLineSamples(prevEnd, nextEnd);
            }

            travelDir = nextDir;
            targetGx = nextGx;
            targetGz = nextGz;
        }

        void BuildStraightSegment(Vector3 start, Vector3 end)
        {
            pathPts.Clear();
            pathIdx = 0;
            AddLineSamples(new Vector3(start.x, 0, start.z), new Vector3(end.x, 0, end.z));
        }

        void AddLineSamples(Vector3 a, Vector3 b)
        {
            float len = Vector3.Distance(a, b);
            int steps = Mathf.Max(1, Mathf.CeilToInt(len / 10f));
            for (int i = 1; i <= steps; i++) pathPts.Add(Vector3.Lerp(a, b, i / (float)steps));
        }

        Vector3 LanePoint(int gx, int gz, Vector2Int dir)
        {
            Vector3 node = new(HarbourGrid.Line(gx), 0, HarbourGrid.Line(gz));
            Vector3 right = new Vector3(dir.y, 0, -dir.x) * HarbourRoadGraph.Offset(node, dir, laneIndex);
            return node + right;
        }

        static float GroundY(Vector3 p)
        {
            // 从 2.6m 向下检测（低于天桥/路灯横臂），忽略车辆与可撞飞物件，始终贴合沥青路面
            int hitCount = Physics.RaycastNonAlloc(new Vector3(p.x, 2.6f, p.z), Vector3.down, groundHits, 4.5f, ~0, QueryTriggerInteraction.Ignore);
            float bestY = -999f;
            for (int i = 0; i < hitCount; i++)
            {
                var h = groundHits[i];
                if (!h.collider) continue;
                if (h.collider.GetComponentInParent<TrafficCarMonster>() || h.collider.GetComponentInParent<TideCar>() || h.collider.GetComponentInParent<HarbourBreakable>() || h.collider.GetComponentInParent<Hunter>())
                    continue;
                if (h.point.y <= 1.2f && h.point.y >= -1.5f && h.point.y > bestY)
                    bestY = h.point.y;
            }
            return bestY > -100f ? bestY : 0f;
        }

        void PlayHonk(float vol)
        {
            var clip = Resources.Load<AudioClip>("FieldAudio/Impact");
            if (clip && audioSrc) { audioSrc.pitch = 极性 == 0 ? 1.35f : 1.55f; audioSrc.PlayOneShot(clip, vol * .5f); }
        }
    }
}
