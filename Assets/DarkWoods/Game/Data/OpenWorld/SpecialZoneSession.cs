using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace DarkWoods
{
    // 大世界与战斗关卡之间的切换：过场遮住异步加载，结束后带着背包与生命返回入口。
    public sealed class SpecialZoneSession : MonoBehaviour
    {
        sealed class Snapshot
        {
            public float health, stamina;
            public int slot;
            public int[] selectedCells;
            public List<Stack> items;
        }

        public static bool Busy { get; private set; }
        public static bool Active { get; private set; }
        public static bool ReturnPending { get; private set; }
        public static Vector3 ReturnPosition { get; private set; }
        public static float ReturnYaw { get; private set; }

        static SpecialZoneSession runner;
        static SpecialZoneDefinition zone;
        static string worldScene, combatScene;
        static Snapshot entrySnapshot, carried;
        static bool victory;

        VisualElement veil, titleBox;
        Label title, subtitle;
        Arena arena;
        bool sawBoss, returning;
        float returnAt = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Busy = Active = ReturnPending = victory = false;
            zone = null; worldScene = combatScene = null; entrySnapshot = carried = null; runner = null;
        }

        static SpecialZoneSession Runner()
        {
            if (runner) return runner;
            var go = new GameObject("特殊区域切换");
            DontDestroyOnLoad(go);
            runner = go.AddComponent<SpecialZoneSession>();
            runner.BuildOverlay();
            return runner;
        }

        static Snapshot Capture(Hunter h)
        {
            var sel = new int[3];
            for (int i = 0; i < 3; i++) sel[i] = h.pack.Equipped(i)?.cell ?? -1;
            var s = new Snapshot { health = h.health, stamina = h.stamina, slot = h.slot, selectedCells = sel, items = new List<Stack>() };
            foreach (var it in h.pack.items) s.items.Add(new Stack { kind = it.kind, cell = it.cell, count = it.count, vertical = it.vertical, rounds = it.rounds });
            return s;
        }

        static void Apply(Hunter h, Snapshot s)
        {
            if (!h || s == null) return;
            h.health = Mathf.Clamp(s.health, 1, h.balance.生命上限);
            h.stamina = Mathf.Min(s.stamina, h.balance.体力上限);
            h.pack.items.Clear();
            foreach (var it in s.items) h.pack.items.Add(new Stack { kind = it.kind, cell = it.cell, count = it.count, vertical = it.vertical, rounds = it.rounds });
            if (s.selectedCells != null)
                for (int i = 0; i < 3 && i < s.selectedCells.Length; i++)
                    if (s.selectedCells[i] >= 0) h.pack.ChooseCell(i, s.selectedCells[i]);
            h.SyncGuns();
            h.RestoreSlotSilent(s.slot);
        }

        public static void Enter(SpecialZoneEntrance entrance, Hunter h)
        {
            if (Busy || !entrance || !entrance.定义) return;
            Busy = true;
            zone = entrance.定义;
            worldScene = h.gameObject.scene.path;
            combatScene = zone.战斗关卡场景;
            ReturnPosition = entrance.ReturnPosition;
            ReturnYaw = entrance.ReturnYaw;
            entrySnapshot = Capture(h);
            Runner().StartCoroutine(runner.EnterRoutine(entrance, h));
        }

        // 在特殊区域选择重开关卡时，放弃本次战斗并返回灰潮港。
        public static bool TryAbandon()
        {
            if (!Active || !runner || runner.returning) return false;
            runner.BeginReturn(false);
            return true;
        }

        public static void ApplyReturn()
        {
            if (!ReturnPending) return;
            ReturnPending = false;
            var h = Hunter.Current;
            Apply(h, carried ?? entrySnapshot);
            if (victory && zone) HarbourProgress.Mark(zone.Id);
            foreach (var t in HarbourTask.All) if (zone && t.Id == zone.Id && victory) t.Complete();
            if (h && zone) h.Notice(victory ? $"已返回灰潮港　·　{zone.名称} 已肃清" : $"已撤出 {zone.名称}");
            carried = null;
        }

        static AsyncOperation Load(string path)
        {
#if UNITY_EDITOR
            if (SceneUtility.GetBuildIndexByScenePath(path) < 0)
                return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Single));
