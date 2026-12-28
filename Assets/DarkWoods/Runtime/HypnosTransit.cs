using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkWoods
{
    // Exists only between a port departure and return. Direct entry into either boss scene is unchanged.
    [AddComponentMenu("")]
    public sealed class HypnosTransit : MonoBehaviour
    {
        static HypnosTransit current;
        internal static bool FromPort(Scene s) => current && s.path==current.battle;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetRunner()=>current=null;
        string harbour,battle,id;
        HashSet<string> flags;
        Dictionary<string,EncounterReward.State> rewards;
        Pose exit;
        bool loaded,returning,sawPillar;
        float leaveAt=-1;
        Arena arena;
        float health,stamina,maximum;
        bool campaign;
        int slot;
        readonly int[] selected=new int[3];
        readonly List<Stack> pack=new();
        void Snapshot(Hunter h)
        {
            health=h.health;stamina=h.stamina;slot=h.slot;
            campaign=h.InCampaign;
            maximum=h.balance.生命上限;
            pack.Clear();
            foreach(var it in h.pack.items)
                pack.Add(new Stack{cell=it.cell,kind=it.kind,count=it.count,vertical=it.vertical,rounds=it.rounds});
            for(int i=0;i<selected.Length;i++)selected[i]=h.pack.Equipped(i)?.cell??-1;
        }
        void Apply(Hunter h)
        {
            h.pack.items.Clear();
            foreach(var it in pack)
                h.pack.items.Add(new Stack{cell=it.cell,kind=it.kind,count=it.count,vertical=it.vertical,rounds=it.rounds});
            for(int i=0;i<selected.Length;i++)if(selected[i]>=0)h.pack.ChooseCell(i,selected[i]);
            h.SyncGuns();h.RestoreSlotSilent(slot);
            h.InCampaign=campaign;
            if(campaign)h.balance.生命上限=maximum;
            h.health=Mathf.Clamp(health,1,h.balance.生命上限);
            h.stamina=Mathf.Clamp(stamina,0,h.balance.体力上限);
        }
        static bool Load(string scene)
        {
            if(string.IsNullOrEmpty(scene))return false;
            try
            {
#if UNITY_EDITOR
                if(SceneUtility.GetBuildIndexByScenePath(scene)<0)
                    return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(scene,new LoadSceneParameters(LoadSceneMode.Single))!=null;
#endif
                return SceneManager.LoadSceneAsync(scene,LoadSceneMode.Single)!=null;
            }
            catch(Exception error){Debug.LogException(error);return false;}
        }
        internal static bool Enter(HypnosPort port,HypnosPort.Visit visit,Hunter h)
        {
            if(current||!h||h.health<=0)return false;
            var go=new GameObject("修普诺斯港 · 战场往返");
            DontDestroyOnLoad(go);
            var r=current=go.AddComponent<HypnosTransit>();
            r.harbour=port.gameObject.scene.path;r.battle=visit.场景;r.id=visit.编号;
            r.flags=port.Capture();
            r.rewards=port.CaptureRewards();
            r.exit=new Pose(visit.回程.position,visit.回程.rotation);
            r.Snapshot(h);
            if(!Load(r.battle)){Destroy(go);current=null;return false;}
            h.cinematic=true;
            if(!h.portHUD)h.Notice(visit.标题);
            return true;
        }
        void Update()
        {
            if(returning)return;
            string path=SceneManager.GetActiveScene().path;
            if(path!=battle)
            {
                if(loaded||path!=harbour)Destroy(gameObject);
                return;
            }
            var h=Hunter.Current;
            if(!h||h.gameObject.scene.path!=battle)return;
            if(!loaded)
            {
                if(id!=NyxPortal.Battle && h.TryGetComponent<HunterHUD>(out var hud))hud.JoinPort(id);
                Apply(h);arena=h.arena;loaded=true;
                if(arena.Nyx)h.SaveSupplies();
            }
            // Nyx stays in the tower through both endings. Only a manual retreat returns to port.
            if(!arena || id==NyxPortal.Battle)return;
            if(arena.Boss)sawPillar=true;
            var nexus=TrafficNexus.Instance;
            bool cleared=id=="P3"?nexus&&nexus.Cleared:sawPillar&&!arena.Boss&&h.health>0;
            if(cleared&&leaveAt<0)
            {
                leaveAt=Time.unscaledTime+2.5f;
                h.Notice("首领已击败　·　即将返回修普诺斯港");
            }
            if(leaveAt>=0 && Time.unscaledTime>=leaveAt)Return(true);
        }
        void Return(bool won)
        {
            if(returning)return;
            var h=Hunter.Current;
            if(h && h.health>0)Snapshot(h);
            if(won)flags.Add(id);
            Time.timeScale=1;
            returning=Load(harbour);
            if(returning && h)h.cinematic=true;
            if(!returning){leaveAt=-1;if(h)h.Notice("返港失败，请检查修普诺斯港场景");}
        }
        internal static bool TryLeave()
        {
            if(!current||SceneManager.GetActiveScene().path!=current.battle)return false;
            if(current.arena && current.arena.Nyx && current.arena.Nyx.Action==NyxEncounter.Move.沉眠)return true;
            current.Return(current.leaveAt>=0 ||
                (current.id=="P3" && TrafficNexus.Instance && TrafficNexus.Instance.Cleared));
            return true;
        }
        internal static void Restore(HypnosPort port,Hunter h)
        {
            var r=current;
            if(!r || !r.returning || port.gameObject.scene.path!=r.harbour)return;
            port.done.UnionWith(r.flags);
            port.rewards=r.rewards;
            r.Apply(h);
            var controller=h.GetComponent<CharacterController>();
            bool on=controller&&controller.enabled;
            if(on)controller.enabled=false;
            h.transform.SetPositionAndRotation(r.exit.position,r.exit.rotation);
            if(on)controller.enabled=true;
            h.SetCheckpoint(r.exit.position,r.exit.rotation);
            h.Notice(!port.Met(r.id) || r.id==NyxPortal.Battle ? "已撤回战场入口" :
                r.id=="P1"?"炉门解除　·　向北穿过旧泵庭":"中枢停机　·　沿西路进入冷却井");
            current=null;Destroy(r.gameObject);
        }
        void OnDestroy(){if(current==this)current=null;}
    }
}
