using System;
using System.Collections.Generic;
using UnityEngine;

namespace DarkWoods
{
    [DisallowMultipleComponent, AddComponentMenu("DarkWoods/升降梯")]
    public class Elevator : MonoBehaviour
    {
        public enum State { 在底部, 上升中, 在顶部, 下降中 }

        [Header("行程与速度")]
        [Tooltip("升降梯从底部到顶部的局部垂直上升高度（米）。停机坪大厦默认 36.04 米。")]
        [Min(0.5f)] public float 上升高度 = 36.04f;
        [Min(0.2f)] public float 上升速度 = 6.5f;
        [Min(0.2f)] public float 下降速度 = 6.5f;

        [Header("载人自动上升")]
        [Tooltip("勾选后，升降梯在底部静止时，玩家走上平台会自动开始上升。")]
        public bool 踏上自动上升 = true;
        [Min(0f), Tooltip("玩家踏上平台后延迟几秒开始上升，避免擦边误触发。")]
        public float 踏上启动延迟 = 0.18f;

        [Header("配套颜色按钮（支持多按钮，红/蓝均可）")]
        [Tooltip("可绑定多个红色或蓝色按钮。按钮触发时：在顶部则缓降，在底部则缓升，在运行中间态则忽略。")]
        public List<ColorSwitch> 绑定按钮 = new();

        [Header("结构引用")]
        public Transform 移动平台;
        public Renderer 状态灯;
        [Tooltip("平台有效站立与穿人检测的局部水平尺寸（宽 X、厚 Y、深 Z）。")]
        public Vector3 平台尺寸 = new Vector3(3.6f, 0.34f, 3.6f);

        public event Action ReachedTop, ReachedBottom;

        public State CurrentState
        {
            get
            {
                if (progress <= 0.0001f && targetProgress <= 0.0001f) return State.在底部;
                if (progress >= 0.9999f && targetProgress >= 0.9999f) return State.在顶部;
                return targetProgress > progress ? State.上升中 : State.下降中;
            }
        }

        public bool IsMoving => progress > 0.0001f && progress < 0.9999f || !Mathf.Approximately(progress, targetProgress);

        Vector3 baseLocalPos;
        float progress;         // 0 = 底部, 1 = 顶部
        float targetProgress;   // 0 或 1
        float standTimer;
        Collider[] platformColliders;
        bool ignoringPlayer;
        CharacterController ignoredMotor;
        AudioSource driveAudio;
        MaterialPropertyBlock lampBlock;

        Transform Platform => 移动平台 ? 移动平台 : transform;

        void Awake()
        {
            baseLocalPos = Platform.localPosition;
            platformColliders = Platform.GetComponentsInChildren<Collider>(true);
            SyncLamp();
        }

        void OnDisable()
        {
            if (driveAudio) driveAudio.Stop();
            RestorePlayerCollision();
        }

        /// <summary>
        /// 由配套红色/蓝色按钮触发：
        /// 在顶部 -> 慢慢降下来；在底部 -> 慢慢上升；在中间态 -> 忽略不管。
        /// </summary>
        public bool TriggerByButton()
        {
            if (!isActiveAndEnabled) return false;
            var state = CurrentState;
            if (state == State.上升中 || state == State.下降中) return false;

            if (state == State.在顶部)
            {
                targetProgress = 0f;
                return true;
            }
            if (state == State.在底部)
            {
                targetProgress = 1f;
                return true;
            }
            return false;
        }

        public bool IsBoundTo(ColorSwitch sw) => sw && 绑定按钮 != null && 绑定按钮.Contains(sw);

