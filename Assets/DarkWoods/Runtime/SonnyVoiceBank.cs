using System;
using UnityEngine;

namespace DarkWoods
{
    [CreateAssetMenu(menuName = "黑暗森林/Sonny 声音方案")]
    public sealed class SonnyVoiceBank : ScriptableObject
    {
        [Serializable] public sealed class Take
        {
            public string 名称;
            [Tooltip("留空时用原版电子音节合成。可将自己的配音拖入此处。")]
            public AudioClip 塔的介绍;
            [Tooltip("依次为铸造井、运输船、交通中枢、开门、初见障碍石。空槽使用电子音节。")]
            public AudioClip[] 港区对话 = new AudioClip[5];
            [Range(.55f,1.55f)] public float 音高 = 1;
            [Range(0,1)] public float 音量 = .64f;
            [Range(.65f,1.45f)] public float 教学电子音高 = 1;
            [Range(0,1)] public float 教学音量 = .37f;
        }
        [TextArea] public string 入港台词 = "兰，看见远处那座塔了吗？那是**修普诺斯塔**。人类最后的梦，都锁在里面。我们得去那儿。";
        public Take[] 版本 = Array.Empty<Take>();
        [HideInInspector] public int 使用版本;
        public Take Current => 版本 is {Length:>0} ? 版本[Mathf.Clamp(使用版本,0,版本.Length-1)] : null;
        public static SonnyVoiceBank Load()=>Resources.Load<SonnyVoiceBank>("SonnyVoiceBank");

        public enum Sample { Tower, Door, Furnace, Tutorial }

        public AudioClip Preview(int index, bool port) =>
            Preview(index, port ? Sample.Tower : Sample.Tutorial);

        public AudioClip Preview(int index, Sample sample)
        {
            if(版本==null || (uint)index>=(uint)版本.Length || 版本[index]==null)return null;
            var v=版本[index];
            AudioClip Cue(int slot) => v.港区对话!=null && slot<v.港区对话.Length ? v.港区对话[slot] : null;
            string line;
            AudioClip clip;
            switch(sample)
            {
                case Sample.Tower: line=入港台词; clip=v.塔的介绍; break;
                case Sample.Door: line="门开了，兰。我们走吧。"; clip=Cue(3); break;
                case Sample.Furnace: line="兰，等眼罩滑开，盯住最亮的那只眼，用同色的枪打它。"; clip=Cue(0); break;
                default: line="兰，听得见吗？是我，Sonny。"; clip=null; break;
            }
            // Match HunterHUD.PortTick and Say. Empty non-arrival cues use tutorial settings.
            bool recorded=clip;
            bool port=recorded || sample==Sample.Tower;
            if(!recorded)
            {
                var msg=new SonnyLine(line);
                clip=SonnySpeech.Make(msg.Plain,msg.Duration-.28f);
            }
            float pitch=port?v.音高:v.教学电子音高, volume=port?v.音量:v.教学音量;
            try
            {
                if(recorded && clip.loadState!=AudioDataLoadState.Loaded &&
                    (!clip.LoadAudioData() || clip.loadState!=AudioDataLoadState.Loaded))return null;
                int ch=clip.channels;
                float[] raw=new float[clip.samples*ch];
                if(!clip.GetData(raw,0))return null;
                int frames=Mathf.Max(1,Mathf.FloorToInt(clip.samples/Mathf.Max(.1f,pitch)));
                float[] output=new float[frames*ch];
                for(int i=0;i<frames;i++)
                {
                    float s=i*pitch; int at=Mathf.Min((int)s,clip.samples-1);
                    for(int c=0;c<ch;c++)output[i*ch+c]=volume*Mathf.Lerp(raw[at*ch+c],raw[Mathf.Min(clip.samples-1,at+1)*ch+c],s-at);
                }
                var take=AudioClip.Create("试听 · "+v.名称,frames,ch,clip.frequency,false);
                take.SetData(output,0);return take;
            }
            finally { if(!recorded && !Application.isPlaying)DestroyImmediate(clip);else if(!recorded)Destroy(clip); }
        }
    }
}
