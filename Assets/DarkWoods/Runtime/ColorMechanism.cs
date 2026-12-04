using UnityEngine;

namespace DarkWoods
{
    public enum GateColor { 红色, 蓝色 }

    [ExecuteAlways]
    public abstract class ColorMechanism : MonoBehaviour
    {
        public GateColor 颜色;
        [SerializeField, HideInInspector] Renderer[] 色标;
        int painted = -1;

        protected virtual void OnEnable() => Paint();
        protected void OnValidate() => painted = -1;

        void Update()
        {
            if (painted != (int)颜色) Paint();
        }

        void Paint()
        {
            painted = (int)颜色;
            if (色标 == null) return;
            foreach (var stripe in 色标) Effects.Tint(stripe, Effects.Polar(painted));
        }
    }
}