        void Update()
        {
            var player = Hunter.Current;
            var motor = player ? player.GetComponent<CharacterController>() : null;

            bool standingOnTop = player && player.health > 0 && IsPlayerStandingOnPlatform(player);

            // 1. 在底部时，玩家走上升降梯自动触发上升
            if (踏上自动上升 && CurrentState == State.在底部)
            {
                if (standingOnTop)
                {
                    standTimer += Time.deltaTime;
                    if (standTimer >= 踏上启动延迟)
                    {
                        targetProgress = 1f;
                        standTimer = 0f;
                    }
                }
                else
                {
                    standTimer = 0f;
                }
            }
            else
            {
                standTimer = 0f;
            }

            // 2. 计算本帧垂直运动
            bool moving = !Mathf.Approximately(progress, targetProgress);
            bool descending = targetProgress < progress;

            // 3. 下降穿人保护：若正在下降且玩家位于平台下方或与平台重叠（而非站在顶面上），临时忽略碰撞让升降梯无伤穿过玩家
            UpdatePassThrough(player, motor, descending, standingOnTop);

            if (moving)
            {
                float height = Mathf.Max(0.5f, 上升高度);
                float speed = targetProgress > progress ? Mathf.Max(0.2f, 上升速度) : Mathf.Max(0.2f, 下降速度);
                float step = (speed / height) * Time.deltaTime;
                float prevProgress = progress;
                progress = Mathf.MoveTowards(progress, targetProgress, step);

                Vector3 prevWorldPos = Platform.position;
                Platform.localPosition = baseLocalPos + Vector3.up * (progress * height);
                Vector3 worldDelta = Platform.position - prevWorldPos;

                // 玩家稳稳站在平台顶面时，同步携带玩家平滑上下（不抖动、不漏脚）
                if (standingOnTop && !ignoringPlayer && motor && motor.enabled && worldDelta.sqrMagnitude > 0f)
                {
                    motor.Move(worldDelta);
                }

                DriveSound(true);
                if (progress >= 1f && prevProgress < 1f)
                {
                    DriveSound(false);
                    ReachedTop?.Invoke();
                }
                else if (progress <= 0f && prevProgress > 0f)
                {
                    DriveSound(false);
                    ReachedBottom?.Invoke();
                }
            }
            else
            {
                DriveSound(false);
            }

            SyncLamp();
        }

        bool IsPlayerStandingOnPlatform(Hunter player)
        {
            Vector3 localFeet = Platform.InverseTransformPoint(player.transform.position);
            float halfX = 平台尺寸.x * 0.5f + 0.12f;
            float halfZ = 平台尺寸.z * 0.5f + 0.12f;
            float topY = 平台尺寸.y;
            return Mathf.Abs(localFeet.x) <= halfX &&
                   Mathf.Abs(localFeet.z) <= halfZ &&
                   localFeet.y >= topY - 0.35f &&
                   localFeet.y <= topY + 0.55f;
        }

        bool IsPlayerUnderOrInsidePlatform(Hunter player, CharacterController motor)
        {
            float radius = motor ? motor.radius : 0.34f;
            float height = motor ? motor.height : 1.8f;
            Vector3 localFeet = Platform.InverseTransformPoint(player.transform.position);
            float halfX = 平台尺寸.x * 0.5f + radius + 0.08f;
            float halfZ = 平台尺寸.z * 0.5f + radius + 0.08f;
            if (Mathf.Abs(localFeet.x) > halfX || Mathf.Abs(localFeet.z) > halfZ) return false;

            float playerBottom = localFeet.y;
            float playerTop = localFeet.y + height;
            // 玩家身体在平台底面之下或与平台厚板相交，且脚不在平台顶面上方
            bool feetBelowTop = playerBottom < 平台尺寸.y - 0.25f;
            bool nearOrOverlapping = playerTop >= -0.95f && playerBottom <= 平台尺寸.y + 0.05f;
            return feetBelowTop && nearOrOverlapping;
        }

        void UpdatePassThrough(Hunter player, CharacterController motor, bool descending, bool standingOnTop)
        {
            if (!player || !motor || platformColliders == null || platformColliders.Length == 0)
            {
                RestorePlayerCollision();
                return;
            }

            bool underOrInside = IsPlayerUnderOrInsidePlatform(player, motor);
            if (descending && !standingOnTop && underOrInside)
            {
                SetPlayerCollisionIgnored(motor, true);
            }
            else if (ignoringPlayer)
            {
                // 持续保持穿透，直到玩家彻底离开平台体积（避免在穿人中途恢复碰撞把玩家卡住或弹飞）
                if (!underOrInside)
                    SetPlayerCollisionIgnored(motor, false);
            }
        }

