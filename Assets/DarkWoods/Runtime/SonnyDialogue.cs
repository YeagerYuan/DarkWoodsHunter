using System;
using UnityEngine;
using Line = DarkWoods.BossSpeech.Line;

namespace DarkWoods
{
    // 与现有 Sonny01、SonnyVoiceBank、BossSpeech 共用编辑入口，各自保留唯一的台词来源。
    public sealed class SonnyDialogue : ScriptableObject
    {
        public AudioClip 入港录音;
        public Line 追踪弹受击 = new();
        public Line 混合拦截 = new() { 台词 = "来往的汽车，可以用盾来弹开。试试看吧，兰！" };
        public Line 机关开门 = new(), 初见障碍石 = new(), 旧港运输船 = new(), 首次轰炸 = new();
        public Line[] 终局提议 = Array.Empty<Line>(), 拒绝回应 = Array.Empty<Line>();
        public string 毁灭选项, 拒绝选项;
        public string 登机提示, 飞往港区, 重玩序章, 留在停机坪;

        [Serializable] public sealed class PrologueTake
        {
            public int 脚本行;
            public string 原句;
            public AudioClip 录音;
        }
        public PrologueTake[] 序章录音 = Array.Empty<PrologueTake>();

        static SonnyDialogue bank;
        public static SonnyDialogue Load() => bank ? bank : bank = Resources.Load<SonnyDialogue>("SonnyDialogue");

        // 与教学脚本相同的非空行索引。相同台词可以用不同录音，外部改词时不串音。
        public AudioClip TutorialClip(int index, string text)
        {
            if (序章录音 != null)
                foreach (var entry in 序章录音)
                    if (entry != null && entry.脚本行 == index && entry.原句 == text) return entry.录音;
            return null;
        }

        public static AudioClip Recording(string text, AudioClip assigned, SonnyVoiceBank.Take take)
        {
            if (assigned || take == null || string.IsNullOrWhiteSpace(text)) return assigned;
            return take.FindClip(text);
        }

        // 只准备声音，由调用方播放，并在结束后释放临时合成的 clip。
        public static SonnyLine Voice(Line item, AudioSource source, out bool generated)
        {
            var message = new SonnyLine(item?.台词 ?? "");
            Configure(message, item?.录音, source, PlayerPrefs.GetFloat("DWH.Sonny", 1), out generated);
            return message;
        }

        internal static float Configure(SonnyLine message, AudioClip assigned, AudioSource source, float level, out bool generated)
        {
            var take = SonnyVoiceBank.Load()?.Current;
            source.pitch = take?.音高 ?? 1f;
            float volume = (take?.音量 ?? .37f) * .65f;
            source.volume = volume * level;
            source.clip = Recording(message.Plain, assigned, take);
            generated = false;
            if (string.IsNullOrWhiteSpace(message.Plain)) source.clip = null;
            else if (source.clip)
                message.VoiceDuration = source.clip.length / Mathf.Max(.1f, source.pitch) + .25f;
            else
            {
                source.clip = take?.Render(message) ?? SonnySpeech.Make(message.Plain, message.Duration - .28f);
                generated = true;
            }
            return volume;
        }
    }
}
