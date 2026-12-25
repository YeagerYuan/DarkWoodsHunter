using System.Collections;
using UnityEngine;

namespace DarkWoods
{
    [ExecuteAlways, DisallowMultipleComponent, AddComponentMenu("DarkWoods/移动锤")]
    public class MovingHammer : MonoBehaviour
    {
        public enum Stage { 待机, 蓄力, 猛砸, 砸底停顿, 收回 }

        [Header("轨道与阶段")]
        [Tooltip("锤头沿局部空间移动的方向，默认沿蓝色 Z 轴。旋转物体可实现水平撞锤或垂直砸锤。")]
        public Vector3 移动方向 = Vector3.forward;
        [Min(0.5f)] public float 行程距离 = 6f;
        [Min(0f)] public float 蓄力时长 = 0.85f;
        [Min(0.05f)] public float 猛砸时长 = 0.22f;
        [Min(0f)] public float 砸底停顿 = 0.35f;
        [Min(0.1f)] public float 收回时长 = 1.15f;
        [Min(0f)] public float 循环间隔 = 0.55f;
        [Min(0f)] public float 初始延迟 = 0f;

        [Header("蓄力表现")]
        [Min(0f)] public float 蓄力抖动幅度 = 0.055f;
        [Min(0f)] public float 蓄力抖动频率 = 34f;
        [Min(0f)] public float 蓄力后撤距离 = 0.28f;

        [Header("锤头与伤害")]
        public Transform 锤头;
        public Transform 轨道梁;
        public Renderer 预警灯;
        public Vector3 锤头尺寸 = new Vector3(1.5f, 1.5f, 1.35f);
        [Tooltip("勾选后命中玩家直接击杀；取消勾选则造成固定伤害与击退。")]
        public bool 一击必杀 = true;
        [Min(0f)] public float 撞击伤害 = 60f;
        [Min(0f)] public float 击退力度 = 11f;
        [Tooltip("勾选后仅在猛砸阶段命中玩家才触发伤害；不勾选则在猛砸/砸底/收回接触均触发。")]
        public bool 仅猛砸阶段判定 = false;
        [Min(0.05f)] public float 命中冷却 = 0.5f;

        [Header("启停控制")]
        public bool 自动启动 = true;

        public Stage CurrentStage { get; private set; } = Stage.待机;
        Coroutine cycle;
        float progress;
        Vector3 shakeOffset;
        float nextHitTime;
        static readonly System.Collections.Generic.Dictionary<string, AudioClip> clipCache = new();
        AudioSource[] audioPool;
        int audioCursor;
        MaterialPropertyBlock lampBlock;
        BoxCollider headBox;
        Vector3 prevHeadWorldPos;
        bool hasPrevHeadWorldPos;

        Vector3 Axis => 移动方向.sqrMagnitude > 0.0001f ? 移动方向.normalized : Vector3.forward;

        void OnValidate()
        {
            行程距离 = Mathf.Max(0.5f, 行程距离);
            猛砸时长 = Mathf.Max(0.05f, 猛砸时长);
            收回时长 = Mathf.Max(0.1f, 收回时长);
            锤头尺寸 = Vector3.Max(Vector3.one * 0.25f, 锤头尺寸);
            SyncGeometry();
        }

        void OnEnable()
        {
            hasPrevHeadWorldPos = false;
            SyncGeometry();
            if (Application.IsPlaying(gameObject))
            {
                EnsureAudio();
                if (自动启动) 启动();
            }
        }

        void OnDisable()
        {
            停止();
        }

        void EnsureAudio()
        {
            if (audioPool != null) return;
            audioPool = new AudioSource[3];
            var existing = GetComponents<AudioSource>();
            for (int i = 0; i < audioPool.Length; i++)
            {
                var src = i < existing.Length && existing[i] ? existing[i] : gameObject.AddComponent<AudioSource>();
                src.spatialBlend = 1f;
                src.minDistance = 3f;
                src.maxDistance = 26f;
                src.playOnAwake = false;
                audioPool[i] = src;
            }
        }

