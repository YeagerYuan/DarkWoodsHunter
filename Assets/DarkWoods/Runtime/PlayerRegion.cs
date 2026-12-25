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
        internal bool IsInside => inside;

        void Update()
        {
            if(Time.timeScale<=0)return;
            var h = Hunter.Current;
            if (!h || !HarbourWorld.SameWorld(h.gameObject, gameObject)) return;
            bool now = ContainsPlayer(h.transform.position);
            bool entered = now && !inside;
            inside = now;
            if (entered) { Entered?.Invoke(); 玩家进入.Invoke(); }
        }

        public bool ContainsPlayer(Vector3 feet)
        {
            var p = transform.InverseTransformPoint(feet + Vector3.up * .45f);
            return new Bounds(Vector3.zero, 区域大小).Contains(p);
        }

        public void ResetInside() => inside = false;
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
