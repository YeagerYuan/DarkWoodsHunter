using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace DarkWoods
{
    public partial class HunterHUD
    {
        SonnyChapter archive;
        SonnySignals signals;
        string[] script;
        int line;
        VisualElement captions, overlay;
        Label words;
        SonnyProjection sonny;
        string spokenText;
        bool savedAudioPause;
        BattleScore replyScore;
        AudioSource voice;
        AudioClip phrase;
        Label skipSentence;
        string lastText;
        float untilSpeech, restoreScale, acceptAt, opened, deferAirSince = -1f, baseVoiceVolume;
        bool modal, closing, prologueCompleted;
        readonly Queue<SonnyChapter.Card> grant = new();
        Action[] modalChoices;
        Action modalConfirm, modalCancel;
        static string Rich(string text) => Regex.Replace(text, @"\*\*(.+?)\*\*", "<b><color=#EFEADF>$1</color></b>");
        static string Key(SonnyChapter.Card c) => "DWH.Archive.1." + c.编号;
        static int State(SonnyChapter.Card c)
        {
            string key = Key(c);
            // 兼容改名前的解锁和已读记录。新记录优先，打开收藏时不写存档。
            if (c.编号 == "nyx" && !PlayerPrefs.HasKey(key))
                return PlayerPrefs.GetInt("DWH.Archive.1.morpheus");
            return PlayerPrefs.GetInt(key);
        }
        static void Remember(SonnyChapter.Card c, int state) { PlayerPrefs.SetInt(Key(c), state); PlayerPrefs.Save(); }
        internal static void CollectBossCard(string id)
        {
            var chapter = Resources.Load<SonnyChapter>("Sonny");
            if (!chapter) return;
            var card = Array.Find(chapter.档案, item => item.编号 == id);
            if (card == null || State(card) != 0) return;
            Remember(card, 1);
            var hero = Hunter.Current;
            if (hero && hero.TryGetComponent<HunterHUD>(out var hud)) hud.grant.Enqueue(card);
        }

        static void DisableFocus(VisualElement el)
        {
            if (el == null) return;
            el.focusable = false;
            el.Query<VisualElement>().ForEach(child => child.focusable = false);
        }
        static T Node<T>(VisualElement parent, T el, string css) where T : VisualElement
        {
            if (el is Button || el is ScrollView) DisableFocus(el);
            el.AddToClassList(css); parent.Add(el); return el;
        }
        void ClearFocus()
        {
            (overlay?.panel ?? root?.panel)?.focusController?.focusedElement?.Blur();
        }
        void SetupArchive()
        {
            archive = Resources.Load<SonnyChapter>("Sonny");
            if (!archive) return;
            overlay = Node(root, new VisualElement(), "story-cover");
            overlay.generateVisualContent += ctx =>
            {
                var box = EndflowerUI.Box(overlay);
                EndflowerUI.DrawDotGrid(ctx.painter2D, box, 36f, 0.05f);
                EndflowerUI.DrawCornerSquares(ctx.painter2D, box, 22f, 6f, 0.9f);
            };
            Show(overlay, false);
            root.Q<Button>("archive").clicked += OpenIndex;
            if (!h.Prologue) return;
            signals = new SonnySignals(h, archive);
            skipSentence = new Label("按 Z 跳过") { name = "skipSentence", pickingMode = PickingMode.Ignore };
            battle.Add(skipSentence);
            var prompt = skipSentence.style;
            prompt.position = Position.Absolute;
            prompt.right = 32; prompt.top = Length.Percent(67);
            prompt.paddingLeft = prompt.paddingRight = 14;
            prompt.paddingTop = prompt.paddingBottom = 6;
            prompt.fontSize = 15;
            prompt.color = EndflowerUI.Ivory;
            prompt.backgroundColor = EndflowerUI.ObsidianSoft;
            Frame(skipSentence, EndflowerUI.Hairline, 0);
            Show(skipSentence, false);
            script = archive.对话.text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);

            // Action reminders use the HUD. Dialogue and choices stay in SonnyProjection's world canvas.
            captions = Node(battle, new VisualElement { pickingMode = PickingMode.Ignore }, "encounter");
            if (EndflowerUI.OrchidCrest)
            {
                var crest = Node(captions, new VisualElement { pickingMode = PickingMode.Ignore }, "obj-crest");
                crest.style.backgroundImage = new StyleBackground(EndflowerUI.OrchidCrest);
            }
            var col = Node(captions, new VisualElement { pickingMode = PickingMode.Ignore }, "obj-col");
            Node(col, new Label("行动目标 / 斯瓦尔巴") { pickingMode = PickingMode.Ignore }, "obj-tag");
            var rule = Node(col, new VisualElement { pickingMode = PickingMode.Ignore }, "obj-rule");
            rule.generateVisualContent += ctx => EndflowerUI.DrawObjectiveRule(ctx.painter2D, EndflowerUI.Box(rule));
            words = Node(col, new Label { pickingMode = PickingMode.Ignore }, "obj-copy");
            Show(captions, false);
        }
        void PauseForSonny()
        {
            savedAudioPause = AudioListener.pause;
            if (!savedAudioPause && h.arena && h.arena.TryGetComponent(out replyScore))
                replyScore.AllowDuringReply(true);
            AudioListener.pause = true;
        }

        void RestoreSonnyAudio()
        {
            AudioListener.pause = savedAudioPause;
            if (replyScore) replyScore.AllowDuringReply(false);
            replyScore = null;
        }

        void EndReply()
        {
            if (sonny == null || (!sonny.Choosing && !sonny.Projecting)) return;
            if (sonny.Projecting) sonny.EndFilm();
            else sonny.EndChoice();
            RestoreSonnyAudio();
            if (h) { h.EndSonnyReply(); h.Lock(false); }
        }
        void Block(float guardDelay = .18f)
        {
            EndReply();
            deferAirSince = -1f;
            if (!modal)
            {
                restoreScale = Time.timeScale; Time.timeScale = 0; modal = h.StoryLocked = true;
                h.guard = false; h.Lock(false); Show(battle, false); Show(bag, false);
                if (voice) voice.Pause();
            }
            ClearFocus();
            modalChoices = null; modalConfirm = null; modalCancel = null;
            overlay.Clear(); Show(overlay, true);
            if (captions != null) Show(captions, false);
            opened = Time.unscaledTime; acceptAt = opened + guardDelay;
        }
        void Resume()
        {
            ClearFocus();
            modalChoices = null; modalConfirm = null; modalCancel = null;
            Show(overlay, false); overlay.Clear();
            closing = true;
            acceptAt = Time.unscaledTime + (sonny != null && sonny.Choosing ? SonnyProjection.ChoiceFeedback : .08f);
        }
        void ReleaseStory()
        {
            if (!modal) return;
            EndReply();
            Time.timeScale = restoreScale; closing = modal = false;
            ClearFocus();
            modalChoices = null; modalConfirm = null; modalCancel = null;
            if (h) { h.StoryLocked = false; h.Lock(!h.Frozen && !h.wheel); }
            if (voice) voice.UnPause();
        }
        Material trauma;
        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || !h || !h.balance || h.Frozen || !h.arena.IsPolarity) return;
            float severity = Mathf.InverseLerp(.31f, 0, h.health / Mathf.Max(1, h.balance.生命上限));
            if (severity <= 0) return;
            if (!trauma) trauma = new Material(Resources.Load<Shader>("DarkWoodsVFX/Trauma"));
            trauma.SetFloat("_Severity", severity);
            Graphics.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture, trauma);
        }
        void OnDestroy()
        {
            if (h && h.tuning) h.tuning = false;
            if (MenuOpen) ClosePlayerMenu();
            signals?.Dispose();
            if (trauma) Destroy(trauma);
            ReleaseStory(); sonny?.Dispose(); if (phrase) Destroy(phrase);
        }
        void HandleModalKeys()
        {
            if (h.JustClosedDebug || closing || Time.unscaledTime < acceptAt) return;
            if (sonny != null && sonny.Choosing && Touchscreen.current is { } touch &&
                touch.primaryTouch.press.wasPressedThisFrame)
            {
                int response = sonny.Tap(touch.primaryTouch.position.ReadValue());
                if (response >= 0) { modalChoices[response].Invoke(); return; }
            }
            var k = Keyboard.current;
            if (k == null) return;
            if (modalChoices != null)
            {
                if ((k.digit1Key.wasPressedThisFrame || k.numpad1Key.wasPressedThisFrame) && modalChoices.Length > 0) { modalChoices[0]?.Invoke(); return; }
                if ((k.digit2Key.wasPressedThisFrame || k.numpad2Key.wasPressedThisFrame) && modalChoices.Length > 1) { modalChoices[1]?.Invoke(); return; }
                if ((k.digit3Key.wasPressedThisFrame || k.numpad3Key.wasPressedThisFrame) && modalChoices.Length > 2) { modalChoices[2]?.Invoke(); return; }
            }
            if ((k.spaceKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame) && modalConfirm != null)
            {
                modalConfirm.Invoke();
                return;
            }
            if (k.escapeKey.wasPressedThisFrame && modalCancel != null)
            {
                modalCancel.Invoke();
            }
        }
        void FinishPrologueScript()
        {
            if (prologueCompleted || signals == null || script == null) return;
            prologueCompleted = true;
            line = script.Length;
            untilSpeech = 0f;
            deferAirSince = -1f;
            sonny?.Stop();
            if (voice) voice.Stop();
        }
        bool ShouldDeferModal()
        {
            bool busy = !h.Grounded || h.IsSprinting || h.Sliding || h.Dashing || h.guard || h.Healing || h.Equipping || h.ReloadFraction >= 0
                || Time.time - h.attackTime < 1.2f || Time.time - h.defenseTime < 1.5f;
            if (!busy || h.health <= 0) { deferAirSince = -1f; return false; }
            if (deferAirSince < 0f) deferAirSince = Time.unscaledTime;
            if (Time.unscaledTime - deferAirSince < 3.5f) return true;
            deferAirSince = -1f;
            return false;
        }
        bool StoryTick()
        {
            if (!archive) return false;
            if (skipSentence != null)
            {
                bool speaking = signals != null && !modal && !h.Frozen && !h.wheel && Time.time < untilSpeech;
                if (speaking && Keyboard.current != null && Keyboard.current.zKey.wasPressedThisFrame)
                {
                    // Say 已移到下一行，交给原流程处理问题、档案卡与教学条件。
                    if (voice) voice.Stop();
                    sonny?.Stop();
                    untilSpeech = 0;
                    speaking = false;
                }
                Show(skipSentence, speaking);
            }
            if (modal && closing && Time.unscaledTime >= acceptAt) ReleaseStory();

            if (modal)
            {
                if (!closing)
                {
                    if (sonny != null && sonny.Projecting)
                    {
                        FilmInput();
                        return true;
                    }
                    if (sonny != null && sonny.Choosing)
                    {
                        h.TurnForReply();
                        HandleModalKeys();
                        return true;
                    }
                    float f = Mathf.Clamp01((Time.unscaledTime - opened) * 5.5f);
                    overlay.style.opacity = f;
                    if (overlay.childCount > 0) overlay[0].style.translate = new Translate(42 * (1 - f) * (1 - f), 0);
                    HandleModalKeys();
                }
                return true;
            }
            // 拾取当帧先落盘。出舱、对话或背包结束后再展示，不占用交互键。
            if (signals == null && grant.Count > 0 && !h.Frozen && !h.wheel && !h.cinematic && h.health > 0 &&
                (sonny == null || !sonny.Speaking) && !ShouldDeferModal())
            {
                // 若先在背包翻阅过就跳过，连续拾取时沿用序章的逐张确认。
                for (int remaining = grant.Count; remaining > 0; remaining--)
                {
                    var card = grant.Dequeue();
                    if (State(card) == 1) grant.Enqueue(card);
                }
                if (grant.Count > 0) { Present(grant.Dequeue(), true); return true; }
            }
            if (signals == null) return false;
            if (signals.Done("已登机")) FinishPrologueScript();
            if (h.Frozen || h.wheel) { deferAirSince = -1f; Show(captions, false); return false; }
            if (Time.time < untilSpeech) { Show(captions, false); return false; }
            if (line >= script.Length)
            {
                if (!signals.Done("已登机"))
                {
                    signals.ReadyToBoard = true;
                    words.text = signals.Tip("直升机");
                    Show(captions, true);
                    return false;
                }
                Show(captions, false);
                return false;
            }
            var entry = script[line].Trim();
            if (TryStartFilm(entry)) return modal;
            if (entry.StartsWith("@"))
            {
                var id = entry.Substring(1);
                if (signals.Complete(id)) { line++; Show(captions, false); return false; }
                string hint = signals.Tip(id);
                if (hint.Length == 0) Show(captions, false);
                else { words.text = hint; Show(captions, true); }
                return false;
            }
            if (entry.StartsWith("+"))
            {
                if (ShouldDeferModal()) return false;
                line++;
                foreach (var id in entry.Substring(1).Split(','))
                {
                    var card = Array.Find(archive.档案, c => c.编号 == id);
                    if (card == null) continue;
                    if (State(card) == 0) Remember(card, 1);
                    grant.Enqueue(card);
                }
                if (grant.Count == 0) return false;
                Present(grant.Dequeue(), true); return true;
            }
            if (SonnyLine.IsAnswer(entry))
            {
                if (debugQuestionReady) debugQuestionReady = false;
                else
                if (ShouldDeferModal()) return false;
                if (line + 2 >= script.Length || !SonnyLine.IsAnswer(script[line + 1].Trim()) ||
                    !SonnyLine.IsAnswer(script[line + 2].Trim()))
                {
                    Debug.LogWarning($"Sonny 第 {line + 1} 行缺少回应，已跳过这一条。");
                    line++; return false;
                }
                EnsureSpeaker();
                Block(.32f);
                Show(overlay, false);
                h.BeginSonnyReply();
                PauseForSonny();
                sonny.Ask(lastText ?? "", script, line);
                // These three reactions share a continuation in the chapter script.
                void Pick(int index)
                {
                    if (closing || Time.unscaledTime < acceptAt) return;
                    sonny.Select(index); line += 3; Resume();
                }
                modalChoices = new Action[] { () => Pick(0), () => Pick(1), () => Pick(2) };
                return true;
            }
            var recording = SonnyDialogue.Load().TutorialClip(line, entry);
            line++; Say(entry, true, recording); return false;
        }
        void EnsureSpeaker()
        {
            if (sonny != null) return;
            sonny = new SonnyProjection(h);
            voice = gameObject.AddComponent<AudioSource>();
            voice.playOnAwake = false; voice.spatialBlend = 0;
            voice.ignoreListenerVolume = true;
        }
        /// <summary>Play a spatial Sonny line in a later chapter without a tutorial script.</summary>
        public void SpeakSonny(string text)
        {
            if (!modal && !string.IsNullOrWhiteSpace(text)) Say(text, false);
        }
        void Say(string text, bool recordPrompt = true, AudioClip cueClip = null)
        {
            var message = new SonnyLine(text);
            if (string.IsNullOrWhiteSpace(message.Plain)) return;
            EnsureSpeaker();
            deferAirSince = -1f;
            if (recordPrompt) lastText = text;
            if (captions != null) Show(captions, false);
            spokenText = message.Plain;
            voice.Stop();
            if (phrase) Destroy(phrase);
            baseVoiceVolume = SonnyDialogue.Configure(message, cueClip, voice, speechLevel, out bool generated);
            phrase = generated ? voice.clip : null;
            sonny.Say(message);
            untilSpeech = Time.time + message.Duration;
            voice.Play();
        }
        internal void OpenTutorialFinale()
        {
            if (signals != null && signals.Done("已登机")) FinishPrologueScript();
            Block();
            var sheet = Node(overlay, new VisualElement(), "choices");
            sheet.generateVisualContent += ctx => EndflowerUI.DrawArchitecturalFrame(ctx.painter2D, EndflowerUI.Box(sheet), true, 0.56f);
            Node(sheet, new Label("◆   序章完成   /   逃离斯瓦尔巴"), "source-id");
            var dialog = SonnyDialogue.Load();
            var lineLbl = Node(sheet, new Label(dialog.登机提示), "voice-line");
            EndflowerUI.ApplySerif(lineLbl);
            Action goPort = () =>
            {
                if (closing || Time.unscaledTime < acceptAt) return;
                if (!ChapterEntry.Load(Opening.OpeningMenu.Harbour, boarding: h)) return;
                // Keep the existing modal pause until the outgoing scene is destroyed.
                acceptAt = float.PositiveInfinity;
                h.Lock(true);
            };
            Action replay = () => { if (!closing && Time.unscaledTime >= acceptAt) { ReleaseStory(); h.ReloadCurrentScene(); } };
            Action stay = () => { if (!closing && Time.unscaledTime >= acceptAt) Resume(); };
            modalChoices = new[] { goPort, replay, stay };
            modalConfirm = goPort;
            modalCancel = stay;
            Node(sheet, new Button(goPort) { text = "■   [1]  " + dialog.飞往港区 }, "ivory-button");
            Node(sheet, new Button(replay) { text = "[2]  " + dialog.重玩序章 }, "answer");
            Node(sheet, new Button(stay) { text = "[3]  " + dialog.留在停机坪 + "（Esc）" }, "answer");
        }
        void OpenIndex()
        {
            Block();
            var sheet = Node(overlay, new VisualElement(), "archive-page");
            sheet.generateVisualContent += ctx => EndflowerUI.DrawArchitecturalFrame(ctx.painter2D, EndflowerUI.Box(sheet), true, 0.56f);
            var heading = Node(sheet, new Label("记忆收藏   /   " + archive.档案.Count(c => State(c) > 0).ToString("00") + "  ·  " + archive.档案.Length.ToString("00")), "archive-title");
            EndflowerUI.ApplySerif(heading);
            var list = Node(sheet, new ScrollView(), "archive-list");
            foreach (var item in archive.档案)
            {
                int state = State(item);
                var b = Node(list, new Button(() => Present(item, false)), "answer");
                b.text = state == 0 ? "—   /   尚未解锁" : item.分类 + "   /   " + item.标题 + (state == 1 ? "      NEW" : "");
                b.SetEnabled(state > 0); if (state == 1) b.AddToClassList("unread");
            }
            Action close = () => { if (!closing && Time.unscaledTime >= acceptAt) Resume(); };
            modalCancel = close;
            var btnWrap = Node(sheet, new VisualElement(), "ivory-btn-wrap");
            btnWrap.style.alignSelf = Align.FlexStart;
            Node(btnWrap, new VisualElement(), "btn-rail");
            Node(btnWrap, new Button(close) { text = "■   返回背包（Esc）" }, "ivory-button");
        }
        void Present(SonnyChapter.Card item, bool first)
        {
            Block(first ? .32f : .18f);
            var panel = Node(overlay, new VisualElement(), "archive-page");
            panel.generateVisualContent += ctx => EndflowerUI.DrawArchitecturalFrame(ctx.painter2D, EndflowerUI.Box(panel), true, 0.56f);
            Node(panel, new Label(first ? "◆   取得记忆碎片   /   余下 " + grant.Count + " 张" : "◆   收藏回放   /   " + item.分类), "source-id");
            var row = Node(panel, new VisualElement(), "card-row");
            var art = Node(row, new VisualElement(), "card-art");
            if (item.插画) art.style.backgroundImage = new StyleBackground(item.插画);
            else art.generateVisualContent += ctx => DrawArchive(ctx, art.contentRect, item.编号);
            var col = Node(row, new VisualElement(), "card-column");
            Node(col, new Label(item.分类 + "   /   " + item.编号.ToUpperInvariant()), "source-id");
            var titleLbl = Node(col, new Label(item.标题), "archive-title");
            EndflowerUI.ApplySerif(titleLbl);
            var scroll = Node(col, new ScrollView(), "archive-list");
            Node(scroll, new Label(Rich(item.正文)), "archive-copy");
            Action advance = () =>
            {
                if (closing || Time.unscaledTime < acceptAt) return;
                Remember(item, 2);
                if (!first) OpenIndex();
                else if (grant.Count > 0) Present(grant.Dequeue(), true);
                else Resume();
            };
            Action collectAll = () =>
            {
                if (closing || Time.unscaledTime < acceptAt) return;
                Remember(item, 2);
                while (grant.Count > 0) { var c = grant.Dequeue(); if (State(c) == 0) Remember(c, 1); }
                Resume();
            };
            modalConfirm = advance;
            modalCancel = first ? collectAll : advance;
            var btnRow = Node(panel, new VisualElement(), "row");
            var wrap = Node(btnRow, new VisualElement(), "ivory-btn-wrap");
            Node(wrap, new VisualElement(), "btn-rail");
            var close = Node(wrap, new Button(advance), "ivory-button");
            close.text = !first ? "■   返回收藏（Esc）" : grant.Count == 0 ? "■   收录并继续（Space）" : "■   收录并查看下一张（Space）";
            if (first && grant.Count > 0)
            {
                var skip = Node(btnRow, new Button(collectAll) { text = "全部收入收藏，稍后按 B 查看（Esc）" }, "outline-button");
                skip.style.marginLeft = 14;
            }
        }
    }

    public static class SonnySpeech
    {
        public const int SampleRate = 16000;

        internal static AudioClip Clip(string name, float[] samples, int rate)
        {
            var clip = AudioClip.Create(name, samples.Length, 1, rate, false);
            // 禁用音频的测试副本仍有 AudioClip 对象，但引擎不分配样本缓冲区。
            if (clip.samples > 0) clip.SetData(samples, 0);
            return clip;
        }

        internal static AudioClip Make(string text, float span) =>
            Clip("Sonny · 私密频道", Samples(text, span), SampleRate);

        // Granular voiced syllables with alternating resonant bands, a short vocoder echo and punctuation rests.
        public static float[] Samples(string text, float span)
        {
            const int rate = SampleRate;
            var samples = new float[(int)(span * rate)];
            var rng = new System.Random(text.GetHashCode());
            int n = Mathf.Clamp(Mathf.RoundToInt(span * 4.8f), 5, 65);
            float phase = 0;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                char glyph = text[Mathf.Min(text.Length - 1, (int)(text.Length * u))];
                if (char.IsPunctuation(glyph)) continue;
                int start = i * samples.Length / n, len = (int)(samples.Length / n * .86f);
                float baseHz = (text.EndsWith("！") ? 196 : 156) + rng.Next(-36, 36) + (text.EndsWith("？") ? u * 71 : -u * 22);
                float tone = 2 + (glyph % 4);
                for (int j = 0; j < len; j++)
                {
                    float t = (float)j / len;
                    phase += 2 * Mathf.PI * baseHz * (1 + .069f * Mathf.Sin(t * 5) + .016f * Mathf.Sin(j * .009f)) / rate;
                    float wave = Mathf.Sin(phase + .57f * Mathf.Sin(phase * 2)) + .54f * Mathf.Sin(phase * tone) + .28f * Mathf.Sin(phase * 7.011f);
                    samples[start + j] = Mathf.Sin(t * Mathf.PI) * wave * .36f;
                }
            }
            for (int i = 911; i < samples.Length; i++) samples[i] += .185f * samples[i - 911];
            return samples;
        }
    }
}
