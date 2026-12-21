#if UNITY_EDITOR_WIN
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Unity.Collections;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkWoods.EditorTools
{
    [InitializeOnLoad]
    public static class CombatAudioReview
    {
        const string SceneFile = "Assets/DarkWoods/Editor/CombatAudioReview.unity";
        const string Key = "DarkWoods.CombatAudioReview";
        const float Lead = .75f;
        const float Fps = 60;
        const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        static readonly string[] Titles = { "01_Fire", "02_Hit", "03_Launch", "04_Blade", "05_Footsteps", "06_Motion", "07_Handling", "08_Combat", "09_Mechanics" };
        static readonly float[] Starts = { 0.0f, 8.05f, 13.55f, 20.0f, 26.25f, 34.7f, 44.2f, 48.94f, 58.03f };
        static readonly float[] Ends = { 7.2f, 12.7f, 19.15f, 25.4f, 33.85f, 43.35f, 48.09f, 57.18f, 63.63f };
        readonly struct Cue
        {
            public readonly float time, gain, pitch;
            public readonly string key;
            public Cue(float time, string key, float gain, float pitch)
            {
                this.time=time; this.key=key; this.gain=gain; this.pitch=pitch;
            }
        }
        static readonly Cue[] Cues =
        {
            new Cue(0.18f, "S_Pistol", 1.0f, 1.0f),
            new Cue(0.67f, "S_RedAlt", 1.0f, 1.0f),
            new Cue(1.19f, "S_BluePistol", 1.0f, 1.0f),
            new Cue(1.7f, "S_BlueAlt", 1.0f, 1.0f),
            new Cue(2.26f, "S_Rifle", 1.0f, 1.0f),
            new Cue(2.47f, "S_Rifle", 1.0f, 1.0f),
            new Cue(2.68f, "S_Rifle", 1.0f, 1.0f),
            new Cue(3.21f, "Marksman", 1.0f, 0.97f),
            new Cue(4.16f, "S_CoreChime", 1.0f, 0.92f),
            new Cue(4.76f, "S_CoreChime", 1.0f, 1.12f),
            new Cue(5.36f, "ScorpionRed", 0.76f, 0.98f),
            new Cue(5.426667f, "ScorpionRed", 0.76f, 1.01f),
            new Cue(5.493333f, "ScorpionRed", 0.76f, 0.97f),
            new Cue(5.56f, "ScorpionRed", 0.76f, 1.04f),
            new Cue(5.626667f, "ScorpionRed", 0.76f, 1.0f),
            new Cue(5.693333f, "ScorpionRed", 0.76f, 1.02f),
            new Cue(5.76f, "ScorpionRed", 0.76f, 0.972f),
            new Cue(6.19f, "ScorpionBlue", 0.76f, 0.98f),
            new Cue(6.256667f, "ScorpionBlue", 0.76f, 1.01f),
            new Cue(6.323333f, "ScorpionBlue", 0.76f, 0.97f),
            new Cue(6.39f, "ScorpionBlue", 0.76f, 1.04f),
            new Cue(6.456667f, "ScorpionBlue", 0.76f, 1.0f),
            new Cue(6.523333f, "ScorpionBlue", 0.76f, 1.02f),
            new Cue(6.59f, "ScorpionBlue", 0.76f, 0.972f),
            new Cue(8.25f, "Body", 0.68f, 1.0f),
            new Cue(8.73f, "Head", 0.82f, 1.0f),
            new Cue(9.36f, "Impact", 0.72f, 1.0f),
            new Cue(9.93f, "S_Hit", 1.0f, 1.0f),
            new Cue(10.52f, "S_Pistol", 1.0f, 1.0f),
            new Cue(10.52f, "Body", 0.68f, 1.0f),
            new Cue(11.27f, "S_Pistol", 1.0f, 1.0f),
            new Cue(11.27f, "Head", 0.82f, 1.0f),
            new Cue(12.03f, "S_BluePistol", 1.0f, 1.0f),
            new Cue(12.03f, "S_RatBlue", 1.0f, 1.0f),
            new Cue(13.7f, "EnemyStraight", 0.7f, 1.0f),
            new Cue(13.93f, "EnemyStraight", 0.71f, 0.97f),
            new Cue(14.45f, "EnemySeek", 0.7f, 1.0f),
            new Cue(15.18f, "EnemyRat", 0.7f, 1.0f),
            new Cue(15.71f, "S_ShieldResonance", 1.0f, 1.0f),
            new Cue(16.28f, "S_PillarAlarm", 1.0f, 1.2f),
            new Cue(16.68f, "S_PillarAlarm", 1.0f, 1.2f),
            new Cue(17.05f, "S_FieldOverload", 1.0f, 1.0f),
            new Cue(17.98f, "EnemySeek", 0.67f, 1.0f),
            new Cue(18.4f, "S_ShieldResonance", 1.0f, 1.0f),
            new Cue(20.16f, "S_KnifeDraw", 1.0f, 1.0f),
            new Cue(20.82f, "S_Swing", 1.0f, 1.0f),
            new Cue(21.32f, "S_SwingBack", 1.0f, 1.0f),
            new Cue(21.89f, "S_Stab", 1.0f, 1.0f),
            new Cue(22.48f, "CutMetal", 0.84f, 1.0f),
            new Cue(22.91f, "CutWood", 0.84f, 1.0f),
            new Cue(23.34f, "CutGlass", 0.84f, 1.0f),
            new Cue(23.77f, "CutRubber", 0.84f, 1.0f),
            new Cue(24.2f, "CutStone", 0.84f, 1.0f),
            new Cue(24.63f, "CutSoil", 0.84f, 1.0f),
            new Cue(26.38f, "StepStone", 0.48f, 1.0f),
            new Cue(26.802f, "StepStone", 0.48f, 1.0f),
            new Cue(27.224f, "StepStone", 0.48f, 1.0f),
            new Cue(27.646f, "StepStone", 0.48f, 1.0f),
            new Cue(28.07f, "StepMetal", 0.66f, 1.05f),
            new Cue(28.347f, "StepMetal", 0.66f, 1.05f),
            new Cue(28.624f, "StepMetal", 0.66f, 1.05f),
            new Cue(28.901f, "StepMetal", 0.66f, 1.05f),
            new Cue(29.178f, "StepMetal", 0.66f, 1.05f),
            new Cue(29.55f, "StepSoil", 0.48f, 1.0f),
            new Cue(30.03f, "StepSoil", 0.48f, 1.0f),
            new Cue(30.51f, "StepWood", 0.48f, 1.0f),
            new Cue(30.99f, "StepWood", 0.48f, 1.0f),
            new Cue(31.47f, "StepGlass", 0.48f, 1.0f),
            new Cue(31.95f, "StepGlass", 0.48f, 1.0f),
            new Cue(32.43f, "StepRubber", 0.48f, 1.0f),
            new Cue(32.91f, "StepRubber", 0.48f, 1.0f),
            new Cue(33.39f, "Jump", 0.75f, 1.0f),
            new Cue(34.83f, "Jump", 0.75f, 1.0f),
            new Cue(35.54f, "LandStone", 5.95f, 1.009863f),
            new Cue(36.12f, "Slide", 0.75f, 1.0f),
            new Cue(37.07f, "Jump", 0.75f, 1.0f),
            new Cue(37.75f, "LandMetal", 7.4f, 0.97411f),
            new Cue(38.13f, "StepMetal", 0.66f, 1.05f),
            new Cue(38.42f, "StepMetal", 0.66f, 1.05f),
            new Cue(38.91f, "SlideMetal", 0.75f, 1.0f),
            new Cue(39.79f, "SlideWood", 0.75f, 1.0f),
            new Cue(40.67f, "SlideSoil", 0.75f, 1.0f),
            new Cue(41.55f, "SlideGlass", 0.75f, 1.0f),
            new Cue(42.43f, "SlideRubber", 0.75f, 1.0f),
            new Cue(44.4f, "S_Draw", 1.0f, 1.0f),
            new Cue(44.9f, "ScorpionDraw", 1.0f, 1.0f),
            new Cue(45.51f, "S_Empty", 1.0f, 1.0f),
            new Cue(45.81f, "S_Reload", 1.0f, 1.0f),
            new Cue(47.56f, "S_Suppressed", 1.0f, 1.0f),
            new Cue(49.06f, "S_Draw", 1.0f, 1.0f),
            new Cue(49.26f, "StepStone", 0.48f, 1.0f),
            new Cue(49.67f, "StepStone", 0.48f, 1.0f),
            new Cue(49.69f, "EnemySeek", 0.64f, 1.0f),
            new Cue(49.93f, "S_Pistol", 1.0f, 1.0f),
            new Cue(49.93f, "Body", 0.68f, 1.0f),
            new Cue(50.3f, "S_RedAlt", 1.0f, 1.0f),
            new Cue(50.3f, "Body", 0.68f, 1.0f),
            new Cue(50.73f, "S_ShieldResonance", 1.0f, 1.0f),
            new Cue(51.08f, "EnemyStraight", 0.57f, 1.0f),
            new Cue(51.23f, "S_BluePistol", 1.0f, 1.0f),
            new Cue(51.23f, "Head", 0.82f, 1.0f),
            new Cue(51.6f, "Jump", 0.75f, 1.0f),
            new Cue(52.21f, "LandStone", 7.4f, 0.97411f),
            new Cue(52.56f, "SlideMetal", 0.75f, 1.0f),
            new Cue(52.85f, "EnemyRat", 0.66f, 1.0f),
            new Cue(53.41f, "ScorpionDraw", 0.78f, 1.0f),
            new Cue(53.75f, "ScorpionRed", 0.76f, 0.96f),
            new Cue(53.816667f, "ScorpionRed", 0.76f, 1.0f),
            new Cue(53.883333f, "ScorpionRed", 0.76f, 1.02f),
            new Cue(53.95f, "ScorpionRed", 0.76f, 0.99f),
            new Cue(54.016667f, "ScorpionRed", 0.76f, 1.05f),
            new Cue(54.04f, "S_RatRed", 1.0f, 1.0f),
            new Cue(54.083333f, "ScorpionRed", 0.76f, 0.963f),
            new Cue(54.18f, "EnemySeek", 0.66f, 1.0f),
            new Cue(54.52f, "S_ShieldResonance", 1.0f, 1.0f),
            new Cue(55.07f, "S_KnifeDraw", 1.0f, 1.0f),
            new Cue(55.73f, "S_Swing", 1.0f, 1.0f),
            new Cue(55.87f, "CutMetal", 0.84f, 1.0f),
            new Cue(56.28f, "S_SwingBack", 1.0f, 1.0f),
            new Cue(56.45f, "Body", 0.68f, 1.0f),
            new Cue(58.19f, "DriveDoor", 0.46f, 1.0f),
            new Cue(60.43f, "Scrape", 0.67f, 1.0f),
            new Cue(61.04f, "Impact", 0.94f, 0.65f),
            new Cue(61.81f, "S_ShieldResonance", 1.0f, 1.0f),
            new Cue(62.44f, "S_FieldOverload", 1.0f, 1.0f),
        };

        // 路径由本次会话的时间戳生成，不复用上次的回放文件。
        static string Output => Path.Combine(Path.GetFullPath(Path.Combine(Application.dataPath, "../Library/CombatAudioReview")),
            SessionState.GetString(Key+".stamp", ""));
        static string Stamp => SessionState.GetString(Key+".stamp", "");
        static string Report => Path.Combine(Output, "Report.txt");
        static bool Requested => SessionState.GetBool(Key, false);
        static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
        static readonly List<float> Samples = new List<float>();
        static readonly StringBuilder Trace = new StringBuilder();
        static readonly StringBuilder Fired = new StringBuilder();
        static Hunter hunter;
        static ImpactSurface ground;
        static PassageDoor gate;
        static AudioSource drive;
        static AudioSource weapon, slide;
        static AudioSource[] rapid;
        static int channels, hz, cursor, zeroFrames, frames, nextLog;
        static float bodyMin, killMin, slideMin, restored, captureOriginal, tailMin, tailRecovered;
        static bool ownRenderer, configured, ending;
        static double deadline, dspOrigin;
        static int launches;
        // 加载时只注册回调。只有显式点击菜单才会请求一次测试。
        static CombatAudioReview()
        {
            EditorApplication.playModeStateChanged += State;
            AssemblyReloadEvents.beforeAssemblyReload += BeforeReload;
            EditorApplication.quitting += OnQuit;
            if (Requested && SessionState.GetBool(Key+".reload",false))
                EditorApplication.delayCall += CancelInterrupted;
        }

        [MenuItem("黑暗森林/验证/录制九类战斗声音",true)]
        static bool Ready() => !Requested && !EditorApplication.isPlayingOrWillChangePlaymode &&
            !EditorApplication.isCompiling && !Application.isBatchMode;

        [MenuItem("黑暗森林/验证/录制九类战斗声音")]
        public static void Run()
        {
            if (!Ready()) { Debug.LogWarning("暂时无法启动录音，请在编辑器空闲时执行。"); return; }
            bool prepared=false;
            try
            {
                PortPlayReview.Prepare(SceneFile);
                prepared=true;
                SessionState.SetString(Key+".stamp", DateTime.Now.ToString("yyyyMMdd_HHmmss_fff",Invariant));
                Directory.CreateDirectory(Output);
                using (var begin=new StreamWriter(File.Open(Report,FileMode.CreateNew,FileAccess.Write)))
                    begin.WriteLine("BEGIN "+DateTime.Now.ToString("s")+" Unity "+Application.unityVersion);
                SessionState.SetBool(Key,true);
                SessionState.SetBool(Key+".finished",false);
                EditorApplication.EnterPlaymode();
            }
            catch (Exception ex)
            {
                if (prepared) Restore();
                Debug.LogException(ex);
            }
        }

        static void Log(string line)
        {
            if (Stamp.Length!=0)
            {
                try { File.AppendAllText(Report,line+Environment.NewLine); }
                catch (Exception ex) { Debug.LogWarning("战斗声音报告写入失败　"+ex.Message); }
            }
            Debug.Log("[CombatAudioReview] "+line);
        }

        static void Restore()
        {
            try { PortPlayReview.Restore(); }
            finally
            {
                EditorApplication.update-=Timeout;
                SessionState.EraseBool(Key);
                SessionState.EraseBool(Key+".finished");
                SessionState.EraseBool(Key+".reload");
                SessionState.EraseString(Key+".stamp");
                Samples.Clear();
                Samples.Capacity=0;
                rapid=null;
                hunter=null;
                ground=null;
                gate=null;
                weapon=slide=drive=null;
            }
        }

        static void BeforeReload()
        {
            // 正常进入播放前的重载尚未建立录制器，无需取消。
            if (!Requested || !EditorApplication.isPlaying || ending) return;
            SessionState.SetBool(Key+".reload",true);
            StopOwnedRenderer();
        }

        static void CancelInterrupted()
        {
            if (!Requested || !SessionState.GetBool(Key+".reload",false)) return;
            if (EditorApplication.isPlaying) Finish(false,"录音因重新编译中断。");
            else Restore();
        }

        static void OnQuit()
        {
            if (!Requested) return;
            try { StopOwnedRenderer(); }
            finally { Restore(); }
        }

        static void State(PlayModeStateChange state)
        {
            if (!Requested) return;
            if (state==PlayModeStateChange.EnteredPlayMode)
            {
                ending=false;
                SessionState.EraseBool(Key+".reload");
                try { Setup(); }
                catch (Exception ex) { Finish(false,ex.ToString()); }
            }
            if (state==PlayModeStateChange.ExitingPlayMode)
            {
                ending=true;
                EditorApplication.update-=Timeout;
                StopOwnedRenderer();
                if (!SessionState.GetBool(Key+".finished",false)) Log("CANCEL 播放提前结束");
            }
            if (state==PlayModeStateChange.EnteredEditMode)
            {
                string folder=Output;
                try { StopOwnedRenderer(); }
                finally { Restore(); }
                try { File.AppendAllText(Path.Combine(folder,"Report.txt"),"RESTORED edit mode"+Environment.NewLine); }
                catch (Exception ex) { Debug.LogWarning("恢复记录写入失败　"+ex.Message); }
                Debug.Log("战斗声音录制已结束，结果见 "+folder);
            }
        }

        static void Timeout()
        {
            if (ending || !Requested) return;
            try
            {
                if (EditorApplication.timeSinceStartup>deadline) Finish(false,"录音超时。");
                else if (Time.frameCount%30==0 && PortPlayReview.Available<690) Finish(false,"系统内存余量不足。");
            }
            catch(Exception ex) { Finish(false,ex.Message); }
        }

        static void StopOwnedRenderer()
        {
            try
            {
                if (ownRenderer) { ownRenderer=false; AudioRenderer.Stop(); }
            }
            catch (Exception ex) { Debug.LogWarning("结束录音异常　"+ex.Message); }
            finally
            {
                if (configured) { Time.captureDeltaTime=captureOriginal; configured=false; }
            }
        }
        static void Finish(bool okay,string why)
        {
            if (ending || !Requested) return;
            ending=true;
            StopOwnedRenderer();
            EditorApplication.update-=Timeout;
            SessionState.SetBool(Key+".finished",true);
            Log((okay?"PASS ":"FAIL ")+why);
            // 只结束本次菜单发起的播放会话，绝不退出编辑器。
            string stamp=Stamp;
            EditorApplication.delayCall+=() =>
            {
                if (Requested && Stamp==stamp && EditorApplication.isPlaying)
                    EditorApplication.ExitPlaymode();
            };
        }
        static object Call(string method, params object[] args)
        {
            var fn=typeof(Hunter).GetMethod(method,Hidden);
            if (fn==null) throw new MissingMethodException(method);
            return fn.Invoke(hunter,args);
        }
        static T Field<T>(string field) where T:class =>
            typeof(Hunter).GetField(field,Hidden)?.GetValue(hunter) as T;
        static void Setup()
        {
            ending=false;
            if (SceneManager.GetActiveScene().path!=SceneFile) throw new InvalidOperationException("Not running the dedicated QA scene");
            if (Hunter.Current || UnityEngine.Object.FindFirstObjectByType<AudioListener>())
                throw new InvalidOperationException("Unexpected player/listener in the isolated scene");
            CombatAudioAudit.Verify();
            var library=AssetDatabase.LoadAssetAtPath<GameLibrary>("Assets/DarkWoods/Game/游戏资源.asset");
            if (!library) throw new InvalidOperationException("GameLibrary missing");
            var floor=new GameObject("QA material floor");
            floor.transform.position=Vector3.down*.10f;
            floor.AddComponent<BoxCollider>().size=new Vector3(12,.2f,12);
            ground=floor.AddComponent<ImpactSurface>();
            Physics.SyncTransforms();
            var root=new GameObject("QA arena");
            root.SetActive(false);
            var arena=root.AddComponent<Arena>();
            arena.library=UnityEngine.Object.Instantiate(library);

            arena.手工波次=true;
            arena.自动进波=false;
            arena.mode=Arena.Mode.基础;
            root.SetActive(true);
            arena.enabled=false;
            hunter=Hunter.Current;
            if (!hunter || !hunter.eye) throw new InvalidOperationException("Arena did not create a Hunter");
            // Keep Hunter.LateUpdate and actual audio components active. Bypass input, movement and spawning.
            typeof(Hunter).GetProperty("StoryLocked",Hidden).SetValue(hunter,true);
            var hud=hunter.GetComponent<HunterHUD>();
            if (hud) hud.enabled=false;
            hunter.Lock(false);
            hunter.eye.transform.localPosition=Vector3.up*1.55f;
            ground.材质=SurfaceKind.混凝土;
            if (UnityEngine.Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Length!=1)
                throw new InvalidOperationException("Need exactly one listener");
            if (AudioListener.pause || AudioListener.volume<=0 || Time.timeScale<=0)
                throw new InvalidOperationException("Paused or muted project. No volume change made.");
            hz=AudioSettings.outputSampleRate;
            if(hz<16000) throw new InvalidOperationException("No audio output. Do not use -disableAudio.");
            channels=AudioSettings.GetConfiguration().speakerMode switch
            {
                AudioSpeakerMode.Mono=>1, AudioSpeakerMode.Quad=>4, AudioSpeakerMode.Surround=>5,
                AudioSpeakerMode.Mode5point1=>6, AudioSpeakerMode.Mode7point1=>8, _=>2
            };
            Samples.Clear();Samples.Capacity=Math.Max(Samples.Capacity,(int)(hz*channels*68));
            Trace.Clear();Trace.AppendLine("seconds,dspSeconds,pistolGain,rapidGain,slideGain,ratTailGain,railPitch,railGain");
            Fired.Clear();Fired.AppendLine("requested,dispatch,key");
            frames=cursor=zeroFrames=launches=nextLog=0;
            bodyMin=killMin=slideMin=tailMin=1;restored=tailRecovered=0;
            deadline=EditorApplication.timeSinceStartup+300;
            EditorApplication.update+=Timeout;
            Log($"PlayMode {hunter.name} / {hz} Hz / {channels} channels / cues {Cues.Length}");
            hunter.StartCoroutine(Record());
        }

        static IEnumerator Record()
        {
            // 等待场景初始化及异步音频预取完成。
            for (int i=0;i<6;i++) yield return null;
            foreach (var label in new[]{"rifleB","rifleC","warningShort","warningRise","leftHeel","rightHeel"})
            {
                ResourceRequest pending=Field<ResourceRequest>(label);
                if(pending!=null && !pending.isDone)yield return pending;
                var clip=pending?.asset as AudioClip;
                if(!clip || clip.loadState!=AudioDataLoadState.Loaded)
                {
                    Finish(false,"Missing optional action clip "+label);yield break;
                }
                Log("Warm "+label+"="+clip.name);
            }
            while (!ending)
            {
                bool more;
                try { more=Tick(); }
                catch(Exception ex) { Finish(false,ex.ToString()); yield break; }
                if (!more) yield break;
                yield return null;
            }
        }

        static bool Tick()
        {
            if (!ownRenderer)
            {
                // AudioRenderer 依赖非零采集步长，所有中断分支均恢复原值。
                captureOriginal=Time.captureDeltaTime;
                Time.captureDeltaTime=1f/Fps;
                configured=true;
                if (!AudioRenderer.Start()) throw new InvalidOperationException("AudioRenderer refused capture, quit other recorders");
                ownRenderer=true;
                dspOrigin=AudioSettings.dspTime;
            }
            double t=Samples.Count/(double)(hz*channels)-Lead;
            while (cursor<Cues.Length && Cues[cursor].time<=t+.00005)
            {
                var cue=Cues[cursor++];
                Dispatch(cue);
                Fired.AppendFormat(Invariant,"{0:F4},{1:F5},{2}\n",cue.time,t,cue.key);
            }
            // A coroutine runs immediately before LateUpdate. Apply the real volume coefficients before pulling this block.
            Call("LateUpdate");
            Measure(t);
            int count=AudioRenderer.GetSampleCountForCaptureFrame();
            if (count<0 || count>hz) throw new InvalidOperationException("Invalid audio frame size: "+count);
            zeroFrames = count==0 ? zeroFrames+1 : 0; if (zeroFrames>240) throw new InvalidOperationException("AudioRenderer stalled for 241 consecutive frames");
            using (var frame=new NativeArray<float>(count*channels,Allocator.Temp))
            {
                if (!AudioRenderer.Render(frame)) throw new InvalidOperationException("AudioRenderer.Render returned false");
                for (int i=0;i<frame.Length;i++) Samples.Add(frame[i]);
            }
            frames++;
            if (t>=nextLog) {Log("Rendered "+nextLog+" s, DSP elapsed "+(AudioSettings.dspTime-dspOrigin).ToString("F3",Invariant));nextLog+=10;}
            if(t<Ends[Ends.Length-1]+.35f)return true;
            StopOwnedRenderer();
            Export();
            return false;
        }

        static void Measure(double t)
        {
            if (!weapon) weapon=Field<AudioSource>("singleVoice");
            if (!slide) slide=Field<AudioSource>("slideVoice");
            if (rapid==null) rapid=Field<AudioSource[]>("rapidVoices");
            float a=weapon?weapon.volume:1, b=1, c=slide?slide.volume:1;
            if (rapid!=null) foreach(var s in rapid) if (s) b=Mathf.Min(b,s.volume);
            var rat=Field<AudioSource>("ratVoice");
            float d=rat?rat.volume:1;
            Trace.AppendFormat(Invariant,"{0:F6},{1:F6},{2:F4},{3:F4},{4:F4},{5:F4},{6:F4},{7:F4}\n",t,AudioSettings.dspTime-dspOrigin,a,b,c,d,drive && drive.isPlaying?drive.pitch:0f,drive?drive.volume:0f);
            double u=t-Starts[7];
            if (u>.99 && u<1.2) bodyMin=Mathf.Min(bodyMin,a);
            if (u>3.9 && u<4.2) slideMin=Mathf.Min(slideMin,c);
            if (u>5.1 && u<5.33) killMin=Mathf.Min(killMin,b);
            if (u>5.93 && u<6.12) restored=Mathf.Max(restored,Mathf.Min(a,b,c));
            if (u>5.24 && u<5.38) tailMin=Mathf.Min(tailMin,d);
            if (u>5.48 && u<5.54) tailRecovered=Mathf.Max(tailRecovered,d);
        }

        static SurfaceKind Surface(string key)
        {
            if(key.Contains("Metal"))return SurfaceKind.金属;
            if(key.Contains("Wood"))return SurfaceKind.木材;
            if(key.Contains("Glass"))return SurfaceKind.玻璃;
            if(key.Contains("Rubber"))return SurfaceKind.橡胶;
            if(key.Contains("Soil"))return SurfaceKind.泥土;
            return SurfaceKind.混凝土;
        }

        static void Dispatch(Cue cue)
        {
            string key=cue.key;
            if(key.StartsWith("Step") || key.StartsWith("Slide") || key.StartsWith("Land"))
            {
                ground.材质=Surface(key);
                if ((SurfaceKind)Call("Underfoot")!=ground.材质) throw new InvalidOperationException("Floor detection failed: "+key);
                if(key.StartsWith("Step"))Call("FootAudio",cue.gain,cue.pitch);
                else if (key.StartsWith("Slide"))Call("SlideAudio");
                else Call("LandAudio",Mathf.InverseLerp(2.7f,10f,cue.gain));
                return;
            }
            if (key=="DriveDoor")
            {
                var root=new GameObject("QA passage");
                root.SetActive(false);
                root.transform.position=hunter.transform.position+new Vector3(0,.42f,1.04f);
                gate=root.AddComponent<PassageDoor>();
                gate.左扇=new GameObject("Left").transform;gate.左扇.SetParent(root.transform,false);
                gate.右扇=new GameObject("Right").transform;gate.右扇.SetParent(root.transform,false);
                gate.开关用时=2;
                root.SetActive(true);
                drive=gate.GetComponent<AudioSource>();
                if(!gate.TryOpen(hunter))throw new InvalidOperationException("PassageDoor could not open");
                return;
            }
            if (key.StartsWith("Enemy"))
            {
                var kind=key=="EnemyStraight"?Shot.直线:key=="EnemySeek"?Shot.空中追踪:Shot.机械鼠;
                var src=hunter.arena.transform;
                var where=hunter.eye.transform.position+new Vector3(kind==Shot.机械鼠?1.5f:-1.2f,0,5.65f);
                // Same-frame salvos should coalesce to one voice.
                for (int i=0;i<3;i++)Call("EnemyLaunch",src,kind,where);
                var active=hunter.arena.GetComponentsInChildren<AudioSource>()
                    .Count(s=>s.name=="敌方发射声源" && s.clip && s.clip.name==key && s.spatialBlend==1 && s.isPlaying);
                if (active>0)launches++;
                return;
            }
            if(key=="S_RatRed" || key=="S_RatBlue"){Call("RatDestroyed",key=="S_RatRed"?0:1);return;}
            if(key=="S_ShieldResonance"){Call("ShieldParryAudio");return;}
            if(key.StartsWith("S_"))
            {
                if(key=="S_CoreChime" || key=="S_Hit" || key=="S_Empty" || key=="S_FieldOverload" || key=="S_PillarAlarm")
                    hunter.Sound(key,cue.pitch);
                else Call("WeaponSound",key);
                return;
            }
            Call("FieldSound",key,cue.gain,cue.pitch);
        }

        static float WriteWav(string name,double start,double end)
        {
            int first=(int)Math.Round((start+Lead)*hz)*channels;
            int count=(int)Math.Round((end-start)*hz)*channels;
            float peak=0;
            double sum=0;
            int clips=0;
            using(var file=new BinaryWriter(File.Open(Path.Combine(Output,name+".wav"),FileMode.CreateNew)))
            {
                void Four(string text)=>file.Write(Encoding.ASCII.GetBytes(text));
                Four("RIFF");file.Write(36+count*2);Four("WAVE");Four("fmt ");file.Write(16);
                file.Write((short)1);file.Write((short)channels);file.Write(hz);file.Write(hz*channels*2);
                file.Write((short)(2*channels));file.Write((short)16);Four("data");file.Write(count*2);
                for(int i=first;i<first+count;i++)
                {
                    float x=Samples[i];
                    if (float.IsNaN(x)||float.IsInfinity(x)) throw new InvalidOperationException("Non-finite sample "+name);
                    peak=Mathf.Max(peak,Mathf.Abs(x));
                    sum+=x*x;if(Mathf.Abs(x)>=1)clips++;
                    file.Write((short)Mathf.RoundToInt(Mathf.Clamp(x,-1,1)*32767));
                }
            }
            Log(string.Format(Invariant,"{0} peak={1:F6} rms={2:F6} clippedSamples={3}",name,peak,Math.Sqrt(sum/count),clips));
            return peak;
        }

        static void Export()
        {
            File.WriteAllText(Path.Combine(Output,"GainTrace.csv"),Trace.ToString());
            File.WriteAllText(Path.Combine(Output,"Events.csv"),Fired.ToString());
            var timeline=new StringBuilder("Unity PlayMode · 九类战斗声音回放 · 时间以 All.wav 起点计\n");
            string[] labels={"开火","命中","敌弹与格挡","刀具","脚步","跳跃落地与滑铲","武器操作","混战","机关与护盾"};
            bool audio=true;
            for(int i=0;i<Titles.Length;i++)
            {
                float peak=WriteWav(Titles[i],Starts[i],Ends[i]);
                audio &= peak>.001f && peak<1f;
                timeline.AppendFormat(Invariant,"{0:F2} – {1:F2} s   {2}.wav   {3}\n",Starts[i],Ends[i],Titles[i],labels[i]);
            }
            File.WriteAllText(Path.Combine(Output,"Timeline.txt"),timeline.ToString());
            WriteWav("All",0,Ends[Ends.Length-1]);
            bool routing=bodyMin<.55f && slideMin<.116f && killMin<.156f && restored>.98f && tailMin<.506f && tailRecovered>.98f;
            Log($"Tail duck={tailMin:F4} recovered={tailRecovered:F4}");
            bool opened=gate && gate.FullyOpen;
            Log(string.Format(Invariant,"Frames={0} bodyGun={1:F3} ratGun={2:F3} ratSlide={3:F3} recovered={4:F3} launches={5} opened={6}",
                frames,bodyMin,killMin,slideMin,restored,launches,opened));
            Finish(audio && routing && opened && launches>0 && cursor==Cues.Length,"Audio="+audio+" Dips="+routing+" Door="+opened+" Events="+cursor+"/"+Cues.Length);
        }
    }
}
#endif
