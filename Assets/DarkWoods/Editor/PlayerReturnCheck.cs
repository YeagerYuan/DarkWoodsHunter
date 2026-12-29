using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Object = UnityEngine.Object;

namespace DarkWoods.EditorTools
{
    // -batchmode -force-d3d11 -executeMethod DarkWoods.EditorTools.PlayerReturnCheck.Run (without -quit)
    public static class PlayerReturnCheck
    {
        const string Ticket = "DarkWoods.PlayerReturnCheck";
        const BindingFlags Access = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        static Hunter H => Hunter.Current;
        static IEnumerator tests;
        static int lastFrame, errors, passed;
        static double deadline;
        static Keyboard keys;
        static Mouse mouse;
        static KeyboardState nextKeys;
        static MouseState nextMouse;
        static bool pending;
        static InputSettings before;
        static InputSettings.BackgroundBehavior background;
        static InputSettings.EditorInputBehaviorInPlayMode editorInput;
        static object Get(object target,string name) => target.GetType().GetField(name,Access).GetValue(target);
        static object Call(object target,string name,params object[] args) => target.GetType().GetMethod(name,Access).Invoke(target,args);
        static bool Captured => (bool)Get(H,"captured");
        static bool Recovering => (bool)typeof(Hunter).GetProperty("Reconstructing",Access).GetValue(H);

