using System;
using UnityEngine;

namespace DarkWoods
{
    public enum BossSpeaker { 巴贝奇, 利维坦, 交通中枢 }

    public sealed class BossSpeech : ScriptableObject
    {
        [Serializable] public sealed class Line
        {
            [TextArea(1,4)] public string 台词;
            public AudioClip 录音;
        }
        [Serializable] public sealed class Script
        {
            public Line[] 各阶段=Array.Empty<Line>();
            public Line 击败=new();
        }
        public Script 巴贝奇=new(), 利维坦=new(), 交通中枢=new();
        public Line 逻辑强力场=new(), 出舱=new();
        static BossSpeech bank;
        public static BossSpeech Load()=>bank ? bank : bank=Resources.Load<BossSpeech>("BossSpeech");
        public Script For(BossSpeaker boss)=>boss switch
        {
            BossSpeaker.巴贝奇=>巴贝奇,
            BossSpeaker.利维坦=>利维坦,
            _=>交通中枢
        };
        internal static void Defeated(BossSpeaker boss)
        {
            var p=Hunter.Current;
            if(p && p.TryGetComponent<HunterHUD>(out var hud))hud.AfterBoss(boss);
        }
    }

    public partial class HunterHUD
    {
        Component currentSpeaker;
        int spokenPhase=-1;
        BossSpeech.Line pendingLine;

        internal void AfterBoss(BossSpeaker boss)=>pendingLine=BossSpeech.Load()?.For(boss).击败;
        internal void WarnNexusStrike()=>pendingLine=SonnyDialogue.Load().首次轰炸;
        internal void AfterPrinter()=>pendingLine=BossSpeech.Load()?.出舱;

        void PlayLine(BossSpeech.Line line)
        {
            if(line==null || string.IsNullOrWhiteSpace(line.台词))return;
            Say(line.台词,false,line.录音);
        }

        internal void ResetBossSpeech()
        {
            currentSpeaker=null;
            spokenPhase=-1;
            pendingLine=null;
        }

        void TickBossSpeech(bool hidden)
        {
            if(h.health<=0)
            {
                ResetBossSpeech();
                return;
            }
            if(hidden || h.cinematic || modal)return;
            if(pendingLine!=null)
            {
                PlayLine(pendingLine);
                pendingLine=null;
                return;
            }
            var w=h.arena.Whale;
            var n=TrafficNexus.Instance;
            var b=h.arena.Boss;
            Component owner;
            BossSpeaker id;
            int phase;
            if(w && w.Alive)
            {
                owner=w;id=BossSpeaker.利维坦;phase=w.PhaseIndex;
            }
            else if(n && n.Active)
            {
                owner=n;id=BossSpeaker.交通中枢;phase=n.PhaseIndex;
            }
            else if(b && b.P15 && b.health>0)
            {
                owner=b;id=BossSpeaker.巴贝奇;phase=b.P15Final ? b.data.阶段.Length : b.PhaseIndex;
            }
            else {currentSpeaker=null;spokenPhase=-1;return;}
            if(owner==currentSpeaker && phase==spokenPhase)return;
            currentSpeaker=owner;spokenPhase=phase;
            var lines=BossSpeech.Load()?.For(id).各阶段;
            if(lines!=null && phase>=0 && phase<lines.Length)PlayLine(lines[phase]);
        }
    }
}
