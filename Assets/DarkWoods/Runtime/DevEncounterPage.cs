using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace DarkWoods
{
    public partial class DevDebugController
    {
        internal static readonly string[] BossNames={"巴贝奇","利维坦","交通中枢"};

        bool BuildWhalePhases(VisualElement area)
        {
            var whale=h.arena.Whale;
            if(!whale || whale.PortDeck || !whale.isActiveAndEnabled || !whale.配置)return false;
            var hud=h.GetComponent<HunterHUD>();
            area.Add(new Label(whale.Alive ? $"利维坦　·　当前第 {whale.PhaseIndex+1} 阶段" : "利维坦　·　已击破"));
            for(int i=0;i<whale.配置.Count;i++)
            {
                int index=i;
                var phase=whale.配置.阶段[i];
                string attack=!phase.跃起扫射?"横线激光":phase.跨船跃击?"跨船跃击":"同侧扫射";
                string action=whale.Alive && whale.PhaseIndex==i?"重开":"进入";
                var button=new Button(()=>{
                    if(!whale || whale.PortDeck || h.health<=0 || h.Reconstructing)return;
                    h.tuning=false;
                    hud.DevStopSpeech();
                    hud.ResetBossSpeech();
                    whale.BeginPhase(index);
                }){name=$"leviathan-phase-{i+1}",text=$"{action}第 {i+1} 阶段　·　{attack}",focusable=false};
                button.SetEnabled(h.health>0 && !h.Reconstructing);
                area.Add(button);
            }
            return true;
        }

        MonsterGate[] ActiveGates()
        {
            if(Port)return Port.ActiveRoom?.波次 is MonsterGate gate && gate ? new[]{gate.Primary} : Array.Empty<MonsterGate>();
            return Here<MonsterGate>().Where(g=>g.DevRunning).ToArray();
        }

        bool CanSkipEncounter=>h && h.health>0 && !h.Reconstructing && h.arena &&
            (ActiveFight>=0 || Junction || (h.arena.Whale && h.arena.Whale.Alive) ||
             (h.arena.Nyx && !h.arena.Nyx.Cleared) || ActiveGates().Length>0 || h.arena.DevHasEncounter);

        internal void SkipEncounter()
        {
            if(!CanSkipEncounter)return;
            h.tuning=false;
            if(ActiveFight>=0 || Junction)AdvanceFight(true);
            else if(h.arena.Whale && h.arena.Whale.Alive)h.arena.Whale.DevFinish();
            else if(h.arena.Nyx && !h.arena.Nyx.Cleared)h.arena.Nyx.DevFinish();
            else
            {
                var gates=ActiveGates();
                if(gates.Length>0)
                {
                    foreach(var road in Here<RoadTraining>())
                        if(road.Running && gates.Contains(road.主门))road.CancelAttempt();
                    foreach(var gate in gates)gate.DevFinish();
                }
                else h.arena.DevFinishWaves();
            }
            foreach(var bolt in Here<EnemyBolt>())
            {
                bolt.gameObject.SetActive(false);
                Destroy(bolt.gameObject);
            }
            h.Notice("当前战斗已结束");
        }

        void BuildEncounterPage(VisualElement area)
        {
            void Heading(string text)
            {
                var label=new Label(text);
                label.style.marginTop=10;
                label.style.whiteSpace=WhiteSpace.Normal;
                area.Add(label);
            }
            void ActionButton(string title,Action click,bool enabled=true)
            {
                var b=new Button(click){text=title,focusable=false};
                b.SetEnabled(enabled);
                area.Add(b);
            }
            var hud=h.GetComponent<HunterHUD>();
            Heading(DebugPlay.Enabled ? "游戏已暂停　·　I 或 Esc 继续" : "游戏已暂停　·　Esc 继续");
            ActionButton("跳过对话　·　停在下一组选项或操作提示",hud.DevSkipDialogue,hud.CanSkipDialogue);
            ActionButton("跳过当前关卡",SkipEncounter,CanSkipEncounter);
            if(BuildWhalePhases(area))return;
            var boss=CurrentBoss;
            var junction=Junction;
            int battle=ActiveFight;
            bool fighting=battle>=0 || boss || junction;
            string status="当前未进入首领战";
            bool last=false;
            if(battle==1 && Port.UsesWhale){var w=h.arena.Whale;last=!w || !w.HasNext;status=w ? $"利维坦 · 第 {w.PhaseIndex+1} 阶段" : "利维坦";}
            else if(battle==1)
            {
                var gate=Port.DevShip.波次;
                last=Port.Met("P2W") || gate.Unlocked;
                status=last?"运输船　·　双核心":"运输船　·　护航 "+gate.WavesStarted+" / "+gate.TotalWaves;
            }
            else if(junction)
            {
                last=junction.配置.Remaining(junction.PhaseIndex+1)<=0;
                status="交通中枢怪　·　第 "+(junction.PhaseIndex+1)+" 阶段";
            }
            else if(boss)
            {
                last=!boss.DevHasNext;
                status=boss.data.名称+"　·　"+(boss.P15Final?"终焉 · 炉心":"第 "+(boss.PhaseIndex+1)+" 阶段");
            }
            Heading(status);
            ActionButton(last?"结束最后阶段":"跳过当前阶段",()=>AdvanceFight(false),fighting);
            if(Port && District)
            {
                int next=NextFight;
                ActionButton(next<3 ? "下一个 Boss　·　"+BossNames[next] :
                    battle==2?"结束当前 Boss":"全部首领战已结束",NextBoss,CanTravel && (next<3 || battle==2));
                Heading("单独传送并开战　·　从第一阶段开始");
                for(int i=0;i<BossNames.Length;i++)
                {
                    int id=i;
                    ActionButton(BossNames[i],()=>StartBoss(id),CanTravel);
                }
            }
            else if(!last)ActionButton("结束当前 Boss",()=>AdvanceFight(true),fighting);
            Heading("怪物门　·　传送并从第一波开战");
            if(!CanTravel)Heading("请在落地、离开载具或载入完成后传送。");
            var port=Port;
            var gates=Here<MonsterGate>().Where(g=>g.IsPrimary && g.isActiveAndEnabled)
                .Select(g=>(gate:g, room:port ? port.DevRoom(g) : null))
                .OrderBy(entry=>HypnosPort.DevRouteOrder(entry.room))
                .ThenBy(entry=>entry.gate.transform.GetSiblingIndex());
            foreach(var (gate,room) in gates)
            {
                string title=room!=null?HypnosPort.DevRoomLabel(room):
                    gate.transform.parent?gate.transform.parent.name+" / "+gate.name:gate.name;
                ActionButton(title,()=>StartGate(gate),CanTravel);
            }
        }
    }
}
