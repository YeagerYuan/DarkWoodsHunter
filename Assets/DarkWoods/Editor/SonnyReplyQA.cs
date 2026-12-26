using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace DarkWoods.EditorTools
{
    // Explicit test only. Use -executeMethod DarkWoods.EditorTools.SonnyReplyQA.Run without -quit.
    // The tutorial is loaded only in Play Mode. Neither scenes, profile settings nor archive flags are saved.
    public static class SonnyReplyQA
    {
        const string Scene="Assets/DarkWoods/Game/Scenes/新手教程关_巨构版.unity";
        const string Token="DarkWoods.SonnyReplyQA";
        const string Log="Library/SonnyReplyQA.txt";
        const BindingFlags Fields=BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        static readonly Key[] Keys={Key.Digit1,Key.Digit2,Key.Digit3,Key.Numpad1,Key.Numpad2,Key.Numpad3};
        static int step,lastFrame,group,initialSlot;
        static AudioSource music,otherMusic;
        static int musicSample;
        static double started,after,deadline;
        static bool initialPause;
        static float scale,fov,initialAspect;
        static string[] script;
        static int[] groups;
        static Vector3 playerPoint,botPoint,paperPoint;
        static Quaternion facing,paperRotation;
        static Keyboard keyboard;
        static Mouse mouse;
        static InputSettings originalInput;
        static InputSettings.BackgroundBehavior backgroundBefore;
        static InputSettings.EditorInputBehaviorInPlayMode focusBefore;
        static bool temporaryInput;
        static InputAction look;
        static KeyboardState pendingKeys;
        static float pendingTurn;
        static bool pendingInput;
        static MotionProbe motion;

        sealed class MotionProbe
        {
            readonly Transform frame,vial,flower;
            readonly Transform[] parts;
            readonly Quaternion[] first;
            readonly float[] angles;
            readonly Vector3 reference;
            readonly Quaternion rotation;
            int frames;
            float drift,twist;

            public MotionProbe(Transform bot)
            {
                frame=bot.Find("Sonny01B/Airframe");
                Check(frame && frame.parent.GetComponent("SonnyFlightVisual"),"模型已绑定飞行动作");
                vial=frame.Find("Pendant/Vial");
                flower=frame.Find("Pendant/Vial/Orchid");
                Check(vial && flower && flower.GetComponent<Renderer>() && vial.GetComponent<Renderer>(),
                    "胸吊环、玻璃瓶和兰花层级与网格");
                reference=vial.InverseTransformPoint(flower.position);
                rotation=Quaternion.Inverse(vial.rotation)*flower.rotation;
                parts=new[]{frame.Find("Wing_L"),frame.Find("Wing_R"),frame.Find("Wing_L/Tip_L"),
                    frame.Find("Wing_R/Tip_R"),frame.Find("Pendant"),vial,flower};
                Check(parts.All(p=>p),"左右主翼与羽尖关节齐全");
                first=parts.Select(Relative).ToArray();
                angles=new float[parts.Length];
            }

            Quaternion Relative(Transform t) => t==vial || t==flower ? Quaternion.Inverse(frame.rotation)*t.rotation : t.localRotation;

            public void Sample()
            {
                frames++;
                for(int i=0;i<parts.Length;i++)
                    angles[i]=Mathf.Max(angles[i],Quaternion.Angle(first[i],Relative(parts[i])));
                drift=Mathf.Max(drift,Vector3.Distance(reference,vial.InverseTransformPoint(flower.position)));
                twist=Mathf.Max(twist,Quaternion.Angle(rotation,Quaternion.Inverse(vial.rotation)*flower.rotation));
            }

            public void Verify()
            {
                Report($"MOTION {frames} frames, peak angle from initial pose (deg) "+
                    string.Join(", ",parts.Select((t,i)=>t.name+"="+angles[i].ToString("F2")))+
                    $", flower relative drift {drift*1000:F4} mm, twist {twist:F3} deg");
                Check(frames>=3 && angles.Take(4).All(a=>a>1.5f),"双翼、羽尖跨帧各自运动");
                Check(angles.Skip(4).All(a=>a>.1f),"吊环、瓶身和兰花相对机身同步摆动");
                Check(drift<.00015f && twist<.15f,"兰花相对瓶身不漂移");
            }
        }

        static object Read(object target,string field)=>target.GetType().GetField(field,Fields).GetValue(target);
        static void Set(object target,string field,object value)=>target.GetType().GetField(field,Fields).SetValue(target,value);
        static void Report(string text)=>File.AppendAllText(Log,text+Environment.NewLine);
        static void Check(bool ok,string text)
        {
            if(!ok)throw new InvalidOperationException(text);
            Report("PASS "+text);
        }

        public static void Run()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new InvalidOperationException("请在编译完成的编辑模式运行。");
            for(int i=0;i<SceneManager.sceneCount;i++)
                if(SceneManager.GetSceneAt(i).isDirty)throw new InvalidOperationException("当前有未保存的场景，未启动测试。");
            if(!AssetDatabase.LoadAssetAtPath<SceneAsset>(Scene))throw new FileNotFoundException(Scene);
            File.WriteAllText(Log,$"START {DateTime.Now:O} · {Application.unityVersion} · {SystemInfo.graphicsDeviceType}\n");
            SessionState.SetInt(Token,1);
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        static void Bind()
        {
            EditorApplication.playModeStateChanged-=Mode;
            EditorApplication.playModeStateChanged+=Mode;
        }

        static void Mode(PlayModeStateChange state)
        {
            if(SessionState.GetInt(Token,0)==0)return;
            if(state==PlayModeStateChange.EnteredPlayMode)
            {
                step=group=0;lastFrame=-1;started=after=EditorApplication.timeSinceStartup;
                deadline=started+220;
                if(SceneManager.GetActiveScene().path!=Scene)
                    EditorSceneManager.LoadSceneAsyncInPlayMode(Scene,new LoadSceneParameters(LoadSceneMode.Single));
                EditorApplication.update+=Tick;
            }
            if(state==PlayModeStateChange.ExitingPlayMode)ReleaseDevices();
            if(state!=PlayModeStateChange.EnteredEditMode)return;
            EditorApplication.update-=Tick;
            bool ok=SessionState.GetInt(Token,0)==2;
            SessionState.EraseInt(Token);
            Report("RESTORED "+SceneManager.GetActiveScene().name+" dirty="+SceneManager.GetActiveScene().isDirty);
            if(Application.isBatchMode)EditorApplication.delayCall+=()=>EditorApplication.Exit(ok ? 0 : 1);
        }

        static void Finish(bool ok,string text)
        {
            EditorApplication.update-=Tick;
            Report((ok ? "SUCCESS " : "FAIL ")+text);
            ReleaseDevices();
            SessionState.SetInt(Token,ok ? 2 : 3);
            EditorApplication.ExitPlaymode();
        }

        static void Next(int target,double delay)
        {
            step=target;
            started=EditorApplication.timeSinceStartup;
            after=started+delay;
        }

        static void Capture(Camera camera,string name)
        {
            if(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)
            {
                Report("SKIP GPU "+name);
                return;
            }
            Canvas.ForceUpdateCanvases();
            var priorTarget=camera.targetTexture;
            var priorActive=RenderTexture.active;
            var rt=RenderTexture.GetTemporary(Mathf.RoundToInt(900*camera.aspect),900,24,RenderTextureFormat.ARGB32);
            var tex=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
            try
            {
                camera.targetTexture=rt;
                camera.Render();
                RenderTexture.active=rt;
                tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);
                tex.Apply();
                string path="Library/Sonny-"+name+".png";
                File.WriteAllBytes(path,tex.EncodeToPNG());
                Report($"FRAME {rt.width}x{rt.height} {path}");
                if(name.StartsWith("Reply"))
                {
                    int magenta=0,gold=0;
                    foreach(var c in tex.GetPixels32())
                    {
                        if(c.r>185 && c.g<100 && c.b>175)magenta++;
                        if(c.r>180 && c.g>120 && c.b<110)gold++;
                    }
                    Report($"PIXELS magenta={magenta} gold={gold}");
                    Check(magenta<1000 && gold>900,"无品红错误材质且可见黄色键帽");
                    var shader=Resources.Load<Shader>("DarkWoodsUI/SonnyChoice");
                    Check(shader && shader.isSupported && !ShaderUtil.ShaderHasError(shader),"键帽着色器编译成功");
                }
            }
            finally
            {
                camera.targetTexture=priorTarget;
                RenderTexture.active=priorActive;
                RenderTexture.ReleaseTemporary(rt);
                Object.Destroy(tex);
            }
        }

        static void PrepareDevices(Hunter h)
        {
            // A batch editor has no focused Game view. Keep the project asset untouched.
            if(Application.isBatchMode)
            {
                originalInput=InputSystem.settings;
                backgroundBefore=originalInput.backgroundBehavior;
                focusBefore=originalInput.editorInputBehaviorInPlayMode;
                // InputManager destroys its own HideAndDontSave settings on reassignment.
                // Keep that transient object alive. Clone only a persistent project asset.
                temporaryInput=EditorUtility.IsPersistent(originalInput);
                if(temporaryInput)
                {
                    var clone=Object.Instantiate(originalInput);
                    clone.hideFlags=HideFlags.HideAndDontSave;
                    InputSystem.settings=clone;
                }
                InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
                InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            }
            keyboard=InputSystem.AddDevice<Keyboard>();
            mouse=InputSystem.AddDevice<Mouse>();
            var controls=(InputActionAsset)Read(h,"controls");
            controls.devices=new InputDevice[]{keyboard,mouse};
            look=controls["Player/Look"];
            pendingInput=false;
            InputSystem.onAfterUpdate+=FeedDevices;
            Report($"INPUT mode={InputSystem.settings.updateMode}, sensitivity={h.sensitivity}, enabled={look.enabled}");
        }

        static void ReleaseDevices()
        {
            InputSystem.onAfterUpdate-=FeedDevices;
            if(keyboard!=null && keyboard.added)InputSystem.RemoveDevice(keyboard);
            if(mouse!=null && mouse.added)InputSystem.RemoveDevice(mouse);
            if(originalInput)
            {
                if(temporaryInput)InputSystem.settings=originalInput;
                else
                {
                    originalInput.backgroundBehavior=backgroundBefore;
                    originalInput.editorInputBehaviorInPlayMode=focusBefore;
                }
                Report($"INPUT restored settings={InputSystem.settings==originalInput} focus={InputSystem.settings.editorInputBehaviorInPlayMode}");
            }
            originalInput=null;
            pendingInput=false;
        }

        static void FeedDevices()
        {
            // Apply the virtual device states AFTER the dynamic mouse reset and BEFORE gameplay.
            if(!pendingInput || InputState.currentUpdateType!=InputUpdateType.Dynamic)return;
            pendingInput=false;
            keyboard.MakeCurrent();
            mouse.MakeCurrent();
            InputState.Change(keyboard,pendingKeys,InputUpdateType.Dynamic);
            InputState.Change(mouse,new MouseState{delta=new Vector2(pendingTurn,0)},InputUpdateType.Dynamic);
            Report($"INPUT frame {Time.frameCount} desired delta {pendingTurn:F2}, device {mouse.delta.ReadValue()}, Look {look.ReadValue<Vector2>()}");
        }

        static void Send(Hunter h,float yaw,params Key[] keys)
        {
            pendingKeys=new KeyboardState(keys);
            pendingTurn=yaw/(.09f*h.sensitivity);
            pendingInput=true;
        }

        static void Tick()
        {
            if(!EditorApplication.isPlaying)return;
            double now=EditorApplication.timeSinceStartup;
            if(now>deadline){Finish(false,$"TIMEOUT step {step} group {group}");return;}
            if(Time.frameCount==lastFrame)return;
            lastFrame=Time.frameCount;
            try
            {
                if(step==1)motion.Sample();
                if(now<after)return;
                if(pendingInput)
                {
                    if(now-started>3)throw new TimeoutException("虚拟输入未收到 Dynamic 更新");
                    return;
                }
                var h=Hunter.Current;
                if(!h || !h.Prologue || Time.timeSinceLevelLoad<.6f)return;
                var hud=h.GetComponent<HunterHUD>();
                var eye=h.eye;
                if(step==0)
                {
                    if(!hud || Read(hud,"sonny")==null)return;
                    if(h.StoryLocked)throw new InvalidOperationException("已越过开场，未能验证第一句。");
                    script=(string[])Read(hud,"script");
                    groups=Enumerable.Range(0,script.Length).Where(i=>script[i].StartsWith("?") &&
                        (i==0 || !script[i-1].StartsWith("?"))).ToArray();
                    Check(groups.Length>=7 && groups.All(i=>script.Skip(i).TakeWhile(q=>q.StartsWith("?")).Count()==3),$"{groups.Length} 组三选一");
                    Check(!script.Any(s=>Regex.IsMatch(s,@"^[ABC]\.")),"对白资源没有字母选项");
                    Check(Resources.Load<TMP_Settings>("TMP Settings") && Shader.Find("TextMeshPro/Mobile/Distance Field"),"TMP 基础资源");
                    PrepareDevices(h);
                    motion=new MotionProbe(GameObject.Find("Sonny").transform);
                    Check(h.pack.PickUp(Item.红枪,1) && h.pack.PickUp(Item.蓝枪,1),"准备两把可切换的枪");
                    initialAspect=eye.aspect;
                    eye.aspect=16f/9;
                    hud.SpeakSonny(script[0]);
                    Next(1,.94);return;
                }
                if(step==1)
                {
                    var bot=GameObject.Find("Sonny");
                    Check(bot && !bot.GetComponentInChildren<Collider>(true),"单独的 Sonny，无碰撞");
                    var origin=eye.transform.position;
                    var through=bot.transform.position-origin;
                    var hits=Physics.RaycastAll(origin,through.normalized,through.magnitude+20,-1,QueryTriggerInteraction.Collide);
                    Check(hits.All(hit=>!hit.transform.IsChildOf(bot.transform)),"穿过机身的武器查询射线未命中 Sonny");
                    var paper=bot.transform.Find("悬浮对白");
                    var words=paper.Find("话音").GetComponent<TextMeshProUGUI>();
                    Check(paper.GetComponent<Canvas>().renderMode==RenderMode.WorldSpace &&
                        paper.GetComponent<Canvas>().worldCamera==eye && words.isActiveAndEnabled,"摄影机与世界空间字幕");
                    Check(words.text=="醒醒，醒醒，兰！" && words.font && words.fontSharedMaterial.shader.name=="DarkWoods/Sonny Ink",
                        "中文字幕去标签并使用 SDF 描边");
                    Check((string)Read(hud,"spokenText")==words.text && ((AudioSource)Read(hud,"voice")).clip,"语音与字面一致");
                    Check(Vector3.Dot(bot.transform.forward,(eye.transform.position-bot.transform.position).normalized)>.88f,
                        "说话时机头朝向玩家");
                    Capture(eye,"Speech");
                    motion.Verify();
                    Next(2,0);return;
                }
                if(step==2)
                {
                    eye.aspect=group==1 ? 4f/3 : group==2 ? 1.5f : 16f/9;
                    if(group==2)h.Select(0);
                    initialSlot=h.slot;
                    fov=eye.fieldOfView;
                    initialPause=AudioListener.pause;
                    scale=Time.timeScale;
                    int row=groups[group];
                    Set(hud,"line",row);
                    Set(hud,"lastText",script[row-1]);
                    Set(hud,"untilSpeech",0f);
                    Next(3,.1);return;
                }
                if(step==3)
                {
                    if(!h.StoryLocked || Time.unscaledTime<(float)Read(hud,"acceptAt")+.12f)
                    {
                        if(now-started>12)throw new TimeoutException("没有进入选择");
                        return;
                    }
                    Check(Time.timeScale==0 && AudioListener.pause,$"第 {group+1} 组暂停");
                    var score=h.arena.GetComponent<BattleScore>();
                    music=(AudioSource)Read(score,"current");
                    otherMusic=(AudioSource)Read(score,"previous");
                    Check(music.clip && music.ignoreListenerPause && otherMusic.ignoreListenerPause &&
                        !((AudioSource)Read(hud,"voice")).ignoreListenerPause,"两路配乐继续，语音随战斗暂停");
                    musicSample=music.timeSamples;
                    var bot=GameObject.Find("Sonny").transform;
                    var paper=bot.Find("悬浮对白");
                    Check(h.GetComponentsInChildren<Renderer>(true).All(r=>r.forceRenderingOff),"隐藏手部、装备与第三人称模型");
                    Check(!paper.Find("话音").gameObject.activeSelf && paper.Find("提问").gameObject.activeInHierarchy,
                        "提问与前句不重叠");
                    float width=paper.Find("回应 1").GetComponent<RectTransform>().rect.width;
                    Check(paper.Find("提问").GetComponent<TMP_Text>().fontSize==37,"保留提问字号");
                    for(int i=1;i<=3;i++)
                    {
                        var key=(RectTransform)paper.Find("回应 "+i);
                        var body=key.Find("内容").GetComponent<TextMeshProUGUI>();
                        body.ForceMeshUpdate();
                        Check(body.fontSize==30 && !body.enableAutoSizing && key.rect.width==width &&
                            body.textBounds.size.x<=body.rectTransform.rect.width+1 && body.textBounds.size.y<=key.rect.height &&
                            Mathf.Abs(key.anchoredPosition.x)+width*.535f<Mathf.Max(900*eye.aspect,1180)*.5f,
                            $"选项 {i} 字号统一，文字在框内，选中放大未越界，宽 {width} 行数 {body.textInfo.lineCount}");
                        Check(!key.GetComponent<UnityEngine.UI.Image>() && key.Find("键帽").GetComponent<UnityEngine.UI.Image>() &&
                            key.Find("键帽").GetComponent<RectTransform>().sizeDelta.x<90,"仅数字有底色");
                        var expected=script[groups[group]+i-1].Trim().Substring(1).Replace("**","");
                        Check(key.gameObject.activeInHierarchy && key.Find("编号").GetComponent<TextMeshProUGUI>().text==i.ToString()
                            && Regex.Replace(body.text,"<[^>]+>","")==expected,"选项 "+i+" 正文及数字");
                    }
                    playerPoint=h.transform.position;
                    botPoint=bot.position;
                    paperPoint=paper.position;
                    paperRotation=paper.rotation;
                    facing=eye.transform.rotation;
                    if(group<=1)Capture(eye,group==0 ? "Reply" : "Reply-4x3");
                    if(group==2)Capture(eye,"Reply-Long");
                    Send(h,180,Key.W,Key.Space);Next(4,.26);return;
                }
                if(step==4)
                {
                    var bot=GameObject.Find("Sonny").transform;
                    var paper=bot.Find("悬浮对白");
                    float turned=Quaternion.Angle(facing,eye.transform.rotation);
                    if(turned<160 && now-started<1.4)return;
                    Check(music.timeSamples!=musicSample,$"选择期间 BGM 采样位置前进 {musicSample} -> {music.timeSamples}");
                    Report($"TURN {turned:F2} deg");
                    Check(turned>160,"鼠标输入可转身");
                    Check((playerPoint-h.transform.position).sqrMagnitude<.000001f,"W 与空格不移动角色");
                    Check((bot.position-botPoint).sqrMagnitude<.000001f &&
                          (paper.position-paperPoint).sqrMagnitude<.000001f &&
                           Quaternion.Angle(paper.rotation,paperRotation)<.05f,"角色和选项固定在世界坐标");
                    Check(GameObject.Find("Sonny 方位"),"背对时显示方向");
                    if(group==0)Capture(eye,"Behind");
                    Send(h,-180);Next(5,.22);return;
                }
                if(step==5)
                {
                    Check(!GameObject.Find("Sonny 方位") && Quaternion.Angle(facing,eye.transform.rotation)<5,"转回后收起方向提示");
                    Send(h,0,Keys[group%Keys.Length]);
                    Next(6,.18);return;
                }
                if(step==6)
                {
                    if(h.StoryLocked || (int)Read(hud,"line")==groups[group]+3)
                    {
                        if(now-started>4)throw new TimeoutException("选择未生效 "+Keys[group%Keys.Length]);
                        return;
                    }
                    Send(h,0);
                    Check(!music.ignoreListenerPause && !otherMusic.ignoreListenerPause &&
                        Mathf.Approximately(Time.timeScale,scale) && AudioListener.pause==initialPause &&
                        Mathf.Abs(eye.fieldOfView-fov)<.1f,"恢复时间、音频和视野");
                    Check(h.slot==initialSlot && h.eye.GetComponentsInChildren<Renderer>(true).Any(r=>!r.forceRenderingOff),
                        Keys[group%Keys.Length]+" 未误切装备且手持物恢复");
                    Check((int)Read(hud,"line")==groups[group]+4 &&
                        (string)Read(hud,"spokenText")==Regex.Replace(script[groups[group]+3].Trim().Replace("**",""),"<[^>]+>",""),
                        "继续播放后续台词");
                    if(++group<groups.Length){Next(2,.1);return;}
                    eye.aspect=initialAspect;
                    Set(hud,"line",groups[0]);Set(hud,"untilSpeech",0f);
                    Next(7,.4);return;
                }
                if(step==7)
                {
                    if(!h.StoryLocked)return;
                    Object.Destroy(hud);
                    Next(8,.2);return;
                }
                if(step==8)
                {
                    Check(!h.StoryLocked && Mathf.Approximately(Time.timeScale,scale) &&
                        AudioListener.pause==initialPause && !music.ignoreListenerPause && !otherMusic.ignoreListenerPause &&
                        !GameObject.Find("Sonny"),"选择中销毁 HUD 后清理现场");
                    Finish(true,$"Sonny {groups.Length} 组回应");
                }
            }
            catch(Exception e){Finish(false,$"step {step} group {group} {e}");}
        }
    }
}
