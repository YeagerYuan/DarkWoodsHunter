using System;
using System.Collections;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;

namespace DarkWoods.EditorTools
{
    // 通过虚拟键盘走普通播放入口，避免测试自身打开工具会话。
    public static class PanelEntryCheck
    {
        const string Pending = "DarkWoods.PanelEntryCheck";
        static Keyboard keyboard;
        static IEnumerator steps;
        static int frame, checks, errors;
        static double deadline;

        public static void Run()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("仅在隔离副本批处理运行");
            SessionState.EraseBool(DebugPlay.SessionKey);
            SessionState.SetBool(Pending, true);
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(NyxEncounter.ScenePath);
            EditorApplication.delayCall += EditorApplication.EnterPlaymode;
        }

        [InitializeOnLoadMethod]
        static void Init()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Pending, false)) return;
                SessionState.EraseBool(Pending);
                Application.logMessageReceived += (m, s, t) => { if (t is LogType.Exception or LogType.Error) errors++; };
                Time.captureDeltaTime = .025f;
                deadline = EditorApplication.timeSinceStartup + 90;
                steps = Test();
                EditorApplication.update += Tick;
            };
        }

        static void Tick()
        {
            try
            {
                if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException();
                if (frame == Time.frameCount) return;
                frame = Time.frameCount;
                if (steps.MoveNext()) return;
                Debug.Log($"CHECK DONE {checks} errors={errors}");
                EditorApplication.update -= Tick;
                EditorApplication.Exit(errors == 0 ? 0 : 2);
            }
            catch (Exception e)
            {
                EditorApplication.update -= Tick;
                Debug.LogError("CHECK FAIL " + e);
                EditorApplication.Exit(1);
            }
        }

        static void Check(bool passed, string label)
        {
            if (!passed) throw new Exception(label);
            Debug.Log("CHECK OK " + label);
            ++checks;
        }

        static IEnumerable Type(params Key[] keys)
        {
            foreach (var key in keys)
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
                yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
            }
            yield return null;
        }

        static IEnumerator Test()
        {
            for (int i = 0; i < 25; ++i) yield return null;
            if (EditorUtility.IsPersistent(InputSystem.settings))
                InputSystem.settings = UnityEngine.Object.Instantiate(InputSystem.settings);
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            keyboard = InputSystem.AddDevice<Keyboard>();
            var h = Hunter.Current;
            var controls = (InputActionAsset)typeof(Hunter).GetField("controls", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(h);
            controls.devices = new InputDevice[] { keyboard };
            var root = h.transform.Find("作战界面").GetComponent<UIDocument>().rootVisualElement;
            Check(!DebugPlay.Enabled && !h.GetComponent<DevDebugController>(), "普通播放无开发会话");
            Check(root.Q<Label>("bossTitle").text == "尼克斯" && root.Q<Label>("bossSub").text == "名为人类之梦的守护者" &&
                !string.IsNullOrEmpty(root.Q<Label>("bossAction").text), "称号与招式提示独立显示");
            Check(controls.FindAction("Player/Restart") == null, "无 P 重开动作");
            foreach (var step in Type(Key.I, Key.P, Key.C, Key.H, Key.X, Key.E, Key.A, Key.T)) yield return step;
            Check(h == Hunter.Current && !h.tuning && !h.ThirdPersonPreview && !h.GetComponent<DevDebugController>(), "错误序列和单键无效");
            var code = new[] { Key.C, Key.H, Key.E, Key.A, Key.T };
            float scale = Time.timeScale;
            bool paused = AudioListener.pause;
            foreach (var step in Type(code)) yield return step;
            var dev = h.GetComponent<DevDebugController>();
            Check(dev && h.tuning && !DebugPlay.Enabled && Time.timeScale == 0 && AudioListener.pause, "口令只打开面板并暂停");
            Check(root.Q("tabs").childCount == 6 && root.Q("settings").style.display.value == DisplayStyle.Flex &&
                root.Q("options").Query<Button>().ToList().Exists(b => b.text == "跳过当前关卡"), "完整面板及关卡调试器");
            foreach (var step in Type(Key.I)) yield return step;
            Check(h.tuning, "I 不能关闭面板");
            foreach (var step in Type(Key.Escape)) yield return step;
            Check(!h.tuning && Time.timeScale == scale && AudioListener.pause == paused && root.Q("player-menu") == null, "Esc 还原游玩状态");
            foreach (var step in Type(Key.I, Key.T, Key.V, Key.C, Key.F6, Key.F8, Key.F9, Key.F10, Key.P)) yield return step;
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            bool Flag(string name) => (bool)typeof(DevDebugController).GetField(name, flags).GetValue(dev);
            Check(!h.tuning && !h.ThirdPersonPreview && h == Hunter.Current && !Flag("Flying") && !Flag("God") &&
                !Flag("hideHud") && Time.timeScale == scale && !DebugPlay.Enabled &&
                !(bool)typeof(DevDebugController).GetProperty("Popup", flags).GetValue(dev) &&
                !(bool)typeof(DevDebugController).GetField("FrozenAI", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null),
                "口令退出后无额外热键");
            foreach (var step in Type(code)) yield return step;
            Check(h.tuning && h.GetComponents<DevDebugController>().Length == 1, "重新输入可再次打开且不重复挂载");
            foreach (var step in Type(Key.Escape)) yield return step;
            DebugPlay.Enable();
            foreach (var step in Type(Key.I, Key.P)) yield return step;
            Check(h.tuning && h == Hunter.Current, "工具模式仍支持 I");
            foreach (var step in Type(Key.Escape, Key.P)) yield return step;
            Check(!h.tuning && h == Hunter.Current, "工具模式 P 不重开");
            InputSystem.RemoveDevice(keyboard);
        }
    }
}
