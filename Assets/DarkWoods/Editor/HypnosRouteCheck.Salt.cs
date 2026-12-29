#if UNITY_EDITOR_WIN
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using Object=UnityEngine.Object;

namespace DarkWoods.EditorTools
{
    public static partial class HypnosRouteCheck
    {
        // Salt is complete. Use the actual gates, color switches and reward chests in the port.
        public static void RunSalt()
        {
            if(!Application.isBatchMode)throw new InvalidOperationException("仅用于隔离的批处理验收");
            SessionState.SetBool(Key+".Salt",true);
            Run();
        }

        static HypnosPort.Room RoomFor(string id)=>port.遭遇.Single(x=>x.编号==id);
        static Monster[] Guards()=>Object.FindObjectsByType<Monster>(FindObjectsSortMode.None)
            .Where(x=>x.health>0 && x.gameObject.activeInHierarchy).ToArray();

        static void WaveText(string key,int n)
        {
            var hud=hero.GetComponent<HunterHUD>();
            // 批处理以固定游戏步长推进，真实时间可能还未到 HUD 的下一次刷新。
            typeof(HunterHUD).GetMethod("UpdateReadouts",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(hud,null);
            var battle=(VisualElement)typeof(HunterHUD).GetField("battle",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(hud);
            var title=battle.Q<Label>("title").text;
            var tip=battle.Q<Label>("scenario").text;
            if (key == "RD03" && RoomFor(key).波次.GetComponent<RoadTraining>().NeedsParry)
                Check(tip == SonnyDialogue.Load().混合拦截.台词 && !tip.Contains("箭头"), "RD03 Sonny "+tip);
            string zone=key switch { "E5"=>"外堤", "E4"=>"转运廊", "E6"=>"冷却井", "E7"=>"档案坡道",
                "RD01"=>"单车拦截", "RD02"=>"汽车反弹", "RD03"=>"混合拦截", _=>throw new Exception(key) };
            Check(battle.Q("encounter").style.display.value!=DisplayStyle.None &&
                battle.Q("objCrest").style.display.value==DisplayStyle.None && title==$"{zone}　·　第 {n}/6 波",
                $"{key} hud {n} {title}");
        }

        static void ClearGuardsByColor(string id,Monster[] alive)
        {
            foreach(var unit in alive)
            {
                var hit=unit.GetComponentsInChildren<Collider>().First(c=>c.enabled);
                float hp=unit.health;
                unit.Hit(hit,1-unit.polarity,9999,1);
                if(unit.health!=hp)throw new Exception(id+" 异色命中 "+unit.name);
                unit.Hit(hit,unit.polarity,9999,1);
                if(unit.health>0)throw new Exception(id+" 同色无法命中 "+unit.name+" "+unit.polarity);
            }
        }

        static IEnumerable SaltFight(string key,Vector3 start,int firstWave=1,float elapsedRest=0)
        {
            var room=RoomFor(key);
            var gate=room.波次;
            Check(gate.TotalWaves==6 && gate.波次.Select(x=>x.名称).Distinct().Count()==6,key+" six distinct waves");
            Place(start);
            float cleared=Time.time-elapsedRest;
            for(int n=firstWave;n<=6;n++)
            {
                var wave=gate.波次[n-1];
                for(int i=0;i<160 && gate.WavesStarted<n;i++)yield return null;
                float pause=Time.time-cleared;
                Check(gate.WavesStarted==n && pause+.04f>=wave.整备秒数 && !gate.Unlocked && !gate.Reward.Granted,
                    $"{key} wave {n}: {wave.名称} pause={pause:F2}s");
                if(n==firstWave && elapsedRest>0)
                    Check(pause<=wave.整备秒数+.17f,
                        $"{key} resumed remaining interval: before={elapsedRest:F2}s after={pause-elapsedRest:F2}s");
                for(int i=0;i<240 && gate.HasPendingSpawns;i++)yield return null;
                for(int i=0;i<9;i++)yield return null;
                var alive=Guards();
                Check(!gate.HasPendingSpawns && alive.Length==wave.怪物清单.Sum(x=>x.数量) &&
                    alive.All(x=>x.transform.position.y>-.5f && room.触发区.中心 &&
                        Vector3.Distance(x.transform.position,room.触发区.中心.position)<22),
                    $"{key} wave {n} alive={alive.Length} "+string.Join(" ",alive.Select(x=>x.name+x.transform.position)));
                WaveText(key,n);
                if(n==3 || n==6)
                {
                    var average=alive.Aggregate(Vector3.zero,(sum,x)=>sum+x.transform.position)/alive.Length;
                    CaptureFrame("Salt_"+key+"_"+n,average);
                }
                ClearGuardsByColor(key,alive);
                cleared=Time.time;
                yield return null;
            }
            for(int i=0;i<125 && !Flag(key);i++)yield return null;
            Check(Flag(key) && gate.Unlocked,key+" six waves clear");
            for(int i=0;i<36;i++)yield return null;
            Chest(gate.Reward,key);
            var chest=gate.Reward.Chest;
            Check(chest.箱盖 && !chest.Opened && !chest.Opening,key+" closed before interaction");
            if(key=="E5")
                foreach(var _ in OpenReward(chest))yield return null;
        }

        static IEnumerable OpenReward(LootContainer chest)
        {
            var source=chest.GetComponent<ArenaObject>();
            var start=chest.箱盖.localRotation;
            var hud=hero.GetComponent<HunterHUD>();
            var panel=(VisualElement)typeof(HunterHUD).GetField("bag",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(hud);
            void Photo(string pose)
            {
                var cam=hero.eye;
                var origin=cam.transform.position;
                var fov=cam.fieldOfView;
                try
                {
                    cam.fieldOfView=47;
                    cam.transform.position=chest.transform.TransformPoint(.23f,1.03f,-1.02f);
                    CaptureFrame("Salt_Chest_"+pose,chest.transform.position+Vector3.up*.29f);
                }
                finally
                {
                    cam.fieldOfView=fov;
                    cam.transform.position=origin;
                }
            }
            Photo("Closed");
            source.Use(hero);
            for(int i=0;i<7;i++)yield return null;
            float angle=Quaternion.Angle(start,chest.箱盖.localRotation);
            Check(hero.bag && chest.Opening && angle>1 && angle<85 &&
                panel.style.display.value==DisplayStyle.None,"first search shows moving lid before menu "+angle);
            Photo("Moving");
            for(int i=0;i<21;i++)yield return null;
            Check(chest.Opened && !chest.Opening && chest.Revealed>0 &&
                panel.style.display.value!=DisplayStyle.None && source.ActionText.Contains("已开启"),
                "search continues behind opening animation and reveals inventory");
            hero.bag=false;
            hero.Lock(true);
            yield return null;
            Photo("Open");
            Check(Quaternion.Angle(start,chest.箱盖.localRotation)>85 && !hero.bag,"lid stays up after closing inventory");
        }

        static IEnumerable RoadFight(RoadTraining road)
        {
            string key=road.编号;
            var gate=road.主门;
            Check(road.波次.Length==6 && gate && gate==RoomFor(key).波次 && gate.GetComponent<RoadTraining>()==road,key+" six road waves");
            var center=road.触发区.中心.position;
            Place(new Vector3(center.x,.12f,center.z));
            for(int n=0;n<6;n++)
            {
                for(int i=0;i<360 && (!road.Running || road.Resting || road.WaveIndex<n);i++)yield return null;
                Check(road.Running && !road.Resting && road.WaveIndex==n && !gate.Unlocked &&
                    !gate.Reward.Granted && !TrafficNexus.Instance.Active,key+" start "+(n+1));
                var group=road.波次[n];
                for(int i=0;i<8;i++)yield return null;
                WaveText(key,n+1);
                var active=road.Bikes.Where(x=>x && x.health>0).ToArray();
                Check(active.Length==(group.红单车?1:0)+(group.蓝单车?1:0),key+" bikes "+active.Length);
                ClearGuardsByColor(key,active);
                if(group.汽车?.拦截)
                {
                    Place(group.汽车.拦截.position);
                    hero.guard=true;
                    hero.slot=group.蓝车?1:0;
                    hero.stamina=hero.balance.体力上限;
                }
                for(int i=0;i<410 && road.WaveIndex==n && road.Running && !road.Resting;i++)yield return null;
                hero.guard=false;
            }
            for(int i=0;i<120 && !Flag(key);i++)yield return null;
            for(int i=0;i<45;i++)yield return null;
            var doors=road.transform.parent.GetComponentsInChildren<PassageDoor>();
            Check(Flag(key) && gate.Unlocked && road.Completed && !road.Running &&
                road.Returns==road.波次.Count(x=>x.汽车?.来车) && doors.Length==2 && doors.All(d=>d.FullyOpen),
                $"{key} gates open, returns={road.Returns}");
            Chest(gate.Reward,key);
        }

        static IEnumerator SaltRoute()
        {
            for(int i=0;i<60;i++)yield return null;
            port=Object.FindFirstObjectByType<HypnosPort>();
            Check(port && hero && hero.arena.UsesMonsterGates,"port boot");
            var finish=typeof(HypnosPort).GetMethod("Finish",BindingFlags.Instance|BindingFlags.NonPublic);
            finish.Invoke(port,new object[]{"E3"});
            hero.enabled=false;
            var main=new Vector3(52,.12f,96);
            Place(main);
            for(int i=0;i<25;i++)yield return null;
            var direct=RoomFor("E4").波次;
            var first=Guards();
            Check(direct.WavesStarted==1 && !Flag("E5") && !direct.HasPendingSpawns &&
                first.Length==direct.波次[0].怪物清单.Sum(x=>x.数量),"E4 accessible without optional E5");
            WaveText("E4",1);
            ClearGuardsByColor("E4 wave 1",first);
            // 在整备间歇中途去外堤，回转运廊后只等待剩余时间，不能重刷第一波。
            float cleared=Time.time;
            while(Time.time-cleared<direct.波次[1].整备秒数*.5f)yield return null;
            float elapsed=Time.time-cleared;
            Place(new Vector3(52,.12f,56));
            for(int i=0;i<35;i++)yield return null;
            Check(direct.WavesStarted==1 && !direct.Unlocked && !direct.Reward.Granted && Guards().Length==0,
                "E4 interval suspended away from room");
            foreach(var _ in SaltFight("E5",new Vector3(103,.1f,70)))yield return null;
            Check(direct.WavesStarted==1 && !direct.Unlocked && !Flag("E4") && Guards().Length==0,
                "E4 retained while E5 was cleared");
            foreach(var _ in SaltFight("E4",main,2,elapsed))yield return null;
            foreach(var _ in Switch("B2"))yield return null;
            var roads=Object.FindObjectsByType<RoadTraining>(FindObjectsSortMode.None).OrderBy(x=>x.编号).ToArray();
            Check(roads.Length==3,"three linked road encounters");
            foreach(var road in roads)
                foreach(var _ in RoadFight(road))yield return null;
            finish.Invoke(port,new object[]{"P3"});
            foreach(var _ in SaltFight("E6",new Vector3(-104,.12f,210)))yield return null;
            foreach(var _ in Switch("R2"))yield return null;
            foreach(var _ in SaltFight("E7",new Vector3(-101,.12f,254)))yield return null;
            foreach(var _ in Switch("B3"))yield return null;
            Check(Guards().Length==0 && roads.All(x=>!x.Incoming && !x.Running) &&
                new[]{"E5","E4","RD01","RD02","RD03","E6","E7"}.All(Flag),"all seven rooms completed without leftovers");
            hero.enabled=true;
        }
    }
}
#endif
