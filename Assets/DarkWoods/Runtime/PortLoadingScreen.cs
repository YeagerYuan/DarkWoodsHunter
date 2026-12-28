using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace DarkWoods
{
    [AddComponentMenu("")]
    internal sealed class PortLoadingScreen : MonoBehaviour
    {
        static PortLoadingScreen current;
        internal static bool Active => current;
        PanelSettings panel;
        Texture2D shade;
        Label percent, status;
        VisualElement meter;
        AsyncOperation operation;
        int displayed = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetScreen() => current = null;

        internal static void Begin()
        {
            var go = new GameObject("修普诺斯港 · 载入");
            DontDestroyOnLoad(go);
            try
            {
                current = go.AddComponent<PortLoadingScreen>();
                current.Build();
                current.operation = SceneManager.LoadSceneAsync(ChapterEntry.PortPath, LoadSceneMode.Single)
                    ?? throw new InvalidOperationException("无法加载修普诺斯港。");
                current.operation.allowSceneActivation = false;
                current.StartCoroutine(current.Track());
            }
            catch
            {
                Destroy(go);
                throw;
            }
        }

        IEnumerator Track()
        {
            // Present the cover even on a warm cache. Unity reports 0.9 until activation.
            yield return null;
            while (!operation.isDone)
            {
                ShowProgress(Mathf.FloorToInt(operation.progress * 100));
                if (operation.progress >= .9f) operation.allowSceneActivation = true;
                yield return null;
            }
            ShowProgress(100);
            yield return null;
            Destroy(gameObject);
        }

        void ShowProgress(int value)
        {
            if (value == displayed) return;
            displayed = value;
            percent.text = value + "%";
            status.text = value == 100 ? "记忆体同步完成" : "正在同步记忆体数据……";
            meter.MarkDirtyRepaint();
        }

        void Build()
        {
            panel = Instantiate(Resources.Load<PanelSettings>("DarkWoodsUI/CombatPanel"));
            panel.sortingOrder = 32000;
            panel.referenceResolution = new Vector2Int(1344, 756);
            panel.screenMatchMode = PanelScreenMatchMode.Expand;
            var document = gameObject.AddComponent<UIDocument>();
            document.panelSettings = panel;
            var root = document.rootVisualElement;
            root.style.flexGrow = 1;
            root.style.backgroundColor = EndflowerUI.Obsidian;
            root.style.unityFontDefinition = FontDefinition.FromFont(HunterHUD.UiFont);
            var settings = Resources.Load<CampaignSettings>(nameof(CampaignSettings));
            var art = settings && settings.入港插画 ? settings.入港插画 : Resources.Load<Texture2D>("HypnosTitle");
            if (art) root.style.backgroundImage = new StyleBackground(art);
            root.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center);
            root.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Center);
            root.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);

            // The lower vignette belongs to the overlay so even bright replacement art stays legible.
            shade = new Texture2D(1, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int i = 0; i < 64; i++)
                shade.SetPixel(0, i, new Color(.02f, .02f, .018f, .94f * (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(9, 63, i)))));
            shade.Apply(false, true);
            var veil = new VisualElement();
            root.Add(veil);
            veil.style.position = Position.Absolute;
            veil.style.left = veil.style.right = veil.style.bottom = 0;
            veil.style.height = 260;
            veil.style.backgroundImage = new StyleBackground(shade);
            var trim = new VisualElement();
            root.Add(trim);
            trim.StretchToParentSize();
            trim.generateVisualContent += ctx =>
                EndflowerUI.DrawCornerSquares(ctx.painter2D, EndflowerUI.Box(trim), 29, 13, 1);

            var crest = new VisualElement();
            root.Add(crest);
            crest.style.position = Position.Absolute;
            crest.style.left = 63;
            crest.style.bottom = 52;
            crest.style.width = crest.style.height = 72;
            crest.style.backgroundImage = new StyleBackground(EndflowerUI.OrchidCrest);

            Label Caption(string text, int size, int bottom, int inset, bool right = false)
            {
                var label = new Label(text);
                root.Add(label);
                var s = label.style;
                s.position = Position.Absolute;
                s.bottom = bottom;
                if (right) s.right = inset;
                else s.left = inset;
                s.fontSize = size;
                s.color = EndflowerUI.Ivory;
                s.unityTextAlign = right ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
                return label;
            }
            var title = Caption("修普诺斯港", 32, 74, 142);
            EndflowerUI.ApplySerif(title);
            Caption("HYPNOS PORT", 15, 55, 143).style.color = EndflowerUI.IvorySoft;
            status = Caption("", 17, 28, 143);
            Caption("LOADING", 24, 57, 146, true);
            percent = Caption("", 24, 57, 68, true);
            meter = new VisualElement();
            root.Add(meter);
            meter.style.position = Position.Absolute;
            meter.style.right = 52;
            meter.style.bottom = 38;
            meter.style.width = 472;
            meter.style.height = 26;
            meter.generateVisualContent += DrawMeter;
            var rule = new VisualElement();
            meter.Add(rule);
            rule.style.position = Position.Absolute;
            rule.style.left = rule.style.right = 18;
            rule.style.bottom = 2;
            rule.style.height = 2;
            rule.style.backgroundImage = new StyleBackground(EndflowerUI.GradientRule);
            ShowProgress(0);
        }

        void DrawMeter(MeshGenerationContext context)
        {
            var painter = context.painter2D;
            var ivory = EndflowerUI.Ivory;
            float width = meter.contentRect.width;
            EndflowerUI.Diamond(painter, new Vector2(6, 9), 5, ivory);
            EndflowerUI.Diamond(painter, new Vector2(width - 6, 9), 5, ivory);
            EndflowerUI.RectFill(painter, 18, 5, width - 36, 8, EndflowerUI.IvorySoft);
            EndflowerUI.RectFill(painter, 19, 6, width - 38, 6, EndflowerUI.Obsidian);
            if (displayed > 0)
                EndflowerUI.RectFill(painter, 19, 6, (width - 38) * displayed / 100f, 6, ivory);
        }

        void OnDestroy()
        {
            if (current == this) current = null;
            if (operation != null && !operation.isDone) operation.allowSceneActivation = true;
            if (shade) Destroy(shade);
            if (panel) Destroy(panel);
        }
    }
}
