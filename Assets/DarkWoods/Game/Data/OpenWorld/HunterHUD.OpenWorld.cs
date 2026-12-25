using UnityEngine.UIElements;

namespace DarkWoods
{
    public partial class HunterHUD
    {
        // 过场与全屏地图打开时隐藏战斗 HUD。
        internal void SetCinematic(bool on)
        {
            if (document && document.rootVisualElement != null)
                document.rootVisualElement.style.display = on ? DisplayStyle.None : DisplayStyle.Flex;
        }
    }
}
