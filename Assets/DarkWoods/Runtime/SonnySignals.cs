using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace DarkWoods
{
    // Chapter-local observations survive the player's checkpoint respawn.
    internal sealed partial class SonnySignals
    {
        static SonnySignals active;
        readonly HashSet<string> seen=new();
        readonly Hunter h;
        readonly SonnyChapter data;
        readonly MemoryTerminal first,second;
        readonly ColorGate door,last;
        readonly MonsterGate gate;
        readonly Transform helicopter;
        readonly HelicopterRotor rotor;
        public SonnySignals(Hunter player,SonnyChapter chapter)
        {
            h=player;data=chapter;active=this;
            T Closest<T>(Vector3 p) where T:Component => Object.FindObjectsByType<T>(FindObjectsSortMode.None)
                .Where(x=>x.gameObject.scene==h.arena.gameObject.scene)
                .OrderBy(x=>(x.transform.position-p).sqrMagnitude).FirstOrDefault();
            second=Closest<MemoryTerminal>(new(101,19,122));
            first=Object.Instantiate(data.首台终端,data.终端位置,Quaternion.Euler(0,180,0)).GetComponentInChildren<MemoryTerminal>();
            if (first)
            {
                if (!first.复活位置)
                {
                    var anchor = new GameObject("首台终端复活朝向").transform;
                    anchor.SetParent(first.transform, false);
                    anchor.position = first.transform.position + first.transform.forward * 1.25f;
                    first.复活位置 = anchor;
                }
                first.复活位置.rotation = Quaternion.identity;
            }
            door=Closest<ColorGate>(new(3,0,125));last=Closest<ColorGate>(new(19,0,136));
            gate=Closest<MonsterGate>(new(62,8,121));
            rotor = Closest<HelicopterRotor>(new(185, 51, 108));
            if (rotor) helicopter = rotor.transform;
            else
            {
                foreach (var rootObj in h.arena.gameObject.scene.GetRootGameObjects())
                    foreach (var t in rootObj.GetComponentsInChildren<Transform>(true))
                        if (t.name.Contains("直升机")) { helicopter = t; break; }
            }
            PrepareTutorial();
            PrepareEncounters(Closest<PassageDoor>(new(97,-23,106)), Closest<MonsterGate>(new(132,-11,106)));
            var point=data.急救包位置;
            if(Physics.Raycast(point+Vector3.up*1.8f,Vector3.down,out var ground,4,-1,QueryTriggerInteraction.Ignore))
                point=ground.point;
            var kit=practiceKit=new GameObject("Sonny · 医疗补给");kit.transform.position=point;
            kit.AddComponent<ArenaObject>().类型=Role.急救包;
            Effects.Shape("箱体",PrimitiveType.Cube,kit.transform,new(0,.16f,0),new(.61f,.31f,.43f),new(.74f,.12f,.064f));
            Effects.Shape("密封",PrimitiveType.Cube,kit.transform,new(0,.22f,0),new(.62f,.03f,.44f),new(.094f,.104f,.12f));
            for(int i=0;i<2;i++)Effects.Shape("十字",PrimitiveType.Cube,kit.transform,new(0,.32f,0),i==0?new(.23f,.015f,.069f):new(.069f,.015f,.23f),Color.white);
            var col=kit.AddComponent<BoxCollider>();col.center=Vector3.up*.16f;col.size=new(.62f,.32f,.45f);col.isTrigger=true;
            h.arena.RefreshObjects();
        }
        internal void Dispose()
        {
            if (roomEntrance) roomEntrance.Opened -= StartMachineRoom;
            if (active == this) active = null;
        }
        bool NearHelicopter(Hunter player)
        {
            if (!player || !helicopter || player.gameObject.scene != h.arena.gameObject.scene) return false;
            Vector3 d = player.transform.position - helicopter.position;
            return new Vector2(d.x, d.z).sqrMagnitude <= 7.5f * 7.5f && Mathf.Abs(d.y) <= 4.5f;
        }
        internal static Transform BoardingPoint => active?.helicopter;
        internal static string HelicopterPrompt(Hunter player)
        {
            if (active == null || !active.NearHelicopter(player)) return "";
            if(!active.CanBoard)return "";
            return "[F] 登上直升机 · 前往修普诺斯港";
        }
        internal static bool TryBoardHelicopter(Hunter player)
        {
            if (active == null || !active.NearHelicopter(player)) return false;
            if(!active.Permit(active.CanBoard))return true;
            active.seen.Add("已登机");
            if (active.rotor) active.rotor.启动();
            player.Sound("S_ShieldResonance");
            if (player.TryGetComponent<HunterHUD>(out var hud)) hud.OpenTutorialFinale();
            return true;
        }
    }
}
