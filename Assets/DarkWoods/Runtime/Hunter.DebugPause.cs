using UnityEngine;

namespace DarkWoods
{
    public partial class Hunter
    {
        bool panelPaused, priorAudio;
        float priorSpeed;
        int panelClosedFrame=-1;
        internal bool JustClosedDebug=>panelClosedFrame==Time.frameCount;
        // 所有出口（包括传送和取景器）都要还原进入面板前的暂停层。
        public bool tuning
        {
            get=>panelPaused;
            set
            {
                if(panelPaused==value)return;
                panelPaused=value;
                if(value)
                {
                    priorSpeed=Time.timeScale;
                    priorAudio=AudioListener.pause;
                    Time.timeScale=0;
                    AudioListener.pause=true;
                    Lock(false);
                }
                else
                {
                    panelClosedFrame=Time.frameCount;
                    Time.timeScale=priorSpeed;
                    AudioListener.pause=priorAudio;
                    if(TryGetComponent<HunterHUD>(out var hud))hud.EndDebugPanel();
                    Lock(waitingForReply || (!Frozen && !wheel));
                }
            }
        }

        internal void SetResumeSpeed(float speed)
        {
            if(StoryLocked && playerMenu)playerMenu.SetStorySpeed(speed);
            else priorSpeed=speed;
        }

        bool DebugPanelInput()
        {
            if(JustClosedDebug)return true;
            bool toggle=A("Debug").WasPressedThisFrame();
            if(tuning)
            {
                if(toggle || A("Cancel").WasPressedThisFrame())tuning=false;
                return true;
            }
            if(!toggle || health<=0 || HarbourWorld.Loading || framingPanel!=null || map)return false;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if(dev && dev.Popup)dev.TogglePopup();
            PrologueSafeSettings=false;
#else
            if(StoryLocked || cinematic)return false;
            PrologueSafeSettings=Prologue;
#endif
            bag=wheel=false;
            Searching=null;
            selectedKit=null;
            tuning=true;
            return true;
        }
    }

    public partial class HunterHUD
    {
        internal void SetStorySpeed(float speed)=>restoreScale=speed;
        internal void EndDebugPanel()
        {
            wasTuning=false;
            if(settings==null)return;
            Show(settings,false);
            CloseSettingsPopups();
        }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        bool debugQuestionReady;
        internal bool CanSkipDialogue=>!modal && (signals!=null && line<script.Length && !script[line].TrimStart().StartsWith("@") ||
            sonny!=null && sonny.Speaking || introPending || waitingCues.Count>0);

        internal void DevStopSpeech()
        {
            untilSpeech=0;
            introPending=false;
            waitingCues.Clear();
            if(voice)voice.Stop();
            sonny?.Stop();
        }

        internal void DevSkipDialogue()
        {
            if(!CanSkipDialogue)return;
            h.tuning=false;
            DevStopSpeech();
            if(signals==null)return;
            while(line<script.Length)
            {
                string text=script[line].Trim();
                if(text.StartsWith("@") || SonnyLine.IsAnswer(text))break;
                line++;
                if(text.StartsWith("+"))
                {
                    foreach(string id in text.Substring(1).Split(','))
                    {
                        var card=System.Array.Find(archive.档案,c=>c.编号==id);
                        if(card!=null && State(card)==0)Remember(card,1);
                    }
                }
                else lastText=text;
            }
            // 让原脚本处理问题和触发条件，不在调试器里回答或完成教学步骤。
            debugQuestionReady=line<script.Length && SonnyLine.IsAnswer(script[line].Trim());
        }

        internal void DevPrepareCombat()
        {
            h.tuning=false;
            if(MenuOpen)ClosePlayerMenu();
            if(modal){Show(overlay,false);overlay.Clear();grant.Clear();ReleaseStory();}
            DevStopSpeech();
            if(signals!=null)
            {
                signals.Dispose();
                signals=null;
                Show(captions,false);
                h.DevEquipForGate();
            }
        }
#endif
    }
}
