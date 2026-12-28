using System;
using UnityEngine;

namespace DarkWoods
{
    [CreateAssetMenu(menuName = "黑暗森林/Sonny 声音方案")]
    public sealed class SonnyVoiceBank : ScriptableObject
    {
        public const string FieldWarning="巴贝奇会释放逻辑强力场，必须使用相同颜色的力场抵挡！";
        public const string CoreWarning="巴贝奇的炉顶核心已经濒临崩溃了，上去给它最后一击吧，兰！";
        [Serializable] public sealed class LineClip
        {
            public string 台词;
            public AudioClip 录音;
        }
        [Serializable] public sealed class Take
        {
            public string 名称;
            [Tooltip("对白缺少单独录音时，用这段干声音节拼接。未指定则从本版本的开场取样。")]
            public AudioClip 通用音色;
            [Tooltip("留空时用原版电子音节合成。可将自己的配音拖入此处。")]
            public AudioClip 塔的介绍;
            [Tooltip("依次为铸造井、运输船、交通中枢、开门、初见障碍石。空槽使用电子音节。")]
            public AudioClip[] 港区对话 = new AudioClip[5];
            [Tooltip("巴贝奇每场战斗首次蓄力时的提示。留空使用当前音色生成。")]
            public AudioClip 逻辑强力场;
            [Tooltip("巴贝奇进入终结阶段时的提示。留空使用当前音色生成。")]
            public AudioClip 炉顶核心;
            [Tooltip("按纯文本台词匹配的整句配音（用于日语等全配音版本）。匹配成功直接播放对应录音。")]
            public LineClip[] 按句配音 = Array.Empty<LineClip>();
            [Range(.55f,1.55f)] public float 音高 = 1;
            [Range(0,1)] public float 音量 = .64f;
            [HideInInspector] public float 教学电子音高 = 1, 教学音量 = .37f;

            static string Normalize(string text)
            {
                if (string.IsNullOrWhiteSpace(text)) return "";
                if (text.IndexOf('<') < 0 && !text.Contains("**")) return text.Trim();
                return new SonnyLine(text).Plain.Trim();
            }

            internal AudioClip FindClip(string text)
            {
                string key = Normalize(text);
                if (key.Length == 0) return null;
                // 旧版按用途命名的录音只与原句配对。改写文字后不再播放旧台词。
                if (key == "兰，看见远处那座塔了吗？那是修普诺斯塔。" && 塔的介绍) return 塔的介绍;
                if (key == FieldWarning && 逻辑强力场) return 逻辑强力场;
                if (key == CoreWarning && 炉顶核心) return 炉顶核心;
                int slot = key switch
                {
                    "兰，等眼罩滑开，盯住最亮的那只眼，用同色的枪打它。" => 0,
                    "站到斑马线上，用红枪打亮起的红灯。碰上护盾，就用同色盾把车弹回去。" => 2,
                    "门开了，兰。我们走吧。" => 3,
                    "兰，前面这块石头有点奇怪。怎么才能把它弄开呢？" => 4,
                    _ => -1
                };
                if (港区对话 != null && slot >= 0 && slot < 港区对话.Length && 港区对话[slot]) return 港区对话[slot];
                if (按句配音 == null) return null;
                for (int i = 0; i < 按句配音.Length; i++)
                {
                    var entry = 按句配音[i];
                    if (entry == null || !entry.录音 || string.IsNullOrWhiteSpace(entry.台词)) continue;
                    if (string.Equals(Normalize(entry.台词), key, StringComparison.Ordinal))
                        return entry.录音;
                }
                return null;
            }

            // Rephrase dry grains instead of playing a whole unrelated line as dialogue.
            internal AudioClip Render(SonnyLine line)
            {
                var source=通用音色 ? 通用音色 : 塔的介绍;
                float span=(line.Duration-.28f)*Mathf.Max(.1f,音高);
                if(!source || source.samples<source.frequency/4)
                    return SonnySpeech.Make(line.Plain,span);
                int rate=source.frequency, channels=source.channels;
                int grain=rate/8;
                var pcm=new float[source.samples*channels];
                if(!source.GetData(pcm,0))return SonnySpeech.Make(line.Plain,span);
                var result=new float[(int)(rate*span)];
                var random=new System.Random(line.Plain.GetHashCode());
                // Nonverbal packs can retain complete chirps. Use shorter grains on spoken packs.
                bool chirp=通用音色;
                int step=chirp?grain*3:grain/2;
                int length=Mathf.Min(source.samples,step+grain/3);
                for(int i=0;i<result.Length;i+=step)
                {
                    int at=random.Next(source.samples-length+1);
                    var glyph=line.Plain[Mathf.Min(line.Plain.Length-1,(int)((long)i*line.Plain.Length/result.Length))];
                    if(char.IsPunctuation(glyph))continue;
                    for(int attempt=0;attempt<6;attempt++){
                        float energy=0;
                        for(int j=0;j<length;j+=32)energy+=Mathf.Abs(pcm[(at+j)*channels]);
                        if(energy>length*.00032f)break;
                        at=random.Next(source.samples-length+1);
                    }
                    for(int j=0;j<length && i+j<result.Length;j++)
                    {
                        float f=Mathf.Min(j,Mathf.Min(length-j-1,result.Length-i-j-1))/(grain/3f);
                        float fade=Mathf.SmoothStep(0,1,f);
                        result[i+j]+=pcm[(at+j)*channels]*fade;
                    }
                }
                return SonnySpeech.Clip("Sonny · "+名称,result,rate);
            }
        }
        [TextArea] public string 入港台词 = "兰，看见远处那座塔了吗？那是**修普诺斯塔**。人类最后的梦，都锁在里面。我们得去那儿。";
        public Take[] 版本 = Array.Empty<Take>();
        [HideInInspector] public int 使用版本;
        public Take Current => 版本 is {Length:>0} ? 版本[Mathf.Clamp(使用版本,0,版本.Length-1)] : null;
        public static SonnyVoiceBank Load()=>Resources.Load<SonnyVoiceBank>("SonnyVoiceBank");

