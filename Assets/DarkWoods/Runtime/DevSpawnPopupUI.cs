#if UNITY_EDITOR || DEVELOPMENT_BUILD
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace DarkWoods
{
    public class DevSpawnPopupUI : MonoBehaviour
    {
        GameObject panel; RectTransform list; Text status; Font font; DevDebugController dev;
        public bool Open => panel && panel.activeSelf;
        static RectTransform Rect(string name, Transform parent)
        {
            var t = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>(); t.SetParent(parent, false); return t;
        }
        static void Place(RectTransform r, Vector2 a, Vector2 b, Vector2 min, Vector2 max)
        {
            r.anchorMin = a; r.anchorMax = b; r.offsetMin = min; r.offsetMax = max;
        }
        Text Caption(Transform parent, string value)
        {
            var t = Rect(value, parent); Place(t, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var label = t.gameObject.AddComponent<Text>(); label.font = font; label.fontSize = 18; label.text = value;
            label.color = EndflowerUI.Ivory; label.alignment = TextAnchor.MiddleCenter; label.raycastTarget = false; return label;
        }
        public void Init(DevDebugController controller)
        {
            dev = controller; font = HunterHUD.UiFont;
            var c = Rect("开发者传送与读数", transform); var cv = c.gameObject.AddComponent<Canvas>(); cv.renderMode = RenderMode.ScreenSpaceOverlay; cv.sortingOrder = 20;
            var scale = c.gameObject.AddComponent<CanvasScaler>(); scale.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scale.referenceResolution = new Vector2(1280, 720); scale.matchWidthOrHeight = .5f;
            c.gameObject.AddComponent<GraphicRaycaster>();
            var p = Rect("出生点列表", c); panel = p.gameObject; Place(p, Vector2.one * .5f, Vector2.one * .5f, new Vector2(-216, -180), new Vector2(216, 180));
            p.gameObject.AddComponent<Image>().color = EndflowerUI.ObsidianPanel;
            var rail = Rect("竖轨", p); Place(rail, Vector2.zero, Vector2.up, new Vector2(-6, 0), new Vector2(-3, 0));
            rail.gameObject.AddComponent<Image>().color = EndflowerUI.Ivory;
            var title = Caption(p, "选择出生点   /   T 或 Esc 关闭"); Place(title.rectTransform, Vector2.up, Vector2.one, new Vector2(0, -50), Vector2.zero);
            var view = Rect("可滚动区域", p); Place(view, Vector2.zero, Vector2.one, new Vector2(14, 14), new Vector2(-14, -52)); view.gameObject.AddComponent<RectMask2D>();
            var scroll = view.gameObject.AddComponent<ScrollRect>(); scroll.viewport = view; scroll.horizontal = false; scroll.movementType = ScrollRect.MovementType.Clamped;
            list = Rect("位置", view); list.anchorMin = Vector2.up; list.anchorMax = Vector2.one; list.pivot = Vector2.up; list.sizeDelta = Vector2.zero; scroll.content = list;
            status = Caption(c, ""); Place(status.rectTransform, Vector2.up, Vector2.up, new Vector2(16, -92), new Vector2(580, -12)); status.alignment = TextAnchor.UpperLeft;
            panel.SetActive(false);
        }
        public void SetOpen(bool on)
        {
            panel.SetActive(on); if (!on) return;
            if (!EventSystem.current) { var es = new GameObject("调试界面输入", typeof(EventSystem), typeof(InputSystemUIInputModule)); es.transform.SetParent(transform, false); }
            foreach (Transform child in list) { child.gameObject.SetActive(false); Destroy(child.gameObject); }
            list.sizeDelta = new Vector2(0, Mathf.Max(1, dev.Count) * 42); list.anchoredPosition = Vector2.zero;
            if (dev.Count == 0) Caption(list, "本关尚未摆放调试出生点");
            for (int i = 0; i < dev.Count; i++)
            {
                int index = i;
                var r = Rect(dev.Label(i), list); Place(r, Vector2.up, Vector2.one, new Vector2(0, -42 * (i + 1) + 2), new Vector2(0, -42 * i));
                r.gameObject.AddComponent<Image>().color = EndflowerUI.ObsidianCell;
                var b = r.gameObject.AddComponent<Button>(); b.onClick.AddListener(() => dev.Teleport(index));
                Caption(r, dev.Label(i));
            }
        }
        public void Status(string text) { status.text = text; }
    }
}
#endif
