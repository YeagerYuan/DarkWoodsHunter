using System;
using System.Collections.Generic;
using UnityEngine;

namespace DarkWoods
{
    [CreateAssetMenu(fileName = "灰潮港区域目录", menuName = "DarkWoods/灰潮港区域目录")]
    public sealed class HarbourRegionCatalog : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            public int 列, 行;
            public string 场景路径;
            public bool 禁止特殊区域;
            public string 禁止原因;
            public SpecialZoneDefinition 特殊区域;
            public Vector3 测试出生点;
            public float 测试朝向;
            public string Key => HarbourGrid.Key(列, 行);
        }

        public string 主场景路径 = "Assets/DarkWoods/Game/Scenes/灰潮港.unity";
        public List<Entry> 街区 = new();

        public Entry Find(int col, int row) => 街区.Find(e => e.列 == col && e.行 == row);
        public Entry Find(string scenePath) => 街区.Find(e => e.场景路径 == scenePath);
    }
}
