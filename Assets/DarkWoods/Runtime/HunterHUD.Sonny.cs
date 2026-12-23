using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace DarkWoods
{
    public partial class HunterHUD
    {
        SonnyChapter archive;
        SonnySignals signals;
        string[] script;
        int line,knownDeaths;
        VisualElement captions,overlay;
        Label words;
        SonnyProjection sonny;
        string spokenText;
        bool savedAudioPause;
        AudioSource voice;
        AudioClip phrase;
        string lastText;
        float untilSpeech,restoreScale,acceptAt,opened,deferAirSince=-1f;
        bool modal,closing,prologueCompleted;
        readonly Queue<SonnyChapter.Card> grant=new();
        Action[] modalChoices;
        Action modalConfirm, modalCancel;
        static string Rich(string text)=>Regex.Replace(text,@"\*\*(.+?)\*\*","<b><color=#F6D450>$1</color></b>");
        static string Key(SonnyChapter.Card c)=>"DWH.Archive.1."+c.编号;
        static int State(SonnyChapter.Card c)
        {
            string key=Key(c);
            // 兼容改名前的解锁和已读记录。新记录优先，打开收藏时不写存档。
            if(c.编号=="nyx" && !PlayerPrefs.HasKey(key))
                return PlayerPrefs.GetInt("DWH.Archive.1.morpheus");
            return PlayerPrefs.GetInt(key);
        }
        static void Remember(SonnyChapter.Card c,int state){PlayerPrefs.SetInt(Key(c),state);PlayerPrefs.Save();}
        static void DisableFocus(VisualElement el)
        {
            if (el == null) return;
            el.focusable = false;
            el.Query<VisualElement>().ForEach(child => child.focusable = false);
        }
        static T Node<T>(VisualElement parent,T el,string css) where T:VisualElement
        {
            if (el is Button || el is ScrollView) DisableFocus(el);
            el.AddToClassList(css);parent.Add(el);return el;
        }
        void ClearFocus()
        {
            (overlay?.panel ?? root?.panel)?.focusController?.focusedElement?.Blur();
        }
        void SetupArchive()
        {
            archive=Resources.Load<SonnyChapter>("Sonny");
            if(!archive)return;
            overlay=Node(root,new VisualElement(),"story-cover");
            Show(overlay,false);
            root.Q<Button>("archive").clicked+=OpenIndex;
            if(!h.Prologue)return;
            signals=new SonnySignals(h,archive);
            script=archive.对话.text.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries);
            // Only action reminders stay on the HUD. Spoken dialogue belongs to the world canvas.
            captions=Node(battle,new VisualElement{pickingMode=PickingMode.Ignore},"sonny-objective");
            captions.style.position=Position.Absolute;
            captions.style.left=28;captions.style.top=26;captions.style.width=Length.Percent(46);
            var sender=Node(captions,new Label("◆   行动目标"){pickingMode=PickingMode.Ignore},"source-id");
            words=Node(captions,new Label{pickingMode=PickingMode.Ignore},"voice-line");
            foreach(var label in new[]{sender,words})
            {
                label.style.unityTextOutlineColor=new Color(.015f,.023f,.03f,.95f);
                label.style.unityTextOutlineWidth=1.1f;
                label.style.textShadow=new TextShadow{color=Color.black,offset=new Vector2(0,1),blurRadius=3};
            }
            Show(captions,false);
        }
        void EndReply()
        {
            if(sonny==null || !sonny.Choosing)return;
            sonny.EndChoice();
            AudioListener.pause=savedAudioPause;
            if(h){h.EndSonnyReply();h.Lock(false);}
        }
        void Block(float guardDelay = .18f)
        {
            EndReply();
            deferAirSince = -1f;
            if(!modal)
            {
                restoreScale=Time.timeScale;Time.timeScale=0;modal=h.StoryLocked=true;
                h.guard=false;h.Lock(false);Show(battle,false);Show(bag,false);
                if(voice)voice.Pause();
            }
            ClearFocus();
            modalChoices=null; modalConfirm=null; modalCancel=null;
            overlay.Clear();Show(overlay,true);
            if(captions!=null)Show(captions,false);
            opened=Time.unscaledTime;acceptAt=opened+guardDelay;
        }
        void Resume()
        {
            ClearFocus();
            modalChoices=null; modalConfirm=null; modalCancel=null;
            Show(overlay,false);overlay.Clear();
            closing=true;
            acceptAt=Time.unscaledTime+(sonny!=null && sonny.Choosing ? SonnyProjection.ChoiceFeedback : .08f);
        }
        void ReleaseStory()
        {
            if(!modal)return;
            EndReply();
            Time.timeScale=restoreScale;closing=modal=false;
            ClearFocus();
            modalChoices=null; modalConfirm=null; modalCancel=null;
            if(h){h.StoryLocked=false;h.Lock(!h.Frozen && !h.wheel);}
            if(voice)voice.UnPause();
        }
        Material trauma;
        void OnGUI()
        {
            if(Event.current.type!=EventType.Repaint || !h || !h.balance || h.Frozen || !h.arena.IsPolarity)return;
            float severity=Mathf.InverseLerp(.31f,0,h.health/Mathf.Max(1,h.balance.生命上限));
            if(severity<=0)return;
            if(!trauma)trauma=new Material(Resources.Load<Shader>("DarkWoodsVFX/Trauma"));
            trauma.SetFloat("_Severity",severity);
            Graphics.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.whiteTexture,trauma);
        }
        void OnDestroy()
        {
            signals?.Dispose();
            if(trauma)Destroy(trauma);
            ReleaseStory();sonny?.Dispose();if(phrase)Destroy(phrase);
        }
        void HandleModalKeys()
        {
            if (closing || Time.unscaledTime < acceptAt) return;
            if(sonny!=null && sonny.Choosing && Touchscreen.current is { } touch &&
                touch.primaryTouch.press.wasPressedThisFrame)
            {
                int response=sonny.Tap(touch.primaryTouch.position.ReadValue());
                if(response>=0){modalChoices[response].Invoke();return;}
            }
            var k = Keyboard.current;
            if (k == null) return;
            if (modalChoices != null)
            {
                if ((k.digit1Key.wasPressedThisFrame || k.numpad1Key.wasPressedThisFrame) && modalChoices.Length > 0) { modalChoices[0]?.Invoke(); return; }
                if ((k.digit2Key.wasPressedThisFrame || k.numpad2Key.wasPressedThisFrame) && modalChoices.Length > 1) { modalChoices[1]?.Invoke(); return; }
                if ((k.digit3Key.wasPressedThisFrame || k.numpad3Key.wasPressedThisFrame) && modalChoices.Length > 2) { modalChoices[2]?.Invoke(); return; }
            }
            if ((k.spaceKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame) && modalConfirm != null)
            {
                modalConfirm.Invoke();
                return;
            }
            if (k.escapeKey.wasPressedThisFrame && modalCancel != null)
            {
                modalCancel.Invoke();
            }
        }
        void RecordSkippedArchive(int from, int to)
        {
            if (archive == null || script == null) return;
            int end = Mathf.Min(to, script.Length);
            for (int i = Mathf.Max(0, from); i < end; i++)
            {
                var s = script[i].Trim();
                if (!s.StartsWith("+")) continue;
                foreach (var id in s.Substring(1).Split(','))
                {
                    var card = Array.Find(archive.档案, c => c.编号 == id);
                    if (card != null && State(card) == 0) Remember(card, 1);
                }
            }
        }
        void FinishPrologueScript()
        {
            if (prologueCompleted || signals == null || script == null) return;
            prologueCompleted = true;
            if (line < script.Length) RecordSkippedArchive(line, script.Length);
            line = script.Length;
            untilSpeech = 0f;
            deferAirSince = -1f;
            sonny?.Stop();
            if (voice) voice.Stop();
        }
        bool TryCatchUpMilestone()
        {
            int target = -1;
            for (int i = line + 1; i < script.Length; i++)
            {
                var s = script[i].Trim();
                if (s.StartsWith("@") && signals.Done(s.Substring(1)))
                    target = i;
            }
            if (target < 0) return false;
            // Silently record any skipped archive fragments so nothing is lost in collection.
            RecordSkippedArchive(line, target);
            line = target + 1;
            deferAirSince = -1f;
            return true;
        }
        bool ShouldDeferModal()
        {
            bool busy = !h.Grounded || h.IsSprinting || h.Sliding || h.Dashing || h.guard || h.Healing || h.Equipping || h.ReloadFraction >= 0
                || Time.time - h.attackTime < 1.2f || Time.time - h.defenseTime < 1.5f;
            if (!busy || h.health <= 0) { deferAirSince = -1f; return false; }
            if (deferAirSince < 0f) deferAirSince = Time.unscaledTime;
            if (Time.unscaledTime - deferAirSince < 3.5f) return true;
            deferAirSince = -1f;
            return false;
        }
        bool StoryTick()
        {
            if(!archive)return false;
            if(modal && closing && Time.unscaledTime>=acceptAt)ReleaseStory();
            if(!modal)signals?.Poll();
            if(modal)
            {
                if(!closing)
                {
                    if(sonny!=null && sonny.Choosing)
                    {
                        h.TurnForReply();
                        HandleModalKeys();
                        return true;
                    }
                    float f=Mathf.Clamp01((Time.unscaledTime-opened)*5.5f);
                    overlay.style.opacity=f;
                    if(overlay.childCount>0)overlay[0].style.translate=new Translate(42*(1-f)*(1-f),0);
                    HandleModalKeys();
                }
                return true;
            }
            if(signals==null)return false;
            if(signals.Done("已登机")) FinishPrologueScript();
            if(h.Deaths>knownDeaths)
            {
                knownDeaths=h.Deaths;
                if(knownDeaths==1)Say("你...还是兰，是吧？", false);
                return false;
            }
            if(h.Frozen||h.wheel){deferAirSince=-1f;Show(captions,false);return false;}
            if(Time.time<untilSpeech){Show(captions,false);return false;}
            if(line>=script.Length)
            {
                if (!signals.Done("已登机"))
                {
                    words.text = signals.Tip("直升机");
                    Show(captions,true);
                    return false;
                }
                Show(captions,false);
                return false;
            }
            if(TryCatchUpMilestone())return false;
            var entry=script[line].Trim();
            if(entry.StartsWith("@"))
            {
                var id=entry.Substring(1);
                if(signals.Done(id)){line++;return false;}
                string hint=signals.Tip(id);
                if(hint.Length==0)Show(captions,false);
                else{words.text=hint;Show(captions,true);}
                return false;
            }
            if(entry.StartsWith("+"))
            {
                if(ShouldDeferModal())return false;
                line++;
                foreach(var id in entry.Substring(1).Split(','))
                {
                    var card=Array.Find(archive.档案,c=>c.编号==id);
                    if(card==null || State(card)==2)continue;
                    Remember(card,1);grant.Enqueue(card);
                }
                if(grant.Count==0)return false;
                Present(grant.Dequeue(),true);return true;
            }
            if(SonnyLine.IsAnswer(entry))
            {
                if(ShouldDeferModal())return false;
                if(line+2>=script.Length || !SonnyLine.IsAnswer(script[line+1].Trim()) ||
                    !SonnyLine.IsAnswer(script[line+2].Trim()))
                {
                    Debug.LogWarning($"Sonny 第 {line+1} 行缺少回应，已跳过这一条。");
                    line++;return false;
                }
                EnsureSpeaker();
                Block(.32f);
                Show(overlay,false);
                h.BeginSonnyReply();
                savedAudioPause=AudioListener.pause;
                AudioListener.pause=true;
                sonny.Ask(lastText ?? "",script,line);
                // These three reactions share a continuation in the chapter script.
                void Pick(int index)
                {
                    if(closing || Time.unscaledTime<acceptAt)return;
                    sonny.Select(index);line+=3;Resume();
                }
                modalChoices=new Action[]{()=>Pick(0),()=>Pick(1),()=>Pick(2)};
                return true;
            }
            line++;Say(entry, true);return false;
        }
        void EnsureSpeaker()
        {
            if(sonny!=null)return;
            sonny=new SonnyProjection(h);
            voice=gameObject.AddComponent<AudioSource>();
            voice.playOnAwake=false;voice.spatialBlend=0;
        }
        /// <summary>Play a spatial Sonny line in a later chapter without a tutorial script.</summary>
        public void SpeakSonny(string text)
        {
            if(!modal && !string.IsNullOrWhiteSpace(text))Say(text,false);
        }
        void Say(string text, bool recordPrompt = true, bool arrival = false, AudioClip cueClip = null)
        {
            var message=new SonnyLine(text);
            if(string.IsNullOrWhiteSpace(message.Plain))return;
            EnsureSpeaker();
            deferAirSince = -1f;
            if(recordPrompt)lastText=text;
            if(captions!=null)Show(captions,false);
            spokenText=message.Plain;
            var bank=SonnyVoiceBank.Load();
            var take=bank?bank.Current:null;
            voice.Stop();
            if(phrase)Destroy(phrase);
            phrase=null;
            voice.pitch=arrival?take?.音高??1f:take?.教学电子音高??1f;
            voice.volume=arrival?take?.音量??.37f:take?.教学音量??.37f;
            if(cueClip) voice.clip=cueClip;
            else if(arrival && take!=null && take.塔的介绍)
                voice.clip=take.塔的介绍;
            else
                voice.clip=phrase=SonnySpeech.Make(spokenText,message.Duration-.28f);
            if(arrival)message.VoiceDuration=voice.clip.length/voice.pitch+.25f;
            sonny.Say(message);
            untilSpeech=Time.time+message.Duration;
            voice.Play();
        }
        internal void OpenTutorialFinale()
        {
            if (signals != null && signals.Done("已登机")) FinishPrologueScript();
            Block();
            var sheet = Node(overlay, new VisualElement(), "choices");
            Node(sheet, new Label("◆   序章完成   /   逃离斯瓦尔巴"), "source-id");
            Node(sheet, new Label("旋翼已经启动。下一站，修普诺斯港。"), "voice-line");
            Action goPort = () => { if (!closing && Time.unscaledTime >= acceptAt) { ReleaseStory(); PortDistrict.FromTutorial=true; SceneManager.LoadScene("Assets/DarkWoods/Game/Scenes/修普诺斯港.unity"); } };
            Action replay = () => { if (!closing && Time.unscaledTime >= acceptAt) { ReleaseStory(); h.ReloadCurrentScene(); } };
            Action stay = () => { if (!closing && Time.unscaledTime >= acceptAt) Resume(); };
            modalChoices = new[] { goPort, replay, stay };
            modalConfirm = goPort;
            modalCancel = stay;
            Node(sheet, new Button(goPort) { text = "[1]  飞往修普诺斯港" }, "gold-button");
            Node(sheet, new Button(replay) { text = "[2]  重玩新手教程关" }, "answer");
            Node(sheet, new Button(stay) { text = "[3]  留在停机坪继续探索（Esc）" }, "answer");
        }
        void OpenIndex()
        {
            Block();var sheet=Node(overlay,new VisualElement(),"archive-page");
            Node(sheet,new Label("记忆收藏    /    "+archive.档案.Count(c=>State(c)>0).ToString("00")+"     ·     "+archive.档案.Length.ToString("00")),"archive-title");
            var list=Node(sheet,new ScrollView(),"archive-list");
            foreach(var item in archive.档案)
            {
                int state=State(item);
                var b=Node(list,new Button(()=>Present(item,false)),"answer");
                b.text=state==0?"—     /     尚未解锁":item.分类+"      /      "+item.标题+(state==1?"          NEW":"");
                b.SetEnabled(state>0);if(state==1)b.AddToClassList("unread");
            }
            Action close = () => { if (!closing && Time.unscaledTime >= acceptAt) Resume(); };
            modalCancel = close;
            Node(sheet,new Button(close){text="返回背包（Esc）"},"gold-button");
        }
        void Present(SonnyChapter.Card item,bool first)
        {
            Block(first ? .32f : .18f);
            var panel=Node(overlay,new VisualElement(),"archive-page");
            Node(panel,new Label(first?"◆    取得记忆碎片       /       余下 "+grant.Count+" 张":"◆    收藏回放       /       "+item.分类),"source-id");
            var row=Node(panel,new VisualElement(),"card-row");
            var art=Node(row,new VisualElement(),"card-art");
            if(item.插画)art.style.backgroundImage=new StyleBackground(item.插画);
            else art.generateVisualContent+=ctx=>DrawArchive(ctx,art.contentRect,item.编号);
            var col=Node(row,new VisualElement(),"card-column");
            Node(col,new Label(item.分类+"     /     "+item.编号.ToUpperInvariant()),"source-id");
            Node(col,new Label(item.标题),"archive-title");
            var scroll=Node(col,new ScrollView(),"archive-list");
            Node(scroll,new Label(Rich(item.正文)),"archive-copy");
            Action advance = () => {
                if(closing||Time.unscaledTime<acceptAt)return;
                Remember(item,2);
                if(!first)OpenIndex();
                else if(grant.Count>0)Present(grant.Dequeue(),true);
                else Resume();
            };
            Action collectAll = () => {
                if(closing||Time.unscaledTime<acceptAt)return;
                Remember(item,2);
                while(grant.Count>0){ var c=grant.Dequeue(); if(State(c)==0)Remember(c,1); }
                Resume();
            };
            modalConfirm = advance;
            modalCancel = first ? collectAll : advance;
            var btnRow = Node(panel, new VisualElement(), "row");
            var close=Node(btnRow,new Button(advance),"gold-button");
            close.text=!first?"返回收藏（Esc）":grant.Count==0?"收录并继续（Space）":"收录并查看下一张（Space）";
            if(first && grant.Count>0)
            {
                var skip = Node(btnRow, new Button(collectAll) { text = "全部收入收藏，稍后按 B 查看（Esc）" }, "answer");
                skip.style.marginTop = 0; skip.style.marginLeft = 12; skip.style.minHeight = 38;
            }
        }
    }

    static class SonnySpeech
    {
        // Granular voiced syllables with alternating resonant bands, a short vocoder echo and punctuation rests.
        internal static AudioClip Make(string text,float span)
        {
            const int rate=16000;
            var samples=new float[(int)(span*rate)];
            var rng=new System.Random(text.GetHashCode());
            int n=Mathf.Clamp(Mathf.RoundToInt(span*4.8f),5,65);
            float phase=0;
            for(int i=0;i<n;i++)
            {
                float u=(float)i/n;
                char glyph=text[Mathf.Min(text.Length-1,(int)(text.Length*u))];
                if(char.IsPunctuation(glyph))continue;
                int start=i*samples.Length/n,len=(int)(samples.Length/n*.86f);
                float baseHz=(text.EndsWith("！")?196:156)+rng.Next(-36,36)+(text.EndsWith("？")?u*71:-u*22);
                float tone=2+(glyph%4);
                for(int j=0;j<len;j++)
                {
                    float t=(float)j/len;
                    phase+=2*Mathf.PI*baseHz*(1+.069f*Mathf.Sin(t*5)+.016f*Mathf.Sin(j*.009f))/rate;
                    float wave=Mathf.Sin(phase+.57f*Mathf.Sin(phase*2))+.54f*Mathf.Sin(phase*tone)+.28f*Mathf.Sin(phase*7.011f);
                    samples[start+j]=Mathf.Sin(t*Mathf.PI)*wave*.36f;
                }
            }
            for(int i=911;i<samples.Length;i++)samples[i]+=.185f*samples[i-911];
            var clip=AudioClip.Create("Sonny · 私密频道",samples.Length,1,rate,false);clip.SetData(samples,0);return clip;
        }
    }
}
