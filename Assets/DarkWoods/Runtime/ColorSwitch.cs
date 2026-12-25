using UnityEngine;

namespace DarkWoods
{
    [AddComponentMenu("DarkWoods/射击颜色按钮")]
    public class ColorSwitch : ColorMechanism
    {
        [Tooltip("从层级窗口拖入同色的门。一次命中会同时触发所有绑定门。")]
        public ColorGate[] 绑定门 = System.Array.Empty<ColorGate>();
        [Tooltip("可选：拖入要控制的升降梯（也可直接在升降梯的「绑定按钮」列表里拖入本按钮，两边任配其一即可）。")]
        public Elevator[] 绑定升降梯 = System.Array.Empty<Elevator>();

        public bool Shoot(int gunColor)
        {
            if (!isActiveAndEnabled || gunColor != (int)颜色) return false;
            if (!SonnySignals.AllowSwitch(Hunter.Current,this)) return false;
            bool activated = false;

            if (绑定门 != null)
            {
                foreach (var gate in 绑定门)
                    if (gate && gate.gameObject.scene == gameObject.scene && gate.TryOpen(颜色))
                        activated = true;
            }

            var triggeredElevators = new System.Collections.Generic.HashSet<Elevator>();
            if (绑定升降梯 != null)
            {
                foreach (var elev in 绑定升降梯)
                {
                    if (!elev || elev.gameObject.scene != gameObject.scene || !triggeredElevators.Add(elev)) continue;
                    if (elev.TriggerByButton()) activated = true;
                }
            }

            foreach (var elev in FindObjectsByType<Elevator>(FindObjectsSortMode.None))
            {
                if (!elev || elev.gameObject.scene != gameObject.scene || !elev.IsBoundTo(this)) continue;
                if (!triggeredElevators.Add(elev)) continue;
                if (elev.TriggerByButton()) activated = true;
            }

            return activated;
        }
    }
}
