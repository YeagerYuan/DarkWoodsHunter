using System.Collections.Generic;
using UnityEngine;

namespace DarkWoods
{
    public enum HarbourTaskKind { 一般任务, 首领 }

    // 地图上的任务点：黄色为一般任务，红色为首领。圆圈半径默认约等于一栋楼在地图上的大小。
    public sealed class HarbourTask : MonoBehaviour
    {
        public HarbourTaskKind 类型;
        public string 标题 = "未命名任务";
        [TextArea(2, 5)] public string 描述;
        [Min(5)] public float 半径 = 30;
        [Tooltip("留空时按场景与物体名生成。通关等进度按此记录。")] public string 任务ID;
        public bool 完成;

        public static readonly List<HarbourTask> All = new();
        public static HarbourTask Tracked { get; private set; }
        public string Id => string.IsNullOrEmpty(任务ID) ? gameObject.scene.name + "/" + name : 任务ID;
        public Vector3 Center => transform.position;
        public Color Tint => 完成 ? new Color(.55f, .55f, .52f) : 类型 == HarbourTaskKind.首领 ? new Color(.86f, .16f, .12f) : new Color(.93f, .71f, .12f);

        void OnEnable()
        {
            if (!All.Contains(this)) All.Add(this);
            if (HarbourProgress.IsDone(Id)) 完成 = true;
            if (!Tracked && HarbourProgress.TrackedId == Id && !完成) Tracked = this;
        }

        void OnDisable()
        {
            All.Remove(this);
            if (Tracked == this) Tracked = null;
        }

        public void Complete()
        {
            完成 = true;
            HarbourProgress.Mark(Id);
            if (Tracked == this) Track(null);
        }

        public static void Track(HarbourTask task)
        {
            Tracked = task && !task.完成 ? task : null;
            HarbourProgress.TrackedId = Tracked ? Tracked.Id : null;
        }

        void OnDrawGizmos()
        {
            Gizmos.color = Tint;
            var c = transform.position + Vector3.up * .4f;
            const int n = 48;
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2 / n, b = (i + 1) * Mathf.PI * 2 / n;
                Gizmos.DrawLine(c + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 半径, c + new Vector3(Mathf.Cos(b), 0, Mathf.Sin(b)) * 半径);
            }
        }
    }

    // 本次游玩期间的进度（跨场景保留，退出游戏后清空；持久存档接入后再写盘）。
    public static class HarbourProgress
    {
        static readonly HashSet<string> done = new();
        public static string TrackedId;
        public static bool IsDone(string id) => !string.IsNullOrEmpty(id) && done.Contains(id);
        public static void Mark(string id) { if (!string.IsNullOrEmpty(id)) done.Add(id); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { done.Clear(); TrackedId = null; }
    }
}