        public static void Run()
        {
            if (!Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("在静音副本的独立批处理会话运行");
            SessionState.SetBool(Ticket,true);
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/DarkWoods/Game/Scenes/利维坦.unity");
            EditorApplication.delayCall += EditorApplication.EnterPlaymode;
        }

        [InitializeOnLoadMethod]
        static void Listen()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Ticket,false)) return;
                SessionState.EraseBool(Ticket);
                Time.captureDeltaTime = 1f/30;
                deadline = EditorApplication.timeSinceStartup + 180;
                Application.logMessageReceived += (text,stack,type) =>
                {
                    if (type is LogType.Exception or LogType.Error or LogType.Assert) errors++;
                };
                tests = Play();
                EditorApplication.update += Tick;
            };
        }

        static void Tick()
        {
            try
            {
                if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException();
                if (pending || lastFrame == Time.frameCount || Time.frameCount < 12) return;
                lastFrame = Time.frameCount;
                if (tests.MoveNext()) return;
                Check(errors == 0,"无运行时异常");
                Debug.Log($"PLAYER COMPLETE {passed} checks, Unity {Application.unityVersion}, {SystemInfo.graphicsDeviceType}");
                Finish(0);
            }
            catch (Exception ex) { Debug.LogError("PLAYER FAIL " + ex); Finish(1); }
        }

        static void Check(bool ok,string message)
        {
            if (!ok) throw new InvalidOperationException(message);
            Debug.Log("PLAYER PASS " + message);
            passed++;
        }

        static void Finish(int result)
        {
            EditorApplication.update -= Tick;
            InputSystem.onAfterUpdate -= Feed;
            if (keys != null) InputSystem.RemoveDevice(keys);
            if (mouse != null) InputSystem.RemoveDevice(mouse);
            if (before && InputSystem.settings != before) InputSystem.settings = before;
            else if (before)
            {
                before.backgroundBehavior = background;
                before.editorInputBehaviorInPlayMode = editorInput;
            }
            EditorApplication.Exit(result);
        }

        static void PrepareInput()
        {
            before = InputSystem.settings;
            background = before.backgroundBehavior;
            editorInput = before.editorInputBehaviorInPlayMode;
            if (EditorUtility.IsPersistent(before))
            {
                var copy = Object.Instantiate(before);
                copy.hideFlags = HideFlags.HideAndDontSave;
                InputSystem.settings = copy;
            }
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            keys = InputSystem.AddDevice<Keyboard>();
            mouse = InputSystem.AddDevice<Mouse>();
            ((InputActionAsset)Get(H,"controls")).devices = new InputDevice[] {keys,mouse};
            InputSystem.onAfterUpdate += Feed;
            Call(H,"OnApplicationFocus",true);
            Debug.Log($"PLAYER input focus={Application.isFocused} cursor={Cursor.lockState}");
        }

        static void Feed()
        {
            if (!pending || InputState.currentUpdateType != InputUpdateType.Dynamic) return;
            pending = false;
            keys.MakeCurrent();
            mouse.MakeCurrent();
            InputState.Change(keys,nextKeys,InputUpdateType.Dynamic);
            InputState.Change(mouse,nextMouse,InputUpdateType.Dynamic);
        }

        static object Input(Key key=Key.None,ushort buttons=0,float turn=0)
        {
            nextKeys = key == Key.None ? new KeyboardState() : new KeyboardState(key);
            nextMouse = new MouseState { buttons=buttons, delta=new Vector2(turn,0) };
            pending = true;
            return null;
        }

        static void Inventory()
        {
            var b = ScriptableObject.CreateInstance<PlayerBalance>();
            b.战术区 = b.仓储区 = new Vector2Int(2,1);
            b.每色初始备弹 = 0;
            var pack = new FieldPack(b);
            var gun = pack.Equipped(0);
            pack.Add(Item.红弹,55,true);
            pack.Add(Item.红弹,51,false,true);
            Check(pack.PickUp(Item.红弹,12,false,out _,out bool stored) && !stored &&
                pack.At(0).count==60 && pack.At(1).count==7 && pack.CountStorage(Item.红弹)==51,"先叠加装备区，再用装备区空格");
            Check(pack.PickUp(Item.红弹,59,true,out _,out stored) && stored &&
                pack.Count(Item.红弹)==120 && pack.CountStorage(Item.红弹)==57,"整组跨区，仓储只接收余量");
            Check(!pack.PickUp(Item.红弹,64) && pack.CountStorage(Item.红弹)==57 && pack.At(3)==null &&
                pack.Equipped(0)==gun,"两区合计不足，已有弹堆与武器不变");

            var box = new GameObject("测试容器").AddComponent<LootContainer>();
            box.BeginSearch();
            var stack = box.Inventory.items[0];
            var small = new FieldPack(b,true);
            small.Add(Item.红弹,56,true);
            small.Add(Item.无限弹药装置,1,true);
            var gear = small.At(1);
            small.Add(Item.蓝弹,120,false,true);
            Check(!box.Inventory.Transfer(stack,small,-1) && small.Count(Item.红弹)==56 &&
                box.Inventory.items.Contains(stack) && stack.count==12,"容器取出失败不扣物，不部分叠加");
            var cell = small.StorageStart;
            small.items.Remove(small.At(cell));
            Check(box.Inventory.Transfer(stack,small,-1) && small.Count(Item.红弹)==60 &&
                small.At(cell).count==8 && small.At(1)==gear && !box.Inventory.items.Contains(stack),"双击自动补弹，不挤掉装置");
            Check(!small.Transfer(small.At(cell),box.Inventory,-1,0),"未搜索的容器格不可用");
            var kit = box.Inventory.items.First(i=>i.kind==Item.急救包);
            var dest = new FieldPack(b,true);
            Check(box.Inventory.Transfer(kit,dest,dest.StorageStart) && dest.CountStorage(Item.急救包)==1,"拖动到指定仓储格");
            Check(dest.PickUp(Item.急救包,1) && dest.Count(Item.急救包)==1 &&
                dest.CountStorage(Item.急救包)==1,"拾取急救包不自动搬回已存补给");
            Check(dest.PickUp(Item.红枪,1) && dest.Equipped(0)?.kind==Item.红枪,"初次拾枪照常装备");
            Object.Destroy(box.gameObject);
            Object.Destroy(b);
        }

        static IEnumerator Play()
        {
            Check(H && H.arena.IsPolarity,"利维坦场景玩家已生成");
            var whale = H.arena.GetComponent<Leviathan>();
            whale.enabled = false;
            Inventory();
            PrepareInput();
            H.balance.每色初始备弹 = 0;
            H.balance.默认红色枪械 = PlayerBalance.RedGun.红色步枪;
            H.pack = new FieldPack(H.balance);
            H.pack.Equipped(0).rounds = 0;
            Call(H,"SyncGuns");
            Call(H,"RestoreSlotSilent",0);
            var loose = new GameObject("测试散落弹药").AddComponent<ArenaObject>();
            loose.类型 = Role.散落物资;
            loose.散落类型 = Item.红弹;
            loose.散落数量 = 5;
            loose.Use(H);
            Check(!loose.gameObject.activeSelf && H.pack.Count(Item.红弹)==5,"场景拾取进装备区");
            H.pack.Add(Item.红弹,11,false,true);
            H.pack.Add(Item.急救包,1,false,true);
            var kit = H.pack.items.Single(s=>s.kind==Item.急救包);
            int savedCell = kit.cell;
            Call(H,"SaveSupplies");
            yield return Input(Key.R);
            while (H.ReloadFraction>=0) yield return null;
            Check(H.Reloaded && H.magazine[0]==5 && H.pack.Count(Item.红弹)==0 &&
                H.pack.CountStorage(Item.红弹)==11,"R 换弹只消耗装备区");
            yield return Input(Key.B);
            Check(H.bag && !Captured,"B 打开装备管理");
            yield return Input(buttons:1);
            yield return Input(Key.B,1);
            Check(!H.bag && Captured,"B 关闭回锁");
            int fired = H.fired;
            var rotation = H.transform.rotation;
            yield return Input(buttons:1,turn:50);
            Check(H.fired==fired && Quaternion.Angle(rotation,H.transform.rotation)>.1f,"关闭后无需点击即可转向，长按不误开火");
            yield return Input();
            yield return Input(buttons:1);
            Check(H.fired==fired+1,"松开后第一次新点击可开火");
            yield return Input(Key.Tab);
            Check(H.wheel && !Captured,"Tab 轮盘释放鼠标");
            yield return Input(Key.Tab,2);
            yield return Input(buttons:2);
            Check(!H.wheel && Captured && !H.guard,"右键取消轮盘不误举盾");
            yield return Input();
            yield return Input(Key.Tab);
            yield return Input();
            Check(!H.wheel && Captured,"松开 Tab 回锁");
            var box = new GameObject("测试搜索").AddComponent<LootContainer>();
            H.Search(box);
            Check(H.Searching && H.bag && !Captured,"搜索时释放");
            yield return Input(Key.F);
            Check(!H.bag && !H.Searching && Captured,"F 关闭搜索回锁");
            yield return Input(Key.B);
            yield return Input(Key.Escape);
            Check(!H.bag && Captured,"Esc 关闭背包回锁");
            yield return Input();

            var hud = H.GetComponent<HunterHUD>();
            Call(H,"AttachDebugControls");
            var dev = H.GetComponent<DevDebugController>();
            H.Search(box);
            Call(dev,"TogglePopup");
            Call(dev,"TogglePopup");
            Check(H.bag && !Captured,"出生点弹窗收起后仍在下层搜索界面");
            yield return Input(Key.F);
            Check(!H.bag && Captured,"最后一层搜索关闭后回锁");
            yield return Input();
            Call(hud,"Block",0f);
            H.tuning = true;
            yield return null;
            H.tuning = false;
            H.Lock(true);
            Check(!Captured && H.StoryLocked,"调试层关闭不抢剧情弹窗鼠标");
            Call(H,"BeginSonnyReply");
            Check(Captured && H.StoryLocked,"等待回答时镜头可用，角色仍冻结");
            H.tuning = true;
            Check(!Captured,"回复期间调试面板优先");
            H.tuning = false;
            Check(Captured && H.StoryLocked,"调试面板关闭恢复回复镜头");
            Call(H,"EndSonnyReply");
            Call(hud,"ReleaseStory");
            H.tuning = true;
            yield return Input(Key.Escape);
            Check(!H.tuning && Captured && Time.timeScale>0,"Esc 收起调试面板还原战斗");
            yield return Input();
            H.cinematic = true;
            H.tuning = true;
            H.tuning = false;
            yield return Input();
            Check(!Captured,"过场冻结期间不强制抢回指针");
            H.cinematic = false;
            yield return Input();
            Check(Captured,"最后一层冻结解除后自动回锁");
            H.map=true; H.Lock(false);
            Call(H,"OnApplicationFocus",false);
            Call(H,"OnApplicationFocus",true);
            Check(!Captured,"切回地图保留鼠标");
            H.map=false; H.Lock(true);
            Call(H,"OnApplicationFocus",false);
            Check(!Captured,"失焦释放");
            Call(H,"OnApplicationFocus",true);
            Check(Captured,"切回战斗自动回锁");
            if (Application.isFocused)
            {
                Cursor.lockState=CursorLockMode.None;
                Cursor.visible=true;
                yield return Input();
                Check(Cursor.lockState==CursorLockMode.Locked && !Cursor.visible,"Unity 解除锁定后自动修复");
            }
            else Debug.Log("PLAYER SKIP batch editor has no foreground OS cursor");

            Check(H.pack.Move(kit,0),"手动移动仓储急救包");
            for (int i=0;i<8;i++) yield return Input(Key.W);
            var body = (Animator)Get(H.GetComponent<HunterBody>(),"animator");
            Check(H.LocalMoveVelocity.sqrMagnitude>1 && body.GetFloat("Speed")>.1f,"移动动画已开始");
            H.Hit(H.health+100,-1,Shot.近战,Vector3.forward);
            Check(Recovering && H.LocalMoveVelocity==Vector3.zero && !H.IsSprinting && !H.Sliding &&
                !H.Dashing && body.GetFloat("Speed")==0,"致死帧清零移动与动画");
            yield return Input();
            yield return Input();
            Check(body.GetCurrentAnimatorStateInfo(0).IsName("Idle"),"重构期间第三人称回待机");
            string Hands() => (string)typeof(Hunter).GetProperty("StudioAction",Access).GetValue(H);
            Check(Hands()=="持枪","第一人称步枪停止步态循环");
            while (Recovering) yield return null;
            Check(H.health>0 && H.pack.At(savedCell)?.kind==Item.急救包 && H.magazine[0]==0 &&
                H.pack.Count(Item.红弹)==5 && H.pack.CountStorage(Item.红弹)==11,"复活恢复保存格、弹堆与弹匣");
            for (int i=0;i<6;i++) yield return Input(Key.W);
            Check(H.LocalMoveVelocity.sqrMagnitude>1 && body.GetFloat("Speed")>.1f && Captured,"复活后移动、动画和回锁恢复");
            yield return Input();
            PodAudio(whale);
            H.Kill();
            Check(Recovering && H.LocalMoveVelocity==Vector3.zero,"直接死亡入口同步清零");

            var scene = EditorSceneManager.LoadSceneAsyncInPlayMode(
                "Assets/DarkWoods/Game/Scenes/新手教程关_巨构版.unity",
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            while (!scene.isDone || !H || !H.Prologue) yield return null;
            ((InputActionAsset)Get(H,"controls")).devices = new InputDevice[] {keys,mouse};
            Call(H,"OnApplicationFocus",true);
            var supply = new GameObject("序章拾取验证").AddComponent<ArenaObject>();
            supply.类型=Role.散落物资;
            supply.散落类型=Item.蓝弹;
            supply.散落数量=12;
            supply.Use(H);
            Check(supply.gameObject.activeSelf && H.pack.Count(Item.蓝弹)==0,"备弹前提前拾取不消耗物资");
            var signals = Get(H.GetComponent<HunterHUD>(),"signals");
            Call(signals,"Complete","备弹");
            supply.Use(H);
            Check(!supply.gameObject.activeSelf && H.pack.Count(Item.蓝弹)==12 && H.pack.CountStorage(Item.蓝弹)==0,
                "巨构序章实际拾取优先进入装备区");
            yield return Input(Key.Escape);
            Check(H.Frozen && !Captured,"序章暂停菜单释放鼠标");
            yield return Input();
            yield return Input(Key.Escape);
            Check(!H.Frozen && Captured,"Esc 返回序章战斗");
            yield return Input(Key.B);
            var menu = H.GetComponent<HunterHUD>();
            Call(menu,"OpenIndex");
            Check(H.StoryLocked && H.bag && !Captured,"背包上叠记忆收藏");
            Call(menu,"ReleaseStory");
            Check(H.bag && !Captured,"记忆收藏收起保留背包指针");
            yield return Input();
            yield return Input(Key.B);
            Check(!H.bag && Captured,"背包最终收起后回锁");
        }

        static void PodAudio(Leviathan whale)
        {
            whale.配置 = Object.Instantiate(whale.配置);
            whale.CurrentPhase.浮标总数 = 4;
            whale.CurrentPhase.蓝光数量 = 2;
            Call(whale,"Surface");
            Physics.SyncTransforms();
            var pods = (Dictionary<Collider,float>)Get(whale,"buoys");
            var blue = pods.First(b=>b.Value>0).Key;
            var white = pods.First(b=>b.Value==0).Key;
            void Shoot(Collider target,int color,float damage)
            {
                var ray = new Ray(target.bounds.center+Vector3.up*10,Vector3.down);
                if (!target.Raycast(ray,out var hit,20)) throw new Exception("未命中仓体碰撞盒");
                Call(H,"ResolveWeaponHit",hit,color,false,H.Weapon,damage,1f);
            }
            float life = whale.Life;
            int hits = H.hits;
            Shoot(blue,0,1);
            Check(H.hits==hits && blue.enabled && !H.confirmed,"异色不触发装甲命中");
            Shoot(blue,1,pods[blue]*.5f);
            var audio = Get(H,"combatImpactAudio");
            var contacts = (AudioSource[])Get(audio,"contacts");
            Check(H.confirmed && H.hits==hits+1 && whale.Life==life && (int)Get(audio,"strike")==1 &&
                contacts[0].clip && contacts[0].clip.name=="Plate1","正常命中走巡逻机装甲音源，首领血量不变");
            Shoot(blue,1,100000);
            Check(!blue.enabled && GameObject.Find("残骸 · Pod") && !Object.FindFirstObjectByType<DeathBlast>() &&
                (int)Get(audio,"strike")==1 && Get(audio,"fracture") is AudioClip clip && clip.name=="Break",
                "击破切换巡逻机断裂声，不叠加装甲声或旧爆炸");
            Shoot(white,1,1);
            Check(!white.enabled && !H.confirmed && (int)Get(audio,"strike")==1,"白仓误击不触发装甲确认声");
        }
    }
}