        AudioSource NextAudioSource(float pitch)
        {
            EnsureAudio();
            for (int i = 0; i < audioPool.Length; i++)
            {
                var candidate = audioPool[(audioCursor + i) % audioPool.Length];
                if (candidate && !candidate.isPlaying) { audioCursor = (audioCursor + i + 1) % audioPool.Length; return candidate; }
            }
            for (int i = 0; i < audioPool.Length; i++)
            {
                var candidate = audioPool[(audioCursor + i) % audioPool.Length];
                if (candidate && Mathf.Approximately(candidate.pitch, pitch)) { audioCursor = (audioCursor + i + 1) % audioPool.Length; return candidate; }
            }
            var chosen = audioPool[audioCursor];
            audioCursor = (audioCursor + 1) % audioPool.Length;
            return chosen;
        }

        public void 启动()
        {
            if (!Application.IsPlaying(gameObject) || !isActiveAndEnabled || cycle != null) return;
            cycle = StartCoroutine(HammerCycle());
        }

        public void 停止()
        {
            if (cycle != null) StopCoroutine(cycle);
            cycle = null;
            CurrentStage = Stage.待机;
            shakeOffset = Vector3.zero;
            hasPrevHeadWorldPos = false;
            ApplyHeadPose(0f, Vector3.zero);
            UpdateLamp(0f);
        }

        void SyncGeometry()
        {
            Vector3 dir = Axis;
            Quaternion look = Quaternion.LookRotation(dir, Mathf.Abs(dir.y) > 0.95f ? Vector3.forward : Vector3.up);
            if (轨道梁)
            {
                轨道梁.localPosition = dir * (行程距离 * 0.5f);
                轨道梁.localRotation = look;
                轨道梁.localScale = new Vector3(0.28f, 0.28f, 行程距离 + 0.6f);
            }
            if (锤头)
            {
                if (!Application.isPlaying)
                    锤头.localPosition = Vector3.zero;
                锤头.localRotation = look;
                var body = 锤头.Find("锤体");
                if (body) body.localScale = 锤头尺寸;
                headBox = 锤头.GetComponent<BoxCollider>();
                if (headBox) headBox.size = 锤头尺寸;
            }
        }

        void ApplyHeadPose(float dist, Vector3 jitter)
        {
            if (!锤头) return;
            Vector3 dir = Axis;
            锤头.localPosition = dir * dist + jitter;
        }

        void UpdateLamp(float intensity)
        {
            if (!预警灯) return;
            lampBlock ??= new MaterialPropertyBlock();
            预警灯.GetPropertyBlock(lampBlock);
            Color baseCol = intensity > 0.5f ? new Color(1f, 0.22f, 0.04f) : new Color(0.95f, 0.65f, 0.1f);
            lampBlock.SetColor("_BaseColor", baseCol);
            lampBlock.SetColor("_EmissionColor", baseCol * (0.25f + intensity * 3.8f));
            预警灯.SetPropertyBlock(lampBlock);
        }

        void PlayClip(string resourceName, float volume, float pitch = 1f)
        {
            if (!clipCache.TryGetValue(resourceName, out var clip) || !clip)
            {
                clip = Resources.Load<AudioClip>("FieldAudio/" + resourceName);
                if (!clip) return;
                clipCache[resourceName] = clip;
            }
            var src = NextAudioSource(pitch);
            if (!src) return;
            src.pitch = pitch;
            src.PlayOneShot(clip, volume);
        }

