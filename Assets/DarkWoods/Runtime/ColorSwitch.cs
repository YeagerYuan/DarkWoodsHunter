using UnityEngine;

namespace DarkWoods
{
    [AddComponentMenu("DarkWoods/射击颜色按钮")]
    public class ColorSwitch : ColorMechanism
    {
        [Tooltip("从层级窗口拖入同色的门。一次命中会同时触发所有绑定门。")]
        public ColorGate[] 绑定门 = System.Array.Empty<ColorGate>();

        public bool Shoot(int gunColor)
        {
            if (!isActiveAndEnabled || gunColor != (int)颜色 || 绑定门 == null) return false;
            bool activated = false;
            foreach (var gate in 绑定门)
                if (gate && gate.gameObject.scene == gameObject.scene && gate.TryOpen(颜色)) activated = true;
            return activated;
        }
    }
}
