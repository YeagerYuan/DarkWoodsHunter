using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace DarkWoods
{
    public partial class HunterHUD
    {
        const string PortUnlocked = DarkWoods.Opening.OpeningMenu.Unlock;
        VisualElement menu;
        bool previousPause;
        float previousScale;
        int dismissed = -1;
        Action menuBack;
        internal bool MenuOpen => menu != null;
        float speechLevel = 1;
        int settingsCategory;
        List<Vector2Int> menuSizes;
        int menuResIndex;
        bool menuFull;

        void SetupPlayerMenu()
        {
            h.playerMenu = this;
            AudioListener.volume = PlayerPrefs.GetFloat("DWH.Sound", 1);
            speechLevel = PlayerPrefs.GetFloat("DWH.Sonny", 1);
        }

        internal bool MenuInput()
        {
            if (h.FurnaceCamera && h.arena && h.arena.Nyx && h.arena.Nyx.Cleared) return true;
            if (dismissed == Time.frameCount) return true;
            bool esc = Keyboard.current?.escapeKey.wasPressedThisFrame == true;
            if (MenuOpen)
            {
                if (esc) menuBack?.Invoke();
                return true;
            }
            if (!esc || h.bag || h.wheel || h.map || h.tuning || (modal && modalCancel != null)) return false;
            if (h.dev && h.dev.Popup) return false;
            OpenPlayerMenu();
            return true;
        }

        void OpenPlayerMenu()
        {
            if (MenuOpen) return;
            previousScale = Time.timeScale;
            previousPause = AudioListener.pause;
            Time.timeScale = 0;
            AudioListener.pause = true;
            h.Lock(false);
            Show(battle, false); Show(bag, false); Show(wheel, false); Show(settings, false);

            var current = new Vector2Int(Screen.width, Screen.height);
            menuSizes = Screen.resolutions.Where(r => r.width >= 960 && r.height >= 540)
                .Select(r => new Vector2Int(r.width, r.height)).Append(current)
                .Concat(new[] { new Vector2Int(1280, 720), new Vector2Int(1600, 900), new Vector2Int(1920, 1080), new Vector2Int(2560, 1440) }
                .Where(s => s.x <= Screen.currentResolution.width && s.y <= Screen.currentResolution.height))
                .Distinct().OrderBy(v => v.x).ThenBy(v => v.y).ToList();
            menuResIndex = Mathf.Max(0, menuSizes.IndexOf(current));
            menuFull = Screen.fullScreen;
            settingsCategory = 0;

            menu = Node(root, new VisualElement { name = "player-menu" }, "stretch");
            menu.AddToClassList("pause-shade");
            menu.generateVisualContent += ctx =>
            {
                var box = EndflowerUI.Box(menu);
                EndflowerUI.DrawDotGrid(ctx.painter2D, box, 36f, 0.07f);
                EndflowerUI.DrawCornerSquares(ctx.painter2D, box, 22f, 6f, 0.92f);
            };
            Preferences();
        }

        void ClosePlayerMenu()
        {
            if (!MenuOpen) return;
            PlayerPrefs.Save();
            menu.RemoveFromHierarchy(); menu = null; menuBack = null;
            dismissed = Time.frameCount;
            Time.timeScale = previousScale;
            AudioListener.pause = previousPause;
            if (h) h.Lock(!h.StoryLocked && !h.bag && !h.tuning && !h.map);
        }

        void LoadChapter(string scene)
        {
            ClosePlayerMenu();
            ReleaseStory();
            Time.timeScale = 1; AudioListener.pause = false;
            SceneManager.LoadScene(scene);
        }

        static Button Command(VisualElement parent, string text, Action action, bool primary = false)
        {
            var button = Node(parent, new Button(action) { text = text, focusable = false }, "pause-button");
            if (primary) button.AddToClassList("pause-primary");
            return button;
        }

        void Confirm(bool quit)
        {
            menu.Clear();
            var sheet = Node(menu, new VisualElement(), "pause-sheet");
            sheet.generateVisualContent += ctx => EndflowerUI.DrawArchitecturalFrame(ctx.painter2D, EndflowerUI.Box(sheet), true, 0.6f);
            Node(sheet, new Label("终焉之兰   /   确 认"), "pause-tag");
            var title = Node(sheet, new Label(quit ? "退出游戏？" : "返回主菜单？"), "pause-title");
            EndflowerUI.ApplySerif(title);
            Node(sheet, new Label("本次关卡进度将丢失。已收录的卡片和设置会保留。"), "pause-note");
            Command(sheet, quit ? "■   确认退出" : "■   返回主菜单", () =>
            {
                PlayerPrefs.Save();
                if (!quit) { LoadChapter(DarkWoods.Opening.OpeningMenu.Path); return; }
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            }, true);
            menuBack = Preferences;
            Command(sheet, "取消", menuBack);
        }

        void Preferences()
        {
            menu.Clear();
            menuBack = ClosePlayerMenu;

            var layout = Node(menu, new VisualElement(), "settings-layout");

            // Top-Left Start-Screen-Style Header
            var topBlock = new VisualElement();
            layout.Add(topBlock);
            string chapter = h.Prologue ? "01   /   斯瓦尔巴"
                : h.portHUD ? "02   /   修普诺斯港" : ArenaNames.Display(gameObject.scene.name);
            Node(topBlock, new Label(chapter), "settings-top-tag");
            var titleWrap = Node(topBlock, new VisualElement(), "title-ornament");
            titleWrap.style.alignSelf = Align.FlexStart;
            titleWrap.style.paddingRight = 32;
            titleWrap.generateVisualContent += ctx => EndflowerUI.DrawTitleOrnament(ctx.painter2D, EndflowerUI.Box(titleWrap));
            var hLbl = Node(titleWrap, new Label("游戏设置"), "dialog-title");
            hLbl.style.marginRight = 0;
            EndflowerUI.ApplySerif(hLbl);
            var subLbl = Node(titleWrap, new Label("SYSTEM SETTINGS"), "dialog-sub");
            subLbl.style.fontSize = 12; subLbl.style.letterSpacing = 3;
            var grad = Node(titleWrap, new VisualElement(), "title-grad");
            if (EndflowerUI.GradientRule) grad.style.backgroundImage = new StyleBackground(EndflowerUI.GradientRule);

            // Middle: Left Category Rail + Center-Right Settings Sheet
            var main = Node(layout, new VisualElement(), "settings-main");
            var nav = Node(main, new VisualElement(), "settings-nav");
            string[] cats = { "常规与画面", "音频与语音", "操作与视角", "系统控制" };
            for (int i = 0; i < cats.Length; i++)
            {
                int idx = i;
                var entry = Node(nav, new VisualElement(), "nav-entry");
                if (idx == settingsCategory) entry.AddToClassList("nav-active");
                Node(entry, new VisualElement(), "nav-rail");
                var btn = Node(entry, new Button(() => { settingsCategory = idx; Preferences(); })
                {
                    text = (idx == settingsCategory ? "■  " : "    ") + cats[idx],
                    focusable = false
                }, "nav-btn");
            }

            var right = Node(main, new VisualElement(), "settings-right");
            var sheet = Node(right, new VisualElement(), "settings-sheet");
            sheet.generateVisualContent += ctx => EndflowerUI.DrawArchitecturalFrame(ctx.painter2D, EndflowerUI.Box(sheet), false, 0.52f);

            void ApplyDisplay()
            {
                var size = menuSizes[menuResIndex];
                Screen.SetResolution(size.x, size.y, menuFull ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
                PlayerPrefs.Save();
            }

            void AddSliderRow(string label, string key, float value, float min, float max, Action<float> apply, bool focusDefault = false)
            {
                var row = Node(sheet, new VisualElement(), "pause-row");
                if (focusDefault) row.AddToClassList("row-focus");
                Node(row, new Label((focusDefault ? "■  " : "") + label), "pause-label");
                var slider = Node(row, new Slider(min, max) { value = value, name = key, focusable = false }, "pause-slider");
                string Format(float n) => max > 1.05f ? n.ToString("0.00") : n.ToString("0%");
                var readout = Node(row, new Label(Format(value)), "pause-value");
                slider.RegisterValueChangedCallback(e =>
                {
                    apply(e.newValue); readout.text = Format(e.newValue);
                    if (!string.IsNullOrEmpty(key)) PlayerPrefs.SetFloat(key, e.newValue);
                });
            }

            void AddStepperRow(string label, Func<string> getText, Action<int> step)
            {
                var row = Node(sheet, new VisualElement(), "pause-row");
                Node(row, new Label(label), "pause-label");
                var wrap = Node(row, new VisualElement(), "stepper-wrap");
                Label valLbl = null;
                Node(wrap, new Button(() => { step(-1); valLbl.text = getText(); }) { text = "<", focusable = false }, "stepper-arrow");
                valLbl = Node(wrap, new Label(getText()), "pause-resolution");
                Node(wrap, new Button(() => { step(1); valLbl.text = getText(); }) { text = ">", focusable = false }, "stepper-arrow");
            }

            if (settingsCategory == 0)
            {
                AddSliderRow("鼠标灵敏度", "DarkWoods.Mouse", h.sensitivity, .1f, 4f, v => h.sensitivity = v, true);
                AddSliderRow("环境与音效", "DWH.Sound", AudioListener.volume, 0f, 1f, v => AudioListener.volume = v);
                AddSliderRow("Sonny 语音", "DWH.Sonny", speechLevel, 0f, 1f, v => { speechLevel = v; if (voice) voice.volume = baseVoiceVolume * v; });
                AddStepperRow("分辨率", () => $"{menuSizes[menuResIndex].x} × {menuSizes[menuResIndex].y}",
                    dir => menuResIndex = (menuResIndex + dir + menuSizes.Count) % menuSizes.Count);
                AddStepperRow("显示模式", () => menuFull ? "全屏" : "窗口化", _ => menuFull = !menuFull);
                AddStepperRow("视角模式", () => h.ThirdPersonPreview ? "第三人称预览" : "第一人称", _ => h.SetThirdPersonPreview(!h.ThirdPersonPreview));
                Node(sheet, new Label("音量和灵敏度即时生效，切换显示模式后请点击「应用显示」。"), "pause-note");
            }
            else if (settingsCategory == 1)
            {
                AddSliderRow("环境与音效", "DWH.Sound", AudioListener.volume, 0f, 1f, v => AudioListener.volume = v, true);
                AddSliderRow("Sonny 语音", "DWH.Sonny", speechLevel, 0f, 1f, v => { speechLevel = v; if (voice) voice.volume = baseVoiceVolume * v; });
                AddSliderRow("背景音乐", null, BattleScore.Volume, 0f, 1f, v => BattleScore.Volume = v);
                Node(sheet, new Label("各项音频通道调节后立即生效。"), "pause-note");
            }
            else if (settingsCategory == 2)
            {
                AddSliderRow("鼠标灵敏度", "DarkWoods.Mouse", h.sensitivity, .1f, 4f, v => h.sensitivity = v, true);
                AddStepperRow("视角模式", () => h.ThirdPersonPreview ? "第三人称预览" : "第一人称", _ => h.SetThirdPersonPreview(!h.ThirdPersonPreview));
                Node(sheet, new Label("游戏内可按 C 快捷切换第一/第三人称动作预览。"), "pause-note");
            }
            else
            {
                void SysRow(string titleText, string actionText, Action act, bool primary = false)
                {
                    var row = Node(sheet, new VisualElement(), "pause-row");
                    if (primary) row.AddToClassList("row-focus");
                    Node(row, new Label((primary ? "■  " : "") + titleText), "pause-label");
                    var wrap = Node(row, new VisualElement(), "stepper-wrap");
                    var btn = Node(wrap, new Button(act) { text = actionText, focusable = false }, primary ? "ivory-button" : "outline-button");
                    btn.style.minWidth = 140; btn.style.minHeight = 30; btn.style.paddingTop = 3; btn.style.paddingBottom = 3;
                }
                SysRow("恢复当前作战", "继续游戏", menuBack, true);
                SysRow("重置当前关卡", "重新挑战", () => { ClosePlayerMenu(); h.ReloadCurrentScene(); });
                SysRow("回到终焉之兰标题", "返回主菜单", () => Confirm(false));
                SysRow("结束程序", "退出游戏", () => Confirm(true));
                Node(sheet, new Label("返回主菜单或退出游戏将重置当前关卡位置，已收录卡片与设置会保留。"), "pause-note");
            }

            // Bottom Action Bar matching ui_settings_redesign
            var actions = Node(right, new VisualElement(), "settings-actions");
            var applyBtn = Node(actions, new Button(ApplyDisplay) { text = "应用显示", focusable = false }, "outline-button");
            applyBtn.style.minWidth = 126;

            var resumeWrap = Node(actions, new VisualElement(), "ivory-btn-wrap");
            Node(resumeWrap, new VisualElement(), "btn-rail");
            var resumeBtn = Node(resumeWrap, new Button(menuBack) { text = "■   继续游戏   ESC", focusable = false }, "ivory-button");
            resumeBtn.style.minWidth = 188;

            var titleBtn = Node(actions, new Button(() => Confirm(false)) { text = "返回主菜单", focusable = false }, "outline-button");
            titleBtn.style.minWidth = 126;
            Frame(titleBtn, new Color(0.937f, 0.922f, 0.875f, 0.34f), 0);

            var quitBtn = Node(actions, new Button(() => Confirm(true)) { text = "退出游戏", focusable = false }, "outline-button");
            quitBtn.style.minWidth = 116;
            Frame(quitBtn, new Color(0.937f, 0.922f, 0.875f, 0.34f), 0);

            // Bottom-Left Orchid Crest Emblem
            if (EndflowerUI.OrchidCrest)
            {
                var crest = Node(menu, new VisualElement { pickingMode = PickingMode.Ignore }, "settings-crest");
                crest.style.backgroundImage = new StyleBackground(EndflowerUI.OrchidCrest);
            }
        }
    }
}
