using System;
using System.Collections.Generic;
using UnityEngine;

namespace DarkWoods
{
    // 每个街区子场景的根物体。原始内容放在「街区内容」下，放置特殊区域时整组停用，移除特殊区域后恢复。
    [DisallowMultipleComponent]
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

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() { All.Remove(this); }

        void OnDrawGizmos()
        {
            var c = Center;
            float h = HarbourGrid.BlockHalf;
            Gizmos.color = new Color(.35f, .85f, 1f, .55f);
            Gizmos.DrawWireCube(c + Vector3.up * 1.5f, new Vector3(h * 2, 3, h * 2));
            if (测试出生点)
            {
                Gizmos.color = new Color(.3f, 1f, .45f, .9f);
                Gizmos.DrawWireSphere(测试出生点.position + Vector3.up * .9f, .5f);
                Gizmos.DrawLine(测试出生点.position + Vector3.up * .9f, 测试出生点.position + Vector3.up * .9f + 测试出生点.forward * 2);
            }
        }
    }
}