        public enum Sample { Tower, Door, Furnace, Tutorial, Field, Core }

        public AudioClip Preview(int index, bool port) =>
            Preview(index, port ? Sample.Tower : Sample.Tutorial);

        public AudioClip Preview(int index, Sample sample)
        {
            if(版本==null || (uint)index>=(uint)版本.Length || 版本[index]==null)return null;
            var dialog = SonnyDialogue.Load();
            var bosses = BossSpeech.Load();
            string line;
            AudioClip clip;
            if (sample == Sample.Tower)
            {
                line = 入港台词;
                clip = dialog.入港录音;
            }
            else if (sample == Sample.Tutorial)
            {
                var chapter = Resources.Load<SonnyChapter>("Sonny");
                var script = chapter.对话.text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                int first = Array.FindIndex(script, row => !string.IsNullOrWhiteSpace(row) &&
                    !row.TrimStart().StartsWith("@") && !row.TrimStart().StartsWith("+") && !SonnyLine.IsAnswer(row.Trim()));
                if (first < 0) return null;
                line = script[first].Trim();
                clip = dialog.TutorialClip(first, line);
            }
            else
            {
                var cue = sample switch
                {
                    Sample.Door => dialog.机关开门,
                    Sample.Furnace => bosses.巴贝奇.各阶段.Length > 0 ? bosses.巴贝奇.各阶段[0] : null,
                    Sample.Field => bosses.逻辑强力场,
                    _ => bosses.巴贝奇.各阶段.Length > 3 ? bosses.巴贝奇.各阶段[3] : null
                };
                line = cue?.台词;
                clip = cue?.录音;
            }
            return Preview(index, line, clip);
        }

        public AudioClip Preview(int index, string line, AudioClip clip)
        {
            if (版本 == null || (uint)index >= (uint)版本.Length || 版本[index] == null ||
                string.IsNullOrWhiteSpace(new SonnyLine(line ?? "").Plain)) return null;
            var v = 版本[index];
            clip = SonnyDialogue.Recording(line, clip, v);
            bool recorded=clip;
            if(!recorded)
            {
                var msg=new SonnyLine(line);
                clip=v.Render(msg);
            }
            float pitch=v.音高, volume=v.音量;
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