        void SetPlayerCollisionIgnored(CharacterController motor, bool ignore)
        {
            if (ignoringPlayer == ignore && ignoredMotor == motor) return;
            if (!ignore)
            {
                RestorePlayerCollision();
                return;
            }
            ignoredMotor = motor;
            ignoringPlayer = true;
            foreach (var col in platformColliders)
                if (col) Physics.IgnoreCollision(motor, col, true);
        }

        void RestorePlayerCollision()
        {
            if (!ignoringPlayer) return;
            if (ignoredMotor && platformColliders != null)
            {
                foreach (var col in platformColliders)
                    if (col) Physics.IgnoreCollision(ignoredMotor, col, false);
            }
            ignoringPlayer = false;
            ignoredMotor = null;
        }

        void DriveSound(bool playing)
        {
            if (!driveAudio && playing)
            {
                driveAudio = Platform.gameObject.AddComponent<AudioSource>();
                driveAudio.playOnAwake = false;
                driveAudio.loop = true;
                driveAudio.spatialBlend = 1f;
                driveAudio.minDistance = 3f;
                driveAudio.maxDistance = 24f;
                driveAudio.volume = 0.45f;
                driveAudio.clip = Resources.Load<AudioClip>("FieldAudio/Door");
            }
            if (!driveAudio) return;
            if (!playing) { if (driveAudio.isPlaying) driveAudio.Stop(); }
            else if (!driveAudio.isPlaying && driveAudio.clip) driveAudio.Play();
        }

        void SyncLamp()
        {
            if (!状态灯) return;
            lampBlock ??= new MaterialPropertyBlock();
            状态灯.GetPropertyBlock(lampBlock);
            var st = CurrentState;
            Color c = (st == State.上升中 || st == State.下降中)
                ? new Color(1f, 0.72f, 0.12f)
                : new Color(0.15f, 0.95f, 0.45f);
            lampBlock.SetColor("_BaseColor", c);
            lampBlock.SetColor("_EmissionColor", c * 2.2f);
            状态灯.SetPropertyBlock(lampBlock);
        }

        void OnDrawGizmos()
        {
            Transform plat = Platform;
            Vector3 bottomWorld = Application.isPlaying ? transform.TransformPoint(baseLocalPos) : plat.position;
            Vector3 topWorld = bottomWorld + transform.up * Mathf.Max(0.5f, 上升高度);

            Gizmos.color = new Color(0.2f, 0.85f, 1f, 0.85f);
            Gizmos.DrawLine(bottomWorld, topWorld);

            Matrix4x4 prev = Gizmos.matrix;
            Gizmos.matrix = Matrix4x4.TRS(bottomWorld + transform.up * (平台尺寸.y * 0.5f), transform.rotation, Vector3.one);
            Gizmos.color = new Color(0.2f, 0.9f, 0.45f, 0.45f);
            Gizmos.DrawWireCube(Vector3.zero, 平台尺寸);

            Gizmos.matrix = Matrix4x4.TRS(topWorld + transform.up * (平台尺寸.y * 0.5f), transform.rotation, Vector3.one);
            Gizmos.color = new Color(1f, 0.72f, 0.15f, 0.75f);
            Gizmos.DrawWireCube(Vector3.zero, 平台尺寸);
            Gizmos.matrix = prev;

            if (绑定按钮 != null)
            {
                Gizmos.color = new Color(0.95f, 0.45f, 1f, 0.7f);
                foreach (var sw in 绑定按钮)
                    if (sw) Gizmos.DrawLine(bottomWorld + Vector3.up * 0.5f, sw.transform.position);
            }
        }
    }
}
