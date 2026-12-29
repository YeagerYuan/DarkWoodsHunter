using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace DarkWoods.EditorTools
{
    // 静音工作树专用，不带 -quit。跳过发卡和选项，不写收藏、不选择飞往港区。
    public static class TutorialEncounterCheck
    {
        const string Key = "DarkWoods.TutorialEncounterCheck";
        const BindingFlags Members = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
        static int frame, checks, errors;
        static double deadline;
        static IEnumerator steps;
        static Hunter h;
        static HunterHUD hud;
        static object signals;
        static string[] script;
        static T Read<T>(object target, string field) => (T)target.GetType().GetField(field, Members).GetValue(target);
        static object Call(object target, string method, params object[] args) => target.GetType().GetMethod(method, Members).Invoke(target, args);
        static void Set(object target, string field, object value) => target.GetType().GetField(field, Members).SetValue(target, value);
        static bool Done(string step) => (bool)Call(signals, "Done", step);
        static void Move(Vector3 point) => Call(h, "DevPosition", point, 0f, true);
        static void Tick() => Call(hud, "StoryTick");
        static string Spoken => Read<string>(hud, "spokenText");
        static void Next()
        {
            Call(hud, "DevStopSpeech");
            Tick();
        }
        static void Jump(string step)
        {
            int i = Array.IndexOf(script, "@" + step);
            if (i < 0) throw new Exception("脚本缺少 " + step);
            Set(hud, "line", i);
            Next();
        }
        static IEnumerable SkipLesson(string step, string flag)
        {
            Jump(step);
            float deadline = Time.unscaledTime + 6;
            while (!Read<bool>(hud, flag) && Time.unscaledTime < deadline) yield return null;
            Check(Read<bool>(hud, flag) && h.StoryLocked, step + " 前投影已锁定操作");
            var score = h.arena.GetComponent<BattleScore>();
            var music = Read<AudioSource>(score, "current");
            var fading = Read<AudioSource>(score, "previous");
            Check(AudioListener.pause && music.clip && music.ignoreListenerPause && fading.ignoreListenerPause
                && !Read<AudioSource>(hud, "voice").ignoreListenerPause, step + " 教学仅保留两路背景配乐");
            while (Time.unscaledTime < Read<float>(hud, "acceptAt")) yield return null;
            Read<Action>(hud, "modalCancel")();
            while (h.StoryLocked && Time.unscaledTime < deadline) yield return null;
            Check(!AudioListener.pause && !music.ignoreListenerPause && !fading.ignoreListenerPause,
                step + " 退出投影恢复音乐暂停策略");
            Tick();
            Check(!h.StoryLocked && (Done(step) || Read<string>(signals, "waiting") == step), step + " 跳过后恢复引导");
        }
        static void Check(bool success, string message)
        {
            if (!success) throw new Exception(message);
            Debug.Log($"[Tutorial] PASS {++checks} {message}");
        }

        public static void Run()
        {
            if (!Application.isBatchMode || !File.ReadAllText("ProjectSettings/AudioManager.asset").Contains("m_DisableAudio: 1"))
                throw new InvalidOperationException("请在静音测试副本中批处理运行。");
            SonnyDialogueCheck.Run();
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(
                "Assets/DarkWoods/Game/Scenes/新手教程关_巨构版.unity");
            // 等编辑器的启动索引与包刷新结束，再进入播放模式。
            double start = EditorApplication.timeSinceStartup + 3;
            EditorApplication.update += Enter;
            void Enter()
            {
                if (EditorApplication.timeSinceStartup < start || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
                EditorApplication.update -= Enter;
                SessionState.SetBool(Key, true);
                EditorApplication.EnterPlaymode();
            }
        }

        [InitializeOnLoadMethod]
        static void Bind()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Key, false)) return;
                SessionState.EraseBool(Key);
                Time.captureDeltaTime = 1f / 30;
                deadline = EditorApplication.timeSinceStartup + 180;
                Application.logMessageReceived += (_, _, severity) =>
                {
                    if (severity is LogType.Error or LogType.Assert or LogType.Exception) errors++;
                };
                steps = Steps();
                EditorApplication.update += Advance;
            };
        }
        static void Advance()
        {
            try
            {
                if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException("PlayMode 超时");
                if (frame == Time.frameCount) return;
                frame = Time.frameCount;
                if (steps.MoveNext()) return;
                Debug.Log($"[Tutorial] DONE checks={checks} errors={errors}");
                EditorApplication.Exit(errors == 0 ? 0 : 2);
            }
            catch (Exception error)
            {
                Debug.LogError($"[Tutorial] FAIL after {checks} checks: {error}");
                EditorApplication.Exit(1);
            }
        }

        static Monster[] Alive(MonsterGate gate) =>
            Read<List<Monster>>(gate, "living").Where(m => m && m.health > 0).ToArray();

        static bool HasFiringLane(Monster guard)
        {
            // 在门前三条走道取样。伤害注入会绕开顶板和立柱，先确认玩家能瞄到实际碰撞体。
            using var settings = new SerializedObject(h.arena);
            var mask = settings.FindProperty("射击检测层")?.intValue ?? Physics.AllLayers;
            foreach (float z in new[] { 115.5f, 120.8f, 125.5f })
            foreach (float x in new[] { 38f, 40f, 48f, 55f })
            foreach (var part in guard.GetComponentsInChildren<Collider>())
            {
                if (!part.enabled) continue;
                var eye = new Vector3(x, 7.5f, z);
                var first = Physics.RaycastAll(eye, part.bounds.center - eye, 30, mask,
                        QueryTriggerInteraction.Collide)
                    .Where(hit => !hit.transform.IsChildOf(h.transform) &&
                        (!hit.collider.isTrigger || hit.collider.GetComponentInParent<Monster>()))
                    .OrderBy(hit => hit.distance).FirstOrDefault();
                if (first.collider && first.collider.GetComponentInParent<Monster>() == guard) return true;
            }
            return false;
        }

        static void Kill(Monster guard)
        {
            guard.Hit(guard.GetComponent<Collider>(), guard.polarity, guard.health + 1, 1);
            if (guard.health > 0) throw new Exception("测试命中未击败 " + guard.name);
        }

        static void Hit(Monster source, Shot kind, bool shield = false)
        {
            Vector3 target = h.transform.position + Vector3.up;
            var shot = EnemyBolt.Fire(source, kind, -1, target + h.transform.forward, target, 10, 1);
            h.guard = shield;
            Call(shot, "HitPlayer", h);
            h.guard = false;
            shot.gameObject.SetActive(false);
            Object.Destroy(shot.gameObject);
        }

        static IEnumerable Retry()
        {
            h.Kill();
            // 复活和选项关闭按实际时间计时，批处理的固定游戏帧数不能代表等待时长。
            float until = Time.unscaledTime + h.balance.死亡故障时长 + 5;
            while (h.Frozen && Time.unscaledTime < until) yield return null;
        }

        static IEnumerator Steps()
        {
            for (int i = 0; i < 8; i++) yield return null;
            h = Hunter.Current;
            Check(h && h.Prologue && h.health > 0, "巨构版玩家");
            hud = h.GetComponent<HunterHUD>();
            signals = Read<object>(hud, "signals");
            script = Read<string[]>(hud, "script");
            var first = Read<MonsterGate>(signals, "gate");
            var room = Read<MonsterGate>(signals, "roomGate");
            var roof = Read<MonsterGate>(signals, "roof");
            var entrance = Read<PassageDoor>(signals, "roomEntrance");
            var exit = Read<PassageDoor>(signals, "roomExit");
            var auto = first.GetComponent<PassageDoor>();
            Check(first != room && Alive(first).Length == 3 && room.WavesStarted == 0 && roof.WavesStarted == 0,
                "首门三怪，机房与塔顶未开战");
            Check(roof.IsPrimary && roof.BindingError() == null && roof.遭遇启动条件.条件 == EncounterSignal.外部调用 &&
                roof.波次.SelectMany(w => w.怪物清单).All(g => g.怪物 && g.出生位置 && g.出生位置.IsChildOf(roof.transform)),
                "停机坪主门、怪物与出生点引用");
            var terminal = Read<MemoryTerminal>(signals, "first");
            Call(terminal, "Upload", h);
            Check(!terminal.Uploaded, "提前上传受阻");
            var black = Read<BreakableBarrier>(signals, "threshold");
            int before = black.Remaining;
            Check(!black.Strike(null) && black.Remaining == before, "上传前挥刀不扣障碍耐久");
            var label = Read<VisualElement>(hud, "battle").Q<Label>("tutorialPreviousStep");
            Check(label != null && label.text == "请先完成上一步操作" && label.style.display.value == DisplayStyle.Flex,
                "提前操作提示已加入战斗 HUD 并显示");
            Jump("终端一");
            Call(terminal, "Upload", h);
            Tick();
            Check(Done("终端一") && black.Strike(null) && black.Remaining == before-1, "上传后刀可劈黑障");
            while (black.Remaining > 0) if (!black.Strike(null)) throw new Exception("黑障无法击破");
            yield return null;
            var zones = h.arena.GetComponent<SonnyRegions>();
            Move(zones.Find("风道").transform.position);
            Jump("风道");
            Move(zones.Find("密室").transform.position);
            Jump("密室");
            Check(Done("风道") && Done("密室"), "首障击破与两处已绑定触发点");
            var guns = Read<ArenaObject[]>(signals, "guns");
            guns.First().Use(h);
            Check(guns.All(g => g.gameObject.activeSelf), "未到取枪步骤不能取枪");
            Jump("取枪");
            foreach (var gun in guns) gun.Use(h);
            Tick();
            Check(Done("取枪") && h.pack.Equipped(0) != null && h.pack.Equipped(1) != null, "拾取双枪");
            var door = Read<ColorGate>(signals, "door");
            var last = Read<ColorGate>(signals, "last");
            var buttons = Object.FindObjectsByType<ColorSwitch>(FindObjectsSortMode.None);
            var button = buttons.First(b => b.绑定门.Contains(door));
            Check(!button.Shoot((int)button.颜色) && !door.HasOpened, "提前射击按钮受阻");
            Jump("首门");
            Check(button.Shoot((int)button.颜色), "首个按钮门仍需同色射击");
            for (int i = 0; i < 80 && !Done("首门"); i++) yield return null;
            Check(Done("首门"), "按钮门开启");
            var barrier = Object.FindObjectsByType<BreakableBarrier>(FindObjectsSortMode.None).First(b => b.颜色 == BarrierColor.红色);
            Check(!barrier.Strike(GateColor.红色), "尾门前不能越步击破红障");
            Jump("尾门");
            h.slot = 0;
            h.magazine[0] = 0;
            Call(terminal, "Upload", h);
            for (int i = 0; i < 40 && h.Equipping; i++) yield return null;
            h.Reload();
            for (int i = 0; i < 120 && !h.Reloaded; i++) yield return null;
            Check(h.magazine[0] > 0 && !Done("换弹"), "按钮门前断弹可用终端补给重新装填，不提前完成教学");
            var lastButton = buttons.First(b => b.绑定门.Contains(last));
            Check(lastButton.Shoot((int)lastButton.颜色), "尾门仍响应按钮");
            for (int i = 0; i < 80 && !last.HasOpened; i++) yield return null;
            Move(last.transform.TransformPoint(new Vector3(0, 1, -2)));
            Tick();
            Check(Done("尾门") && !barrier.Strike(GateColor.蓝色), "通过尾门，异色命中无效");
            while (barrier.Remaining > 0) if (!barrier.Strike(GateColor.红色)) throw new Exception("红障无法击破");
            Check(!barrier.gameObject.activeSelf, "无拆障等待，同色射击直接破障");
            var ammo = Object.FindObjectsByType<ArenaObject>(FindObjectsSortMode.None).First(o => o.类型 == Role.弹药桌);
            ammo.Use(h);
            Check(!h.Searching, "提前搜索受阻");
            Move(ammo.transform.position + Vector3.up);
            Jump("弹药");
            Check(Done("弹药"), "进入弹药区域");
            foreach (var frame in SkipLesson("备弹", "ammoFilmShown")) yield return frame;
            // 先验证实录里的散落物资，再复位本步骤以独立覆盖弹药桌路径。
            var loose = new GameObject("QA 蓝色备弹").AddComponent<ArenaObject>();
            loose.类型 = Role.散落物资;
            loose.散落类型 = Item.蓝弹;
            loose.散落数量 = 3;
            int beforeBlue = h.pack.Count(Item.蓝弹);
            loose.Use(h);
            Tick();
            Check(Done("备弹") && h.pack.Count(Item.蓝弹) == beforeBlue + 3, "散落蓝弹优先进装备区并完成备弹");
            Read<HashSet<string>>(signals, "seen").Remove("备弹");
            Set(signals, "searched", false);
            Jump("备弹");
            ammo.Use(h);
            Check(h.Searching, "可以搜索弹药桌");
            h.bag = false;
            h.pack.Add(Item.红弹, 30, true);
            Tick();
            Check(Done("备弹"), "装备区有备弹即可推进");
            h.slot = 0;
            h.magazine[0]--;
            h.Reload();
            Check(Read<float>(h,"reloadEnd") == 0, "未轮到换弹时阻断");
            Tick();
            Check(!h.Reloaded && !Done("换弹"), "正式换弹仍需操作");
            for (int i = 0; i < 40 && h.Equipping; i++) yield return null;
            h.Reload();
            for (int i = 0; i < 120 && !Done("换弹"); i++) yield return null;
            Check(Done("换弹"), "实际换弹后推进");
            Jump("守卫");
            var three = Alive(first);
            foreach (var guard in three)
                Check(HasFiringLane(guard), "首门守卫有可命中射线 " + guard.transform.position);
            Kill(three[0]); Kill(three[1]);
            yield return null;
            Check(!auto.Opening && !first.Unlocked, "剩一怪时门未开");
            Kill(three[2]);
            for (int i = 0; i < 50 && !auto.FullyOpen; i++) yield return null;
            yield return null;
            Check(auto.FullyOpen && Done("守卫") && Spoken == "门开了，兰，继续前进吧。", "三怪清完自动开门且播指定台词");
            Move(entrance.transform.TransformPoint(new Vector3(0,0,-1)));
            Check(!entrance.TryOpen(h), "未完成急救时拒绝开机房门");
            Jump("红盾");
            h.guard = true;
            Tick();
            h.guard = false;
            Check(Done("红盾"), "持枪举盾");
            foreach (var frame in SkipLesson("通过", "shieldFilmShown")) yield return frame;
            var kit = Read<GameObject>(signals, "practiceKit").GetComponent<ArenaObject>();
            kit.Use(h);
            Check(kit.gameObject.activeSelf, "未到急救步骤不可提前取包");
            Jump("急救包");
            void PickKit()
            {
                kit.Use(h);
                var item = h.pack.items.First(s => s.kind == Item.急救包);
                if (!h.pack.Tactical(item)) h.pack.QuickMoveZone(item);
            }
            PickKit();
            Tick();
            Tick();
            Check(!kit.gameObject.activeSelf && Done("急救包"), "实际拾取急救包，等待治疗");
            foreach (var step in Retry()) yield return step;
            Next();
            Check(h.Deaths == 1 && !h.Frozen && kit.gameObject.activeSelf && !Done("治疗"), "急救前死亡可重新拾取");
            Move(entrance.transform.TransformPoint(new Vector3(0,0,-1)));
            PickKit();
            h.health = h.balance.生命上限;
            h.Heal(h.pack.items.First(s => s.kind == Item.急救包));
            Tick();
            Check(Done("治疗"), "满血演练");
            Next();
            Jump("通过怪物门");
            Check(entrance.TryOpen(h), "开启机房入口");
            for (int i = 0; i < 50 && room.WavesStarted == 0; i++) yield return null;
            yield return null;
            var shooter = Alive(room).First();
            Check(!exit.TryOpen(h) && !Done("通过怪物门"), "机房清场前不能通关");
            float health = h.health;
            string line = Spoken;
            Hit(shooter, Shot.空中追踪, true);
            Check(h.health == health && Spoken == line, "追踪弹被挡住不提醒");
            Hit(shooter, Shot.直线);
            Hit(shooter, Shot.机械鼠);
            Hit(null, Shot.空中追踪);
            Check(h.health == health-3 && Spoken == line, "直线弹、机械鼠、其他来源追踪弹不提醒");
            for (int i = 0; i < 2; i++)
            {
                Set(hud, "spokenText", "");
                Hit(shooter, Shot.空中追踪);
                Check(h.health == health-4-i && Spoken == "按右键开启防御力场，兰！", "机房追踪弹实伤逐次提示 " + (i+1));
            }
            Call(hud, "DevStopSpeech");
            for (int wave = 1; wave <= room.TotalWaves; wave++)
            {
                for (int i = 0; i < 140 && room.WavesStarted < wave; i++) yield return null;
                yield return null;
                Check(Alive(room).Length > 0, "机房第 " + wave + " 波");
                foreach (var guard in Alive(room)) Kill(guard);
            }
            yield return null;
            Move(exit.transform.TransformPoint(new Vector3(0,0,1)));
            Check(room.Unlocked && !Done("通过怪物门") && exit.TryOpen(h), "清场开门尚未通过，不播物资提醒");
            for (int i = 0; i < 50 && !exit.FullyOpen; i++) yield return null;
            Move(exit.transform.TransformPoint(new Vector3(0,0,-1)));
            for (int i = 0; i < 5; i++) yield return null;
            Check(Done("通过怪物门") && Spoken == "每次通过关卡都会掉落物资，一定要把它们都带上，兰！", "过门后物资提醒");
            Next();
            Set(hud, "spokenText", "");
            Move(exit.transform.TransformPoint(new Vector3(0,0,1)));
            yield return null;
            Move(exit.transform.TransformPoint(new Vector3(0,0,-1)));
            yield return null;
            Check(Spoken == "" && !Done("塔顶"), "回穿不重播");
            var boundary = Read<object>(h, "encounterBoundary");
            void CheckStairs(bool blocked, string message)
            {
                var back = (Vector3)Call(boundary, "Limit", new Vector3(214.5f, 50.5f, 93.25f), Vector3.forward * 4f);
                Check(Mathf.Abs(back.z - (blocked ? 1 : 4)) < .01f, message);
            }
            Move(new Vector3(214.5f, 47, 93));
            CheckStairs(false, "登顶前楼梯畅通");
            Tick();
            Check(roof.WavesStarted == 0 && !Done("塔顶"), "下层楼梯不触发塔顶战");
            Move(new Vector3(214.5f, 50.42f, 93));
            for (int i = 0; i < 6; i++) yield return null;
            var rotor = Read<HelicopterRotor>(signals, "rotor");
            var near = rotor.transform.position + Vector3.right * 5;
            int guards = Alive(roof).Length;
            CheckStairs(true, "正式停机坪开战封锁退路");
            Check(Done("塔顶") && guards > 0 && Spoken == "直升机被这些家伙控制了，兰，干掉它们！", "到达真实塔顶触发战斗与指定台词");
            foreach (var g in Alive(roof))
            {
                var hits = Physics.RaycastAll(g.transform.position, Vector3.down, 2.2f, -1, QueryTriggerInteraction.Ignore);
                Check(hits.Any(hit => hit.normal.y > .6f && !hit.transform.GetComponentInParent<Monster>()),
                    "守卫下方有平台 " + g.transform.position);
            }
            Next();
            Move(near);
            bool Board() => (bool)Call(signals, "TryBoardHelicopter", h);
            Check(Board() && !rotor.启动旋翼 && !h.StoryLocked, "战斗中拒绝提前登机");
            Kill(Alive(roof).First());
            foreach (var step in Retry()) yield return step;
            Check(h.Deaths == 2 && !h.Frozen && roof.WavesStarted == 0 && Alive(roof).Length == 0 && room.Unlocked && first.Unlocked,
                "死亡后未清场的塔顶战复位，已通关主门保留");
            CheckStairs(false, "死亡重置放开楼梯");
            Call(hud, "DevStopSpeech");
            Move(near);
            for (int i = 0; i < 6; i++) yield return null;
            Check(Alive(roof).Length == guards && !Done("直升机") && Board() && !rotor.启动旋翼, "再次到达塔顶只重生一批，仍不能登机");
            CheckStairs(true, "重新登顶再次封锁");
            foreach (var g in Alive(roof)) Kill(g);
            for (int i = 0; i < 6; i++) yield return null;
            CheckStairs(false, "清场后楼梯放行");
            Check(roof.Unlocked && Done("直升机") && Spoken.StartsWith("干得好，兰！") && Board() && !rotor.启动旋翼,
                "清场后继续直升机剧情，对白中未解锁");
            Next();
            Check(Spoken.Contains("登机") && Board() && !rotor.启动旋翼, "登机指引结束前仍锁定");
            Next();
            Check(Board() && h.StoryLocked && rotor.启动旋翼 && Done("已登机") && Read<Action[]>(hud, "modalChoices").Length == 3,
                "对白结束后启动旋翼，显示三个登机选项");
            while (Time.unscaledTime < Read<float>(hud, "acceptAt")) yield return null;
            Read<Action[]>(hud, "modalChoices")[2]();
            float closeBy = Time.unscaledTime + 2;
            while (h.StoryLocked && Time.unscaledTime < closeBy) yield return null;
            Check(!h.StoryLocked && Time.timeScale > 0, "选择留下恢复操作");
            Check(Board() && h.StoryLocked, "留下探索后可再次登机");
        }
    }
}
