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
        internal void WarnNexusStrike()
        {
            pendingLine=new BossSpeech.Line { 台词="在信号灯闪烁的时候一定要站在安全区内，否则赫尔墨斯会对你造成轰炸伤害！" };
        }
        internal void AfterPrinter()=>pendingLine=BossSpeech.Load()?.出舱;

        void PlayLine(BossSpeech.Line line)
        {
            if(line==null || string.IsNullOrWhiteSpace(line.台词))return;
            // Existing recordings stay paired to their original words.
            AudioClip clip=line.录音;
            var take=SonnyVoiceBank.Load()?.Current;
            if(!clip && take!=null)
            {
                if(line.台词==SonnyVoiceBank.CoreWarning)clip=take.炉顶核心;
                else if(line.台词==SonnyVoiceBank.FieldWarning)clip=take.逻辑强力场;
                else if(take.FindClip(line.台词) is AudioClip matched && matched)clip=matched;
                else if(take.港区对话!=null)
                    foreach(int i in new[]{0,2})
                        if(i<take.港区对话.Length && line.台词==PortWords[i])clip=take.港区对话[i];
            }
            Say(line.台词,false,clip!=null,clip);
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
