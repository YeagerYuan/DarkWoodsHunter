using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace DarkWoods.EditorTools
{
    public static partial class DeviceCheck
    {
        static IEnumerator CardsTest()
        {
            var chapter = Resources.Load<SonnyChapter>("Sonny");
            var keys = chapter.档案.Select(c => c.编号).ToArray();
            Check(keys.Distinct().Count() == 8 && !keys.Intersect(new[] {"blade","zero","one"}).Any(), "archive migration");
            var port = Hero.arena.GetComponent<HypnosPort>();
            var hud = Hero.GetComponent<HunterHUD>();
            var panel = ((UIDocument)typeof(HunterHUD).GetField("document", Private).GetValue(hud)).panelSettings;
            var root = (VisualElement)typeof(HunterHUD).GetField("root", Private).GetValue(hud);
            var output = RenderTexture.GetTemporary(1440, 810, 24);
            var original = panel.targetTexture;
            panel.targetTexture = output;
            string[] ids = { "babbage","leviathan","hermes" };
            var props = new[] { port.工业核心掉落点, port.守卫核心掉落点, port.通讯核心掉落点 };
            var finish = typeof(HypnosPort).GetMethod("Finish", Private);
            var take = typeof(HypnosPort).GetMethod("TookToken", Private);
            var queue = (Queue<SonnyChapter.Card>)typeof(HunterHUD).GetField("grant", Private).GetValue(hud);
            for (int i=0; i<ids.Length; i++)
            {
                string key = "DWH.Archive.1." + ids[i];
                PlayerPrefs.DeleteKey(key);
                take.Invoke(port, new object[] {props[i]});
                Check(!PlayerPrefs.HasKey(key), ids[i]+" locked before kill");
                finish.Invoke(port, new object[] {"P"+(i+1)});
                Check(props[i].gameObject.activeSelf && !PlayerPrefs.HasKey(key), ids[i]+" waiting for pickup");
                props[i].Use(Hero);
                Check(PlayerPrefs.GetInt(key) == 1 && queue.Single().编号 == ids[i],
                    ids[i]+" picked and recorded");
                for(int f=0; f<600 && !Hero.StoryLocked; f++) yield return null;
                for(int f=0; f<17; f++) yield return null;
                var scroll = root.Q<ScrollView>(className:"archive-list");
                Check(Hero.StoryLocked && scroll != null && root.Q<Label>(className:"archive-title").text ==
                    chapter.档案.Single(c=>c.编号==ids[i]).标题, ids[i]+" opens");
                var prev = RenderTexture.active;
                RenderTexture.active = output;
                var tex = new Texture2D(output.width, output.height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0,0,output.width,output.height),0,0); tex.Apply();
                System.IO.File.WriteAllBytes("Logs/"+ids[i]+".png", tex.EncodeToPNG());
                Object.Destroy(tex);
                RenderTexture.active = prev;
                if (scroll.verticalScroller.highValue>0)
                {
                    scroll.scrollOffset = new Vector2(0,scroll.verticalScroller.highValue);
                    yield return null;
                    Check(scroll.scrollOffset.y>0, ids[i]+" scroll");
                }
                var accept = typeof(HunterHUD).GetField("acceptAt", Private);
                while (Time.unscaledTime < (float)accept.GetValue(hud)) yield return null;
                ((System.Action)typeof(HunterHUD).GetField("modalConfirm", Private).GetValue(hud))();
                while (Time.unscaledTime < (float)accept.GetValue(hud)) yield return null;
                yield return null;
                take.Invoke(port,new object[]{ props[i] });
                Check(!Hero.StoryLocked && PlayerPrefs.GetInt(key)==2 && queue.Count==0, ids[i]+$" persists once locked={Hero.StoryLocked} state={PlayerPrefs.GetInt(key)} queued={queue.Count}");
            }
            panel.targetTexture = original;
            RenderTexture.ReleaseTemporary(output);
        }

        static IEnumerator Placement()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/DarkWoods/Game/Prefabs/关卡物资/记忆体电脑.prefab");
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.position = Hero.transform.position + Vector3.up * 60;
            floor.transform.localScale = new Vector3(32, 1, 10);
            var orientation = Quaternion.Euler(0, 17, 0);
            var stations = new MemoryTerminal[3];
            Vector3 Point(int i) => floor.transform.position + new Vector3(8 * (i - 1), .5f, 0);
            for (int i = 0; i < stations.Length; ++i)
                stations[i] = Object.Instantiate(prefab, Point(i), orientation).GetComponent<MemoryTerminal>();
            stations[2].复活位置 = null;
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.position = Point(1) + orientation * new Vector3(-1.6f, 1, 0);
            wall.transform.localScale = new Vector3(1, 2, 1);
            Physics.SyncTransforms();
            yield return null;
            yield return null;
            for (int i = 0; i < stations.Length; i++)
            {
                var desk = stations[i];
                Check(Vector3.Distance(desk.transform.position, Point(i)) < .001f &&
                    Quaternion.Angle(desk.transform.rotation, orientation) < .01f &&
                    Vector3.Distance(desk.屏幕.transform.parent.position, Point(i)) < .001f, "fixed desk " + i);
                var printer = (Component)typeof(MemoryTerminal).GetField("printer", Private).GetValue(desk);
                if (i == 2) Check(!printer, "unbound desk only");
                else
                {
                    var offset = desk.transform.InverseTransformPoint(printer.transform.position);
                    Check(Mathf.Abs(offset.x - (i == 0 ? -1.55f : 1.55f)) < .01f &&
                        Vector3.Distance(printer.transform.position, desk.复活位置.position) < .15f,
                        $"printer {i} and spawn {offset:F2}");
                }
                Object.Destroy(desk.gameObject);
            }
            Object.Destroy(floor);
            Object.Destroy(wall);
        }

        static IEnumerator Supplies()
        {
            var box = new GameObject("转移测试").AddComponent<LootContainer>();
            box.行 = 6;
            box.初始物资.Add(new LootEntry { 物品 = Item.沙漠之蝎红, 数量 = 1 });
            var hud = Hero.GetComponent<HunterHUD>();
            var root = (VisualElement)typeof(HunterHUD).GetField("root", Private).GetValue(hud);
            var transfer = typeof(HunterHUD).GetMethod("TakeAll", Private);
            var original = Hero.pack;
            Hero.pack = new FieldPack(Hero.balance);
            Hero.Search(box);
            var ammo = Hero.pack.Count(Item.红弹);
            box.Inventory.items.First(s => s.kind == Item.沙漠之蝎红).rounds = 7;
            for (int i = 0; i < 4; ++i) yield return null;
            transfer.Invoke(hud, new object[] { box });
            Check(!root.Q<Button>("takeAll").enabledSelf && box.Inventory.items.Count == 4, "no early transfer");
            box.SearchFor(30);
            for (int i = 0; i < 5; i++) yield return null;
            var button = root.Q<Button>("takeAll");
            Check(button.enabledSelf && button.worldBound.yMax < root.Q("packFooterRule").worldBound.yMin,
                $"enabled below container {button.worldBound}");
            var panel = ((UIDocument)typeof(HunterHUD).GetField("document", Private).GetValue(hud)).panelSettings;
            var target = RenderTexture.GetTemporary(1600, 900, 24);
            panel.targetTexture = target;
            for (int i = 0; i < 5; ++i) yield return null;
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            var pixels = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            pixels.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
            pixels.Apply();
            System.IO.Directory.CreateDirectory("Logs/Memory122803");
            System.IO.File.WriteAllBytes("Logs/Memory122803/Transfer.png", pixels.EncodeToPNG());
            RenderTexture.active = previous;
            panel.targetTexture = null;
            RenderTexture.ReleaseTemporary(target);
            Object.Destroy(pixels);
            var keyboard = InputSystem.AddDevice<Keyboard>();
            bool pending = true;
            void PressSpace()
            {
                if (!pending || InputState.currentUpdateType != InputUpdateType.Dynamic) return;
                pending = false;
                keyboard.MakeCurrent();
                InputState.Change(keyboard, new KeyboardState(UnityEngine.InputSystem.Key.Space), InputUpdateType.Dynamic);
            }
            InputSystem.onAfterUpdate += PressSpace;
            for (int i = 0; i < 3; ++i) yield return null;
            InputSystem.onAfterUpdate -= PressSpace;
            InputSystem.RemoveDevice(keyboard);
            Check(box.Inventory.items.Count == 0 && Hero.pack.Count(Item.红弹) == ammo + 12 &&
                Hero.pack.items.Any(s => s.kind == Item.沙漠之蝎红 && s.rounds == 7) &&
                !root.Q<Button>("takeAll").enabledSelf,
                $"Space, ammo priority, magazine and empty state pending={pending} left={box.Inventory.items.Count} red={ammo}->{Hero.pack.Count(Item.红弹)}");
            box.Inventory.StoreGroup(Item.蓝弹, 3);
            typeof(HunterHUD).GetMethod("RefreshPack", Private).Invoke(hud, null);
            yield return null;
            yield return null;
            button = root.Q<Button>("takeAll");
            int blue = Hero.pack.Count(Item.蓝弹);
            using (var down = PointerDownEvent.GetPooled(new Event { type = EventType.MouseDown,
                mousePosition = button.worldBound.center, button = 0 })) button.SendEvent(down);
            using (var up = PointerUpEvent.GetPooled(new Event { type = EventType.MouseUp,
                mousePosition = button.worldBound.center, button = 0 })) button.SendEvent(up);
            yield return null;
            Check(box.Inventory.items.Count == 0 && Hero.pack.Count(Item.蓝弹) == blue + 3, "pointer click transfers supplies");
            {
                var full = Hero.pack = new FieldPack(Hero.balance, true);
                full.Add(Item.红弹, full.GearStart * 60 - 3, true);
                box.Inventory.StoreGroup(Item.红弹, 12);
                transfer.Invoke(hud, new object[] { box });
                transfer.Invoke(hud, new object[] { box });
                Check(box.Inventory.items.Single().count == 9 && full.Count(Item.红弹) + full.CountStorage(Item.红弹)
                    == full.GearStart * 60, "partial stack retained without duplication");
                full.Spend(Item.红弹, 2);
                var spare = full.items.First(s => full.Tactical(s) == false && s.kind == Item.红弹);
                spare.count -= 12;
                transfer.Invoke(hud, new object[] { box });
                Check(box.Inventory.items.Count == 0 && spare.count == 55 && full.Count(Item.红弹) == full.StorageStart * 60,
                    "top up tactical first, put remainder in storage");
            }
            Hero.pack = original;
            Hero.bag = false;
            Object.Destroy(box.gameObject);
            yield return null;
        }

        static IEnumerator Breaks()
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.position = Hero.transform.position + Vector3.up * 50;
            floor.transform.localScale = new Vector3(24, 1, 24);
            Vector3 at = floor.transform.position + Vector3.up * .5f;
            foreach (var name in new[] { "redBike", "bluebike", "机械蝠鲼", "加工型动力机" })
            {
                var data = AssetDatabase.LoadAssetAtPath<MonsterData>("Assets/DarkWoods/Game/Data/" + name + ".asset");
                var unit = Hero.arena.Spawn(data, at + (data.飞行蝠鲼 ? Vector3.up * 2 : Vector3.zero));
                typeof(Monster).GetField("spawnSettings", Private).SetValue(unit,
                    new SpawnSettings { 允许移动 = false, 允许攻击 = false });
                for (int i = 0; i < 4; i++) yield return null;
                Physics.SyncTransforms();
                var col = unit.GetComponentsInChildren<Collider>().First(c => c.enabled && !c.isTrigger);
                var ray = new Ray(col.bounds.center + Vector3.forward * 5, Vector3.back);
                Check(col.Raycast(ray, out var hit, 10), "hit " + name);
                var method = typeof(Hunter).GetMethod("ResolveWeaponHit", Private);
                void Fire(float damage) => method.Invoke(Hero, new object[] { hit, unit.polarity, false, Hero.Weapon, damage, 1f });
                float hp = unit.health;
                Fire(1);
                Check(unit.health > 0 && unit.health < hp, "nonlethal " + name);
                Fire(100000);
                var key = data.飞行蝠鲼 ? "Ray" : data.种类 == Family.共享单车 ? "Bike" : "Mill";
                var wreck = GameObject.Find("残骸 · " + key);
                Check(wreck && wreck.transform.childCount == (key == "Mill" ? 7 : 4) &&
                    !wreck.GetComponentInChildren<Collider>() && !Object.FindFirstObjectByType<DeathBlast>() &&
                    !unit.gameObject.activeSelf, "visual wreck only " + name);
                var part = wreck.transform.Find(key == "Mill" ? "Rotor" : key == "Ray" ? "Port" : "WheelFront");
                var pos = part.position;
                for (int i = 0; i < 8; ++i) yield return null;
                Check((pos - part.position).sqrMagnitude > .01f, "rigid motion " + name);
                Shot(name, wreck.transform, new(2, 2, 5), Vector3.up * (data.飞行蝠鲼 ? .15f : 1), 43);
                for (int i = 0; i < 61; ++i) yield return null;
                Check(!wreck, "wreck retired " + name);
            }

            foreach (bool sweeper in new[] { false, true })
            {
                int color = sweeper ? 1 : 0;
                var bolt = (EnemyBolt)typeof(EnemyBolt).GetMethod("Spawn", BindingFlags.NonPublic | BindingFlags.Static)
                    .Invoke(null, new object[] { Hero.transform, DarkWoods.Shot.机械鼠, color, at + Vector3.up * .14f,
                        at + Vector3.forward, 1f, 1f, 120f, sweeper });
                Check(!bolt.Intercept(1 - color) && bolt.Intercept(color) && !bolt.Intercept(color), "one matching interception " + color);
                var wreck = GameObject.Find("残骸 · " + (sweeper ? "Sweeper" : "Rat"));
                Check(wreck && wreck.transform.childCount == 3, "two detachable axles " + color);
                for (int i = 0; i < 6; ++i) yield return null;
                Shot("Tracker" + color, wreck.transform, new(.4f, .7f, 1.4f), Vector3.up * .26f, 49);
            }
            var white = EnemyBolt.FireFrom(Hero.transform, DarkWoods.Shot.空中追踪, 0, at, at + Vector3.forward, 1, 1, 120);
            Check(!white.Intercept(0) && !white.Intercept(1), "white tracker unchanged");
            Object.Destroy(white.gameObject);
            Object.Destroy(floor);
        }
    }
}
