using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.Utilities;

namespace DarkWoods
{
    // 只控制工具启动的调试快捷键和试战入口。正式游玩的口令不会更改会话权限。
    public static class DebugPlay
    {
#if UNITY_EDITOR
        public const string SessionKey="DarkWoods.ToolPlay";
        public static bool Enabled {get;private set;}
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Begin()
        {
            Enabled=UnityEditor.SessionState.GetBool(SessionKey,false);
            DevDebugController.ColorLock=-1;
            DevDebugController.FrozenAI=false;
        }
        public static void Enable()
        {
            UnityEditor.SessionState.SetBool(SessionKey,true);
            Enabled=true;
            if(!Application.isPlaying || !Hunter.Current)return;
            var player=Hunter.Current;
            player.AttachDebugControls();
            if(player.arena && player.arena.TryGetComponent<HypnosPort>(out var port))
                port.InstallTestStations();
        }
#elif DEVELOPMENT_BUILD
        public static bool Enabled=>true;
#else
        public static bool Enabled=>false;
#endif
    }

    public partial class Hunter
    {
        static readonly Key[] PanelSequence = { Key.C, Key.H, Key.E, Key.A, Key.T };
        System.IDisposable panelKeys;
        int sequenceIndex;
        double lastKeyTime;
        bool panelRequested;

        void OnEnable()
        {
            if (!DebugPlay.Enabled)
                panelKeys = InputSystem.onAnyButtonPress.Call(TrackPanelKey);
        }

        void OnDisable()
        {
            panelKeys?.Dispose();
            panelKeys = null;
            sequenceIndex = 0;
            panelRequested = false;
        }

        // 按输入事件而非逐帧轮询匹配，快速连按也能保持原始次序。
        void TrackPanelKey(InputControl control)
        {
            if (control is not KeyControl key || DebugPlay.Enabled || Current != this) return;
            if (tuning || health <= 0 || Reconstructing || (playerMenu && playerMenu.MenuOpen) ||
                HarbourWorld.Loading || framingPanel != null || map)
            {
                sequenceIndex = 0;
                return;
            }
            if (key.keyCode is Key.LeftShift or Key.RightShift) return;
            double now = Time.realtimeSinceStartupAsDouble;
            if (now - lastKeyTime > 2) sequenceIndex = 0;
            lastKeyTime = now;
            sequenceIndex = key.keyCode == PanelSequence[sequenceIndex] ? sequenceIndex + 1 :
                key.keyCode == PanelSequence[0] ? 1 : 0;
            if (sequenceIndex != PanelSequence.Length) return;
            sequenceIndex = 0;
            panelRequested = true;
        }

        internal void AttachDebugControls()
        {
            if(dev)return;
            dev=gameObject.AddComponent<DevDebugController>();
            dev.Ammo=InStudio;
        }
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
            bool toggle=panelRequested || (DebugPlay.Enabled && A("Debug").WasPressedThisFrame());
            panelRequested=false;
            if(JustClosedDebug)return true;
            if(tuning)
            {
                if(toggle || A("Cancel").WasPressedThisFrame() || Keyboard.current?.escapeKey.wasPressedThisFrame==true)tuning=false;
                return true;
            }
            if(!toggle || health<=0 || HarbourWorld.Loading || framingPanel!=null || map)return false;
            AttachDebugControls();
            if(dev.Popup)dev.TogglePopup();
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
            ClearFocus();
        }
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
    }
}
