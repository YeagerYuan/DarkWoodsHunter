using System;
using System.Collections.Generic;
using UnityEngine;

namespace DarkWoods
{
    // 每个街区子场景的根物体。原始内容放在「街区内容」下，放置特殊区域时整组停用，移除特殊区域后恢复。
    [DisallowMultipleComponent, DefaultExecutionOrder(-300)]
    public sealed class HarbourRegion : MonoBehaviour
    {
        [Min(0)] public int 列;
        [Min(0)] public int 行;
        public Transform 街区内容;
        public Transform 测试出生点;
        public Transform 特殊区域位;
        [TextArea] public string 备注;

        public static readonly List<HarbourRegion> All = new();
        public string Key => HarbourGrid.Key(列, 行);
        public Vector3 Center => HarbourGrid.BlockCenter(列, 行);

        void Awake()
        {
            // A detail reload only supplies fresh mesh references. Keep the original gameplay
            // hierarchy alive and never register duplicate breakables, tasks or physics bodies.
            if (HarbourWorld.Instance && HarbourWorld.Instance.IsDetailDonor(this)) gameObject.SetActive(false);
        }

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() { All.Remove(this); }

        void OnDrawGizmos()
        {
            var plot = HarbourGrid.Plot(列, 行);
            var c = new Vector3(plot.center.x, 0, plot.center.y);
            Gizmos.color = new Color(.35f, .85f, 1f, .55f);
            Gizmos.DrawWireCube(c + Vector3.up * 1.5f, new Vector3(plot.width, 3, plot.height));
            if (测试出生点)
            {
                Gizmos.color = new Color(.3f, 1f, .45f, .9f);
                Gizmos.DrawWireSphere(测试出生点.position + Vector3.up * .9f, .5f);
                Gizmos.DrawLine(测试出生点.position + Vector3.up * .9f, 测试出生点.position + Vector3.up * .9f + 测试出生点.forward * 2);
            }
        }
    }
}