        IEnumerator HammerCycle()
        {
            if (初始延迟 > 0f) yield return new WaitForSeconds(初始延迟);
            Vector3 dir = Axis;
            Vector3 perpA = Vector3.Cross(dir, Mathf.Abs(dir.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
            Vector3 perpB = Vector3.Cross(dir, perpA).normalized;

            while (true)
            {
                // 1. 蓄力阶段：微微后撤 + 高频抖动 + 警示灯脉冲
                CurrentStage = Stage.蓄力;
                float chargeTime = Mathf.Max(0f, 蓄力时长);
                if (chargeTime > 0f)
                {
                    PlayClip("Door", 0.45f, 1.35f);
                    float elapsed = 0f;
                    while (elapsed < chargeTime)
                    {
                        elapsed += Time.deltaTime;
                        float u = Mathf.Clamp01(elapsed / chargeTime);
                        float pull = -蓄力后撤距离 * Mathf.SmoothStep(0f, 1f, u);
                        float amp = 蓄力抖动幅度 * (0.35f + 0.65f * u);
                        float angle = elapsed * 蓄力抖动频率;
                        shakeOffset = (perpA * Mathf.Sin(angle) + perpB * Mathf.Cos(angle * 1.37f)) * amp;
                        ApplyHeadPose(pull, shakeOffset);
                        UpdateLamp(0.4f + 0.6f * Mathf.PingPong(elapsed * 8f, 1f));
                        yield return null;
                    }
                }
                shakeOffset = Vector3.zero;

                // 2. 猛砸阶段：极速加速砸向终点
                CurrentStage = Stage.猛砸;
                UpdateLamp(1.5f);
                PlayClip("Impact", 0.55f, 0.72f);
                float slamStart = -蓄力后撤距离;
                float slamElapsed = 0f;
                float slamDur = Mathf.Max(0.05f, 猛砸时长);
                while (slamElapsed < slamDur)
                {
                    slamElapsed += Time.deltaTime;
                    float u = Mathf.Clamp01(slamElapsed / slamDur);
                    float eased = u * u * u;
                    progress = Mathf.Lerp(slamStart, 行程距离, eased);
                    ApplyHeadPose(progress, Vector3.zero);
                    yield return null;
                }
                progress = 行程距离;
                ApplyHeadPose(progress, Vector3.zero);

                // 砸底冲击反馈
                if (锤头)
                {
                    Vector3 slamFace = 锤头.position + transform.TransformDirection(dir) * (锤头尺寸.z * 0.5f);
                    CombatVfx.Burst(slamFace, new Color(1f, 0.55f, 0.12f), 14, 0.11f);
                }
                PlayClip("Impact", 0.95f, 0.52f);

                // 3. 砸底停顿
                CurrentStage = Stage.砸底停顿;
                UpdateLamp(0.35f);
                if (砸底停顿 > 0f) yield return new WaitForSeconds(砸底停顿);

                // 4. 收回阶段：平滑返回起点
                CurrentStage = Stage.收回;
                UpdateLamp(0.1f);
                PlayClip("Door", 0.42f, 0.85f);
                float retElapsed = 0f;
                float retDur = Mathf.Max(0.1f, 收回时长);
                while (retElapsed < retDur)
                {
                    retElapsed += Time.deltaTime;
                    float u = Mathf.Clamp01(retElapsed / retDur);
                    progress = Mathf.Lerp(行程距离, 0f, Mathf.SmoothStep(0f, 1f, u));
                    ApplyHeadPose(progress, Vector3.zero);
                    yield return null;
                }
                progress = 0f;
                ApplyHeadPose(0f, Vector3.zero);

                CurrentStage = Stage.待机;
                UpdateLamp(0f);
                if (循环间隔 > 0f) yield return new WaitForSeconds(循环间隔);
                else yield return null;
            }
        }

        void Update()
        {
            if(Application.isPlaying && Time.timeScale<=0)return;
            if (!Application.isPlaying)
            {
                SyncGeometry();
                return;
            }
            CheckPlayerHit();
            if (锤头)
            {
                prevHeadWorldPos = 锤头.position;
                hasPrevHeadWorldPos = true;
            }
        }

        void CheckPlayerHit()
        {
            if (!锤头 || Time.time < nextHitTime) return;
            if (CurrentStage == Stage.待机 || CurrentStage == Stage.蓄力) return;
            if (仅猛砸阶段判定 && CurrentStage != Stage.猛砸) return;

            var player = Hunter.Current;
            if (!player || player.health <= 0) return;

            var cc = player.GetComponent<CharacterController>();
            float radius = cc ? cc.radius : 0.34f;
            float height = cc ? cc.height : 1.8f;

            Vector3 pad = new Vector3(
                AxisPad(锤头.TransformVector(Vector3.right), radius, 0.05f),
                AxisPad(锤头.TransformVector(Vector3.up), radius, 0.05f),
                AxisPad(锤头.TransformVector(Vector3.forward), radius, 0.05f));
            Vector3 half = 锤头尺寸 * 0.5f + pad;
            Vector3 sweepWorld = hasPrevHeadWorldPos ? 锤头.position - prevHeadWorldPos : Vector3.zero;
            bool ProbeSwept(Vector3 worldPt)
            {
                Vector3 endLocal = 锤头.InverseTransformPoint(worldPt);
                if (sweepWorld.sqrMagnitude < 1e-6f) return Inside(endLocal, half);
                Vector3 startLocal = 锤头.InverseTransformPoint(worldPt + sweepWorld);
                return SegmentIntersectsBox(startLocal, endLocal, half);
            }

            bool hit = ProbeSwept(player.transform.position + Vector3.up * 0.3f)
                || ProbeSwept(player.transform.position + Vector3.up * (height * 0.55f))
                || ProbeSwept(player.transform.position + Vector3.up * (height - 0.25f));
            if (!hit) return;

            nextHitTime = Time.time + 命中冷却;
            CombatVfx.Burst(player.transform.position + Vector3.up * 0.9f, new Color(1f, 0.28f, 0.08f), 18, 0.13f);
            if (一击必杀)
            {
                player.Kill("被移动锤碾压");
            }
            else
            {
                Vector3 axisWorld = transform.TransformDirection(Axis);
                Vector3 knockDir = CurrentStage == Stage.收回 ? -axisWorld : axisWorld;
                Vector3 horizontalKnock = new Vector3(knockDir.x, 0f, knockDir.z);
                if (CurrentStage == Stage.砸底停顿 || horizontalKnock.sqrMagnitude < 1e-4f)
                {
                    Vector3 away = player.transform.position - 锤头.position;
                    away.y = 0f;
                    if (away.sqrMagnitude > 1e-4f) knockDir = away.normalized;
                }
                player.Hit(撞击伤害, -1, Shot.近战, knockDir);
                player.ApplyKnockback(knockDir, 击退力度, 0.28f);
            }
        }

        static float AxisPad(Vector3 worldAxis, float radius, float verticalPad)
        {
            float len = worldAxis.magnitude;
            if (len < 1e-4f) return radius;
            Vector3 n = worldAxis / len;
            float uy = Mathf.Abs(n.y);
            float uh = Mathf.Sqrt(Mathf.Max(0f, 1f - uy * uy));
            return (radius * uh + verticalPad * uy) / len;
        }

        static bool Inside(Vector3 p, Vector3 half) =>
            Mathf.Abs(p.x) <= half.x && Mathf.Abs(p.y) <= half.y && Mathf.Abs(p.z) <= half.z;

        static bool SegmentIntersectsBox(Vector3 a, Vector3 b, Vector3 half)
        {
            float tMin = 0f, tMax = 1f;
            Vector3 d = b - a;
            for (int axis = 0; axis < 3; axis++)
            {
                float av = a[axis], dv = d[axis], h = half[axis];
                if (Mathf.Abs(dv) < 1e-6f)
                {
                    if (av < -h || av > h) return false;
                }
                else
                {
                    float inv = 1f / dv;
                    float t1 = (-h - av) * inv;
                    float t2 = (h - av) * inv;
                    if (t1 > t2) (t1, t2) = (t2, t1);
                    tMin = Mathf.Max(tMin, t1);
                    tMax = Mathf.Min(tMax, t2);
                    if (tMin > tMax) return false;
                }
            }
            return true;
        }

        void OnDrawGizmos()
        {
            Vector3 dir = Axis;
            Vector3 start = transform.position;
            Vector3 end = transform.TransformPoint(dir * 行程距离);
            Quaternion rot = transform.rotation * Quaternion.LookRotation(dir, Mathf.Abs(dir.y) > 0.95f ? Vector3.forward : Vector3.up);

            Gizmos.color = new Color(1f, 0.72f, 0.12f, 0.85f);
            Gizmos.DrawLine(start, end);

            Matrix4x4 prev = Gizmos.matrix;
            Gizmos.matrix = Matrix4x4.TRS(start, rot, Vector3.one);
            Gizmos.color = new Color(0.25f, 0.9f, 0.45f, 0.55f);
            Gizmos.DrawWireCube(Vector3.zero, 锤头尺寸);

            Gizmos.matrix = Matrix4x4.TRS(end, rot, Vector3.one);
            Gizmos.color = new Color(1f, 0.2f, 0.15f, 0.85f);
            Gizmos.DrawWireCube(Vector3.zero, 锤头尺寸);
            Gizmos.matrix = prev;
        }
    }
}
