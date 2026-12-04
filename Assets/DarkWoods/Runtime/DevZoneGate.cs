using UnityEngine;
using UnityEngine.Events;
namespace DarkWoods
{
    [AddComponentMenu("DarkWoods/区域验证门")]
    public class DevZoneGate : MonoBehaviour
    {
        [Tooltip("覆盖本房间的区域碰撞体")] public Collider 区域;
        public GameObject 门体;
        public UnityEvent 开门事件;
        public event System.Action Opened;
        public bool HasOpened { get; private set; }
        public void Open()
        {
            if (!HasOpened) { HasOpened = true; Opened?.Invoke(); }
            开门事件?.Invoke();
            if (门体) 门体.SetActive(false);
        }
    }
}
