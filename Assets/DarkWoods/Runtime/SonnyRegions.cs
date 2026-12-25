using System;
using System.Collections.Generic;
using UnityEngine;

namespace DarkWoods
{
    // 场景引用跟随关卡规则保存，Sonny.asset 只提供默认范围。
    [DisallowMultipleComponent, RequireComponent(typeof(Arena)), AddComponentMenu("")]
    public sealed class SonnyRegions : MonoBehaviour
    {
        [Serializable]
        public class Binding
        {
            public string 事件;
            public PlayerRegion 位置触发点;
        }

        [HideInInspector] public List<Binding> 触发区 = new();

        public PlayerRegion Find(string id)
        {
            foreach (var entry in 触发区)
                if (entry.事件 == id) return entry.位置触发点;
            return null;
        }
    }
}
