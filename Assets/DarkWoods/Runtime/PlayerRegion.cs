using UnityEngine;
using UnityEngine.Events;

namespace DarkWoods
{
    [AddComponentMenu("DarkWoods/位置触发点")]
    public class PlayerRegion : MonoBehaviour
    {
        public Vector3 区域大小 = new Vector3(4, 3, 4);
        public UnityEvent 玩家进入 = new UnityEvent();
        public event System.Action Entered;
        bool inside;

        void Update()
        {
            var h = Hunter.Current;
            if (!h || h.gameObject.scene != gameObject.scene) return;
            var p = transform.InverseTransformPoint(h.transform.position + Vector3.up * .45f);
            var half = 区域大小 * .5f;
            bool now = Mathf.Abs(p.x) <= half.x && Mathf.Abs(p.y) <= half.y && Mathf.Abs(p.z) <= half.z;
            if (now && !inside) { Entered?.Invoke(); 玩家进入.Invoke(); }
            inside = now;
        }

        void OnDisable() => inside = false;
        void OnValidate() => 区域大小 = Vector3.Max(Vector3.one * .05f, 区域大小);
        void OnDrawGizmos()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(.15f, .85f, 1, .12f);
            Gizmos.DrawCube(Vector3.zero, 区域大小);
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireCube(Vector3.zero, 区域大小);
        }
    }
}
