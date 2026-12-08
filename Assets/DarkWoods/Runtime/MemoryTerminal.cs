using System.Collections.Generic;
using UnityEngine;

namespace DarkWoods
{
    [AddComponentMenu("DarkWoods/记忆体电脑")]
    public class MemoryTerminal : MonoBehaviour
    {
        [Tooltip("可拖入空物体指定玩家复活的位置和面向。")]
        public Transform 复活位置;
        [Min(.1f)] public float 交互距离 = 2.25f;
        public Renderer 屏幕;
        static readonly List<MemoryTerminal> terminals = new();

        void OnEnable() => terminals.Add(this);
        void OnDisable() => terminals.Remove(this);

        internal static MemoryTerminal Nearby(Hunter player)
        {
            MemoryTerminal best = null;
            float distance = float.PositiveInfinity;
            foreach (var terminal in terminals)
            {
                if (!terminal || terminal.gameObject.scene != player.gameObject.scene) continue;
                var point = terminal.屏幕 ? terminal.屏幕.bounds.center : terminal.transform.position + Vector3.up;
                var delta = point - player.eye.transform.position;
                if (delta.sqrMagnitude > terminal.交互距离 * terminal.交互距离 || delta.sqrMagnitude >= distance) continue;
                if (Physics.Linecast(player.eye.transform.position, point, out var hit, -1, QueryTriggerInteraction.Ignore)
                    && !hit.transform.IsChildOf(terminal.transform) && !hit.transform.IsChildOf(player.transform)) continue;
                best = terminal;
                distance = delta.sqrMagnitude;
            }
            return best;
        }

        internal void Upload(Hunter player)
        {
            var marker = 复活位置;
            Vector3 point = marker ? marker.position : transform.position + transform.forward * 1.25f;
            if (Physics.Raycast(point + Vector3.up * .25f, Vector3.down, out var ground, 1.5f, -1, QueryTriggerInteraction.Ignore)
                && !ground.transform.IsChildOf(transform))
                point = ground.point + Vector3.up * .03f;
            Quaternion rotation = Quaternion.Euler(0, marker ? marker.eulerAngles.y : transform.eulerAngles.y, 0);
            player.SetCheckpoint(point, rotation);
            if (屏幕) CombatVfx.Emission(屏幕, new Color(.13f, .95f, .6f), 1.7f);
            player.Notice("记忆体上传成功");
        }
    }
}