#endif
            return SceneManager.LoadSceneAsync(path, LoadSceneMode.Single);
        }

        IEnumerator EnterRoutine(SpecialZoneEntrance entrance, Hunter h)
        {
            h.cinematic = true;
            var hud = h.GetComponent<HunterHUD>();
            if (hud) hud.SetCinematic(true);
            var op = Load(combatScene);
            if (op == null)
            {
                h.cinematic = false;
                if (hud) hud.SetCinematic(false);
                Busy = false;
                h.Notice("无法加载特殊区域场景");
                yield break;
            }
            op.allowSceneActivation = false;

            var camGo = new GameObject("过场镜头");
            camGo.transform.SetParent(transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 46; cam.nearClipPlane = .1f; cam.farClipPlane = 2400;
            cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            if (h.eye) h.eye.enabled = false;

            Vector3 focus = entrance.Focus;
            Vector3 from = h.transform.position - focus; from.y = 0;
            float start = from.sqrMagnitude > .01f ? Mathf.Atan2(from.z, from.x) : 0;
            float duration = zone.过场时长;
            title.text = zone.过场标题;
            subtitle.text = zone.过场副标题;
            for (float t = 0; t < duration; t += Time.unscaledDeltaTime)
            {
                float u = t / duration;
                float a = start + Mathf.SmoothStep(0, 1, u) * 1.25f;
                float radius = Mathf.Lerp(entrance.镜头半径 * 1.25f, entrance.镜头半径, u);
                var pos = focus + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * radius + Vector3.up * Mathf.Lerp(entrance.镜头高度 * .55f, entrance.镜头高度, u);
                cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(focus + Vector3.up * 4 - pos));
                titleBox.style.opacity = Mathf.Clamp01((u - .16f) * 5) * Mathf.Clamp01((1 - u) * 6);
                veil.style.opacity = Mathf.Clamp01((t - (duration - .9f)) / .9f);
                yield return null;
            }
            veil.style.opacity = 1;
            titleBox.style.opacity = 0;
            while (op.progress < .9f) yield return null;
            Destroy(camGo);
            op.allowSceneActivation = true;
            while (!op.isDone) yield return null;
            yield return null;
            yield return null;
            Active = true; sawBoss = false; returning = false; returnAt = -1; arena = null;
            Apply(Hunter.Current, entrySnapshot);
            for (float t = 0; t < .8f; t += Time.unscaledDeltaTime) { veil.style.opacity = 1 - t / .8f; yield return null; }
            veil.style.opacity = 0;
            Busy = false;
        }

        void Update()
        {
            if (!Active || returning) return;
            if (SceneManager.GetActiveScene().path != combatScene) return;
            if (!arena) arena = FindFirstObjectByType<Arena>();
            if (!arena) return;
            if (arena.Boss) sawBoss = true;
            else if (sawBoss && returnAt < 0)
            {
                returnAt = Time.time + 3;
                if (Hunter.Current) Hunter.Current.Notice("首领已击败　3 秒后返回灰潮港");
            }
            if (returnAt > 0 && Time.time >= returnAt) BeginReturn(true);
        }

        void BeginReturn(bool won)
        {
            returning = true;
            victory = won;
            var h = Hunter.Current;
            carried = h && h.health > 0 ? Capture(h) : entrySnapshot;
            StartCoroutine(ReturnRoutine());
        }

        IEnumerator ReturnRoutine()
        {
            Busy = true;
            for (float t = 0; t < .6f; t += Time.unscaledDeltaTime) { veil.style.opacity = t / .6f; yield return null; }
            veil.style.opacity = 1;
            Active = false;
            ReturnPending = true;
            var op = Load(worldScene);
            while (op != null && !op.isDone) yield return null;
            yield return null;
            while (HarbourWorld.Loading) yield return null;
            for (float t = 0; t < .9f; t += Time.unscaledDeltaTime) { veil.style.opacity = 1 - t / .9f; yield return null; }
            veil.style.opacity = 0;
            returning = false;
            Busy = false;
        }

        void BuildOverlay()
        {
            var doc = gameObject.AddComponent<UIDocument>();
            doc.panelSettings = Resources.Load<PanelSettings>("DarkWoodsUI/CombatPanel");
            doc.sortingOrder = 60;
            var root = doc.rootVisualElement;
            root.pickingMode = PickingMode.Ignore;
            root.style.position = Position.Absolute;
            root.style.left = root.style.right = root.style.top = root.style.bottom = 0;
            var font = HunterHUD.UiFont;
            if (font) root.style.unityFontDefinition = FontDefinition.FromFont(font);

            veil = new VisualElement { pickingMode = PickingMode.Ignore };
            veil.style.position = Position.Absolute;
            veil.style.left = veil.style.right = veil.style.top = veil.style.bottom = 0;
            veil.style.backgroundColor = EndflowerUI.Obsidian;
            veil.style.opacity = 0;
            root.Add(veil);

            titleBox = new VisualElement { pickingMode = PickingMode.Ignore };
            titleBox.style.position = Position.Absolute;
            titleBox.style.left = 0; titleBox.style.right = 0; titleBox.style.bottom = Length.Percent(16);
            titleBox.style.alignItems = Align.Center;
            titleBox.style.opacity = 0;
            var crest = new VisualElement { pickingMode = PickingMode.Ignore };
            crest.style.width = crest.style.height = 48;
            crest.style.backgroundImage = EndflowerUI.OrchidCrest;
            crest.style.marginBottom = 8;
            var shadow = new TextShadow { color = EndflowerUI.ObsidianSoft, offset = new Vector2(0, 2), blurRadius = 5 };
            title = new Label();
            EndflowerUI.ApplySerif(title);
            title.style.fontSize = 46; title.style.color = EndflowerUI.Ivory;
            title.style.letterSpacing = 18; title.style.unityTextAlign = TextAnchor.MiddleCenter;
            subtitle = new Label();
            subtitle.style.fontSize = 15; subtitle.style.color = EndflowerUI.Ivory;
            subtitle.style.letterSpacing = 9;
            title.style.textShadow = subtitle.style.textShadow = shadow;
            var rule = new VisualElement { pickingMode = PickingMode.Ignore };
            rule.style.width = 340; rule.style.height = 13;
            rule.style.marginTop = 5; rule.style.marginBottom = 9;
            rule.generateVisualContent += ctx => EndflowerUI.DrawBossWhiskers(ctx.painter2D, rule.contentRect);
            var line = new VisualElement { pickingMode = PickingMode.Ignore };
            line.style.backgroundColor = EndflowerUI.HairlineStrong;
            line.style.height = 1; line.style.marginTop = 6;
            line.style.marginLeft = line.style.marginRight = 56;
            rule.Add(line);
            titleBox.Add(crest); titleBox.Add(title); titleBox.Add(rule); titleBox.Add(subtitle);
            root.Add(titleBox);
        }
    }
}
