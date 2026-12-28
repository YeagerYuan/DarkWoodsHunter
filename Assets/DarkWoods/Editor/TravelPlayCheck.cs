#if UNITY_EDITOR_WIN
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using DarkWoods.Opening;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using ActionId = DarkWoods.Opening.OpeningMenu.ActionId;
using Object = UnityEngine.Object;

namespace DarkWoods.EditorTools
{
    // Batch only. Rename company and product in a muted, disposable worktree before running.
    public static class TravelPlayCheck
    {
        const string Key = "DarkWoods.TravelPlayCheck";
        const string Mode = "DWH.Story.Difficulty", Maximum = "DWH.Story.MaxHealth";
        const string Output = "Logs/Travel/";
        const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        static Hunter Hero => Hunter.Current;
        static OpeningMenu Menu => Object.FindFirstObjectByType<OpeningMenu>();
        static IEnumerator script;
        static double deadline;
        static int frame, checks, errors;
        static T Get<T>(object obj, string name) => (T)obj.GetType().GetField(name, Flags).GetValue(obj);
        static void Set(object obj, string name, object value) => obj.GetType().GetField(name, Flags).SetValue(obj, value);
        static object Call(object obj, string name, params object[] args) => obj.GetType().GetMethod(name, Flags).Invoke(obj, args);
        static OpeningMenu.Entry[] Rows => Get<OpeningMenu.Sheet>(Menu, "chapterSheet").items;

        static void Guard()
        {
            if (!Application.isBatchMode || Application.productName != "DWH122802TravelQA"
                || Application.companyName != "IsolatedTravelQA")
                throw new InvalidOperationException("TravelPlayCheck requires a batch worktree with isolated PlayerPrefs.");
        }

        public static void Run()
        {
            Guard();
            Directory.CreateDirectory(Output);
            SessionState.SetBool(Key, true);
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(OpeningMenu.Path);
            // Allow the editor to initialize the search database before reloading the domain.
            double ready = EditorApplication.timeSinceStartup + 4;
            void Enter()
            {
                if (EditorApplication.timeSinceStartup < ready || EditorApplication.isUpdating || EditorApplication.isCompiling) return;
                EditorApplication.update -= Enter;
                EditorApplication.EnterPlaymode();
            }
            EditorApplication.update += Enter;
        }

