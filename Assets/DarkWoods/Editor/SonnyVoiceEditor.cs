using System;
#if UNITY_EDITOR_WIN
using System.IO;
using System.Runtime.InteropServices;
#else
using System.Reflection;
#endif
using UnityEditor;
using UnityEngine;
namespace DarkWoods.EditorTools
{
    [CustomEditor(typeof(SonnyVoiceBank))]
    public sealed class SonnyVoiceEditor : Editor
    {
#if UNITY_EDITOR_WIN
        // AudioUtil reloads a generated AudioClip from the asset database, losing its PCM.
        // Keep a pinned, in-memory WAV alive until playback stops. No temporary Asset imports.
        [DllImport("winmm.dll",EntryPoint="PlaySoundW",ExactSpelling=true)]
        static extern bool PlaySound(IntPtr wav,IntPtr module,uint flags);
        GCHandle previewBytes;
        const uint Async=1, NoDefault=2, Memory=4;
        static byte[] Wave(AudioClip clip)
        {
            int channels=clip.channels,rate=clip.frequency;
            var data=new float[checked(clip.samples*channels)];
            if(!clip.GetData(data,0))return null;
            using var stream=new MemoryStream(44+data.Length*2);
            using var w=new BinaryWriter(stream);
            w.Write(0x46464952);w.Write(36+data.Length*2);w.Write(0x45564157);
            w.Write(0x20746d66);w.Write(16);w.Write((short)1);w.Write((short)channels);
            w.Write(rate);w.Write(rate*2*channels);w.Write((short)(channels*2));w.Write((short)16);
            w.Write(0x61746164);w.Write(data.Length*2);
            foreach(float sample in data)w.Write((short)(32767*Mathf.Clamp(sample,-1,1)));
            return stream.ToArray();
        }
#else
        static readonly Type Util=typeof(AudioImporter).Assembly.GetType("UnityEditor.AudioUtil");
        const BindingFlags Api=BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
#endif
        AudioClip demo;
        [MenuItem("工具/Sonny/声音试听与选择")]
        static void Open()
        {
            var bank=SonnyVoiceBank.Load();
            if(!bank){Debug.LogError("找不到 Resources/SonnyVoiceBank");return;}
            Selection.activeObject=bank;
            EditorGUIUtility.PingObject(bank);
        }
        internal void Stop()
        {
            if(!demo)return;
#if UNITY_EDITOR_WIN
            if(previewBytes.IsAllocated){
                PlaySound(IntPtr.Zero,IntPtr.Zero,0);
                previewBytes.Free();
            }
#else
            Util?.GetMethod("StopAllPreviewClips",Api)?.Invoke(null,null);
#endif
            DestroyImmediate(demo);demo=null;
        }
        void OnDisable()=>Stop();
        bool mix;
        static AudioClip WithBackground(AudioClip speech, SonnyVoiceBank.Sample sample)
        {
            // Editor-only mono reference tracks. The saved take always contains clean speech.
            if(sample is SonnyVoiceBank.Sample.Field or SonnyVoiceBank.Sample.Core)sample=SonnyVoiceBank.Sample.Furnace;
            var bed=AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/DarkWoods/Editor/SonnyBeds/{sample}.wav");
            if(!bed || (bed.loadState!=AudioDataLoadState.Loaded && !bed.LoadAudioData()))
                return null;
            var bg=new float[bed.samples*bed.channels];
            var dry=new float[speech.samples*speech.channels];
            if(!bed.GetData(bg,0) || !speech.GetData(dry,0))return null;
            int offset=Mathf.RoundToInt(.35f*bed.frequency);
            int count=(int)(((long)speech.samples*bed.frequency+speech.frequency-1)/speech.frequency);
            var data=new float[Mathf.Max(offset+count,bed.samples)];
            for(int i=0;i<bed.samples;i++)data[i]=bg[i*bed.channels];
            for(int i=0;i<count;i++)
            {
                float pos=(float)((double)i*speech.frequency/bed.frequency);
                int a=Mathf.Min((int)pos,speech.samples-1), b=Mathf.Min(a+1,speech.samples-1);
                for(int c=0;c<speech.channels;c++)
                    data[offset+i]+=Mathf.Lerp(dry[a*speech.channels+c],dry[b*speech.channels+c],pos-a)/speech.channels;
            }
            float peak=0;
            foreach(float value in data)peak=Mathf.Max(peak,Mathf.Abs(value));
            if(peak>.98f)for(int i=0;i<data.Length;i++)data[i]*=.98f/peak;
            var result=AudioClip.Create("混音 · "+speech.name,data.Length,1,bed.frequency,false);
            result.SetData(data,0);
            return result;
        }
        void Play(SonnyVoiceBank bank,int i,SonnyVoiceBank.Sample sample)
        {
            Stop();
            demo=bank.Preview(i,sample);
            if(demo && mix && sample!=SonnyVoiceBank.Sample.Tutorial)
            {
                var dry=demo;
                try { demo=WithBackground(dry,sample); }
                finally { DestroyImmediate(dry); }
            }
            StartPreview();
        }
        internal void Play(string words, AudioClip clip)
        {
            Stop();
            var bank = (SonnyVoiceBank)target;
            demo = bank.Preview(bank.使用版本, words, clip);
            StartPreview();
        }
        void StartPreview()
        {
            if(!demo){Debug.LogWarning("请检查音频导入，试听需要载入时解压的本地音频。");return;}
#if UNITY_EDITOR_WIN
            var bytes=Wave(demo);
            if(bytes!=null)
            {
                previewBytes=GCHandle.Alloc(bytes,GCHandleType.Pinned);
                if(PlaySound(previewBytes.AddrOfPinnedObject(),IntPtr.Zero,Memory|Async|NoDefault))return;
            }
            Stop();
            Debug.LogWarning("无法播放 Sonny 试听，请检查当前声音输出设备。");
#else
            var play=Util?.GetMethod("PlayPreviewClip",Api,null,new[]{typeof(AudioClip),typeof(int),typeof(bool)},null);
            if(play==null){Debug.LogWarning("请检查音频导入，试听需要载入时解压的本地音频。");return;}
            play.Invoke(null,new object[]{demo,0,false});
#endif
        }
        public override void OnInspectorGUI()
        {
            var bank=(SonnyVoiceBank)target;
            if(GUILayout.Button("编辑全部台词与录音（含入港）"))SonnyDialogueWindow.Open();
            EditorGUILayout.HelpBox("点「使用」保存全局声音，下一句对白生效。教学和港区共用此版本、音高及音量。未录制的台词从通用音色或开场取样。",MessageType.Info);
            EditorGUILayout.LabelField("正在使用",bank.Current?.名称??"默认电子音");
            mix=GUILayout.Toolbar(mix?1:0,new[]{"单独试听","环境混音"})==1;
            if(mix)EditorGUILayout.HelpBox("开场配脚步，开门配机关，作战配混战。背景取自游戏录音，仅用于比较，教学始终单独试听。",MessageType.None);
            for(int i=0;i<(bank.版本?.Length??0);i++)
            {
                var v=bank.版本[i];if(v==null)continue;
                using(new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    GUILayout.Label((i==bank.使用版本?"●  ":"○  ")+v.名称,EditorStyles.boldLabel);
                    using(new EditorGUILayout.HorizontalScope())
                    {
                        if(GUILayout.Button("试听开场"))Play(bank,i,SonnyVoiceBank.Sample.Tower);
                        if(GUILayout.Button("开门后"))Play(bank,i,SonnyVoiceBank.Sample.Door);
                        if(GUILayout.Button("初战"))Play(bank,i,SonnyVoiceBank.Sample.Furnace);
                        if(GUILayout.Button("力场"))Play(bank,i,SonnyVoiceBank.Sample.Field);
                        if(GUILayout.Button("炉顶"))Play(bank,i,SonnyVoiceBank.Sample.Core);
                        if(GUILayout.Button("试听教学"))Play(bank,i,SonnyVoiceBank.Sample.Tutorial);
                        using(new EditorGUI.DisabledScope(bank.使用版本==i))
                            if(GUILayout.Button("使用")){
                                Undo.RecordObject(bank,"选择 Sonny 声音");
                                bank.使用版本=i;EditorUtility.SetDirty(bank);AssetDatabase.SaveAssetIfDirty(bank);
                            }
                    }
                }
            }
            if(GUILayout.Button("停止试听"))Stop();
            DrawDefaultInspector();
        }
    }
}