        [InitializeOnLoadMethod]
        static void Init()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Key, false)) return;
                Guard();
                SessionState.EraseBool(Key);
                Time.captureDeltaTime = 1f / 20;
                deadline = EditorApplication.timeSinceStartup + 600;
                Application.logMessageReceived += (m, trace, type) =>
                {
                    if (type is LogType.Exception or LogType.Error or LogType.Assert) errors++;
                };
                script = Tests();
                EditorApplication.update += Step;
            };
        }

        static void Check(bool ok, string label)
        {
            if (!ok) throw new Exception(label);
            Debug.Log("TRAVEL PASS " + ++checks + " " + label);
        }

        static void Step()
        {
            try
            {
                if (EditorApplication.timeSinceStartup > deadline)
                    throw new Exception("Timeout in " + SceneManager.GetActiveScene().name + " after " + checks);
                if (frame == Time.frameCount) return;
                frame = Time.frameCount;
                if (script.MoveNext()) return;
                EditorApplication.update -= Step;
                Debug.Log($"TRAVEL DONE checks={checks} errors={errors}");
                EditorApplication.Exit(errors == 0 ? 0 : 2);
            }
            catch (Exception e)
            {
                Debug.LogError("TRAVEL FAIL " + e);
                EditorApplication.update -= Step;
                EditorApplication.Exit(1);
            }
        }

        static void CaptureTitle()
        {
            var camera = Menu.ui;
            var previous = camera.targetTexture;
            var active = RenderTexture.active;
            var target = RenderTexture.GetTemporary(1344, 756, 24);
            var pixels = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target;
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                pixels.Apply();
                File.WriteAllBytes(Output + "Difficulty.png", pixels.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = previous;
                RenderTexture.active = active;
                RenderTexture.ReleaseTemporary(target);
                Object.Destroy(pixels);
            }
        }

        static IEnumerable Previews()
        {
            var go = new GameObject("加载布局验收");
            var screen = go.AddComponent(typeof(Hunter).Assembly.GetType("DarkWoods.PortLoadingScreen"));
            Call(screen, "Build");
            Call(screen, "ShowProgress", 37);
            var panel = go.GetComponent<UIDocument>().panelSettings;
            foreach (var size in new[] { new Vector2Int(1344,756), new Vector2Int(1024,768), new Vector2Int(1680,720) })
            {
                var target = new RenderTexture(size.x, size.y, 24);
                target.Create();
                panel.targetTexture = target;
                for (int i = 0; i < 5; ++i) yield return null;
                var previous = RenderTexture.active;
                RenderTexture.active = target;
                var pixels = new Texture2D(size.x, size.y, TextureFormat.RGB24, false);
                pixels.ReadPixels(new Rect(0,0,size.x,size.y), 0, 0);
                pixels.Apply();
                File.WriteAllBytes(Output + "Loading-" + size.x + ".png", pixels.EncodeToPNG());
                RenderTexture.active = previous;
                var info = Get<Label>(screen, "status").worldBound;
                var meter = Get<VisualElement>(screen, "meter").worldBound;
                Check(info.width > 0 && meter.width > 0 && info.xMax < meter.xMin, "layout " + size);
                panel.targetTexture = null;
                target.Release();
                Object.Destroy(target);
                Object.Destroy(pixels);
            }
            Object.Destroy(go);
            yield return null;
        }

        static string Inventory(Hunter h) => string.Join("|", h.pack.items.Select(s =>
            $"{s.kind}/{s.cell}/{s.vertical}/{s.count}/{s.rounds}"));

        static IEnumerable Landing()
        {
            var go = GameObject.Find("修普诺斯港 · 载入");
            Check(go, "loading screen created");
            var screen = go.GetComponent(typeof(Hunter).Assembly.GetType("DarkWoods.PortLoadingScreen"));
            var operation = Get<AsyncOperation>(screen, "operation");
            int prior = -1;
            while (screen)
            {
                int n = Get<int>(screen, "displayed");
                if (n < prior || (n == 100 && !operation.isDone) || n > operation.progress * 100 + .01f)
                    throw new Exception($"invalid progress {prior}->{n} / {operation.progress}");
                if (prior != n) Debug.Log($"TRAVEL PROGRESS {n} ({operation.progress})");
                prior = n;
                yield return null;
            }
            Check(prior == 100 && operation.isDone, "real loading reaches 100% before landing");
            Check(Hero && Hero.gameObject.scene.path == "Assets/DarkWoods/Game/Scenes/修普诺斯港.unity"
                && Hero.cinematic && Time.timeScale > 0, "formal port starts helicopter shot");
            var district = Hero.arena.GetComponent<PortDistrict>();
            while (Hero.cinematic) yield return null;
            Check(Vector3.Distance(Hero.transform.position, district.着陆点.position) < 1f &&
                Hero.GetComponent<CharacterController>().enabled, "landed and player control restored");
            for (int i = 0; i < 4; i++) yield return null;
            Check(!Get<bool>(Hero.GetComponent<HunterHUD>(), "introPending"), "Sonny arrival cue released");
        }

        static IEnumerator Tests()
        {
            for (int i = 0; i < 7; ++i) yield return null;
            Guard();
            foreach (string key in new[] { Mode, Maximum, OpeningMenu.Unlock, "DarkWoods.Babbage.P1.Third", "DWH.Archive.1.morpheus" })
                PlayerPrefs.DeleteKey(key);
            foreach (var card in Resources.Load<SonnyChapter>("Sonny").档案)
                PlayerPrefs.DeleteKey("DWH.Archive.1." + card.编号);

            var config = Resources.Load<CampaignSettings>("CampaignSettings");
            Check(config && config.入港插画 && config.入港插画.width > 1200, "replaceable illustration assigned");
            Check(Menu && Menu.Current == OpeningMenu.Page.首页, "title active");
            Menu.Press(ActionId.开始游戏);
            Check(Rows.Length == 4 && Rows[0].action == ActionId.大师模式 && Rows[1].action == ActionId.普通模式 &&
                Rows[2].action == ActionId.剧情模式 && Menu.Selected == 1, "first start, three modes and back");
            Check(Rows[0].label.text.Contains(config.大师模式.ToString()) && Rows[1].label.text.Contains(config.普通模式.ToString())
                && Rows[2].label.text.Contains(config.剧情模式.ToString()), "HP from configuration");
            CaptureTitle();
            var ornament = new Vector3[4];
            var lastRow = new Vector3[4];
            Menu.blossom.GetWorldCorners(ornament);
            Rows.Last().rect.GetWorldCorners(lastRow);
            Check(lastRow[0].y > ornament[1].y, "expanded menu stays above orchid");
            for (int i = 0; i < 6; ++i) yield return null;
            foreach (var value in Previews()) yield return value;
            Menu.Press(ActionId.剧情模式);
            Menu.Press(ActionId.港区);
            Check(!Menu.Unlocked && Rows.Length == 3 && !PlayerPrefs.HasKey(Mode), "locked chapter and pending choice");
            Menu.Press(ActionId.返回);
            Menu.Press(ActionId.返回);
            Check(Menu.Current == OpeningMenu.Page.首页 && !PlayerPrefs.HasKey(Mode), "cancel leaves save untouched");

            PlayerPrefs.SetInt("DWH.Archive.1.sonny", 2);
            Menu.Press(ActionId.开始游戏);
            Check(Rows[0].action == ActionId.序章, "old archive skips difficulty");
            Menu.Press(ActionId.序章);
            while (!Hero || !Hero.Prologue) yield return null;
            float legacy = (Hero.arena.balance ? Hero.arena.balance : Hero.arena.library.玩家).生命上限;
            Check(Hero.health == legacy && PlayerPrefs.GetFloat(Maximum) == legacy, "legacy HP preserved " + legacy);
            SceneManager.LoadScene(OpeningMenu.Path);
            while (!Menu) yield return null;
            Menu.Press(ActionId.开始游戏);
            Menu.Press(ActionId.新游戏);
            Menu.Press(ActionId.大师模式);
            Menu.Press(ActionId.返回);
            Menu.Press(ActionId.返回);
            Check(Rows[0].action == ActionId.序章 && PlayerPrefs.GetFloat(Maximum) == legacy, "cancel new game preserves old save");

            int normal = config.普通模式;
            config.普通模式 = 731;
            Menu.Press(ActionId.新游戏);
            Check(Rows[1].label.text.Contains("731"), "custom HP visible");
            Menu.Press(ActionId.普通模式);
            Menu.Press(ActionId.序章);
            while (!Hero || !Hero.Prologue) yield return null;
            Check(Hero.health == 731 && Hero.balance.生命上限 == 731 && Hero.pack.items.Count == 1, "custom difficulty, blade only");
            config.普通模式 = normal;
            var old = Hero;
            Hero.ReloadCurrentScene();
            while (!Hero || Hero == old) yield return null;
            Check(Hero.health == 731 && PlayerPrefs.GetInt(Mode) == 2 && Hero.Prologue, "replay keeps saved HP after config change");

            var h = Hero;
            h.pack.PickUp(Item.红枪, 1);
            h.pack.PickUp(Item.蓝枪, 1);
            h.pack.items.Add(new Stack { kind = Item.红狙, cell = h.pack.GearStart + 3, count = 1, rounds = 2 });
            h.pack.ChooseCell(0, h.pack.GearStart + 3);
            h.pack.Add(Item.红弹, 43, true);
            h.pack.Add(Item.蓝弹, 19, false);
            h.pack.Add(Item.急救包, 1, false);
            h.pack.items.First(s => s.kind == Item.红枪).rounds = 4;
            Call(h, "SyncGuns");
            h.slot = 1;
            h.magazine[1] = 0;
            h.health = 146.5f;
            var hud = h.GetComponent<HunterHUD>();
            var signals = Get<object>(hud, "signals");
            // 此处聚焦登机交接。教程联测另从实战清场推进到同一状态。
            Get<MonsterGate>(signals, "roof").RestoreCompleted();
            Get<System.Collections.Generic.HashSet<string>>(signals, "seen").Add("直升机");
            Set(signals, "ReadyToBoard", true);
            var motor = h.GetComponent<CharacterController>();
            motor.enabled = false;
            h.transform.position = Get<Transform>(signals, "helicopter").position;
            motor.enabled = true;
            var board = signals.GetType().GetMethod("TryBoardHelicopter", BindingFlags.Static | BindingFlags.NonPublic);
            Check((bool)board.Invoke(null, new object[] { h }) && h.StoryLocked && Time.timeScale == 0, "boarding opens existing finale");
            for (int i = 0; i < 7; i++) yield return null;
            var goPort = Get<Action>(hud, "modalConfirm");
            h.health = 0;
            goPort();
            Check(!GameObject.Find("修普诺斯港 · 载入"), "no boarding with zero health");
            h.health = .5f;
            goPort();
            goPort();
            string expected = Inventory(h);
            foreach (var value in Landing()) yield return value;
            Check(Inventory(Hero) == expected && Hero.pack.Equipped(0).kind == Item.红狙 && Hero.slot == 1 &&
                Hero.magazine.SequenceEqual(new[] { 2, 0 }), "exact pack, spare gun, selected slots and magazines " + expected);
            Check(Hero.health == .5f && Hero.balance.生命上限 == 731, "wounded health and cap carried");
            Check(PlayerPrefs.GetInt(OpeningMenu.Unlock) == 1 && PlayerPrefs.GetInt("DWH.Archive.1.sonny") == 2, "unlock and archive retained");
            SceneManager.LoadScene(OpeningMenu.Path);
            while (!Menu) yield return null;
            Menu.Press(ActionId.开始游戏);
            Check(Menu.Unlocked && Rows[1].action == ActionId.港区, "continue without difficulty prompt");
            Menu.Press(ActionId.港区);
            foreach (var value in Landing()) yield return value;
            Check(Hero.health == 731 && Hero.balance.生命上限 == 731 && Inventory(Hero) != expected, "direct chapter uses starter gear, no stale transfer");
            old = Hero;
            SceneManager.LoadScene(OpeningMenu.Harbour);
            while (!Hero || Hero == old) yield return null;
            var balance = Hero.arena.balance ? Hero.arena.balance : Hero.arena.library.玩家;
            Check(Hero.health == balance.生命上限 && !Hero.cinematic && Hero.balance != balance, "direct scene independent from campaign");
            var district = Hero.arena.GetComponent<PortDistrict>();
            var profile = new BossTestLoadout { health = 1300 };
            Call(district, "BeginTerminalTest", Hero, 0, profile);
            Check(Hero.health == profile.health && Hero.balance.生命上限 == Mathf.Max(profile.health, balance.生命上限),
                "boss test profile controls independent health");
            Call(district, "EndTerminalTest", Hero);
            Check(Hero.balance.生命上限 == balance.生命上限 && PlayerPrefs.GetFloat(Maximum) == 731,
                "boss test restores scene cap without touching story save");

            foreach (var choice in new[] { ActionId.大师模式, ActionId.普通模式, ActionId.剧情模式 })
            {
                SceneManager.LoadScene(OpeningMenu.Path);
                while (!Menu) yield return null;
                var settings = Resources.Load<CampaignSettings>("CampaignSettings");
                int hp = choice == ActionId.大师模式 ? settings.大师模式 :
                    choice == ActionId.普通模式 ? settings.普通模式 : settings.剧情模式;
                Menu.Press(ActionId.开始游戏);
                Menu.Press(ActionId.新游戏);
                Menu.Press(choice);
                Menu.Press(ActionId.序章);
                while (!Hero || !Hero.Prologue) yield return null;
                Check(Hero.health == hp && Hero.balance.生命上限 == hp && PlayerPrefs.GetFloat(Maximum) == hp &&
                    PlayerPrefs.GetInt(OpeningMenu.Unlock) == 1, "new campaign keeps unlock " + choice + " " + hp);
            }

            // Exercise the existing two title transitions without changing Nyx's encounter or save.
            var ending = typeof(OpeningMenu).GetMethod("EnterEnding", BindingFlags.NonPublic | BindingFlags.Static);
            Time.captureDeltaTime = .075f;
            foreach (bool destroy in new[] { true, false })
            {
                var previous = Menu;
                ending.Invoke(null, new object[] { destroy });
                while (!Menu || Menu == previous) yield return null;
                var arriving = Menu;
                Check(arriving.EndingPlaying, "ending plays before title " + destroy);
                while (arriving.EndingPlaying) yield return null;
                Check(arriving.Current == OpeningMenu.Page.首页 && arriving.Unlocked, "ending returns to home " + destroy);
                arriving.Press(ActionId.开始游戏);
                Check(Rows[0].action == ActionId.序章 && Rows[1].action == ActionId.港区 &&
                    PlayerPrefs.GetInt(Mode) == 3, "ending keeps mode and chapter replay " + destroy);
            }
        }
    }
}
#endif
