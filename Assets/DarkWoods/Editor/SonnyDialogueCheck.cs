using System;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;
using DialogueArea = DarkWoods.EditorTools.SonnyDialogueBook.Group;

namespace DarkWoods.EditorTools
{
    // 复制资源，在内存中跑实际编辑、序章脚本回写、配音匹配。不会保存资产、打开场景或播放声音。
    public static class SonnyDialogueCheck
    {
        static void Check(bool condition, string reason)
        {
            if (!condition) throw new InvalidOperationException("Sonny 对白检查失败 · " + reason);
        }

        public static void Run()
        {
            var original = SonnyDialogueBook.Load();
            var dub = original.Voices.版本.Single(t => t.名称.Contains("Voidoll"));
            foreach (var row in original.Rows.Where(r => r.Spoken))
            {
                var clip = SonnyDialogue.Recording(row.Text, row.Clip, dub);
                Check(clip && clip.name.StartsWith("Voidoll_") && clip.length > 0, "未配音 " + row.Title);
            }
            Debug.Log("VOIDOLL PASS " + original.Rows.Count(r => r.Spoken) + " 条对白逐句匹配");
            var voices = Object.Instantiate(original.Voices);
            var bosses = Object.Instantiate(BossSpeech.Load());
            var extra = Object.Instantiate(original.Extra);
            var node = new GameObject("Sonny · 静音检查", typeof(AudioSource));
            var player = node.GetComponent<AudioSource>();
            AudioClip temporary = null;
            try
            {
                Check(extra.终局提议.Length > 0 && extra.拒绝回应.Length > 0, "终局缺少对白");
                var copy = SonnyDialogueBook.Capture(voices, bosses, extra, original.SourceText);
                var script = original.SourceText;
                Check(copy.Rows.Count == original.Rows.Count && copy.Rows.All(row => !row.Changed), "草稿初始化");
                var scripted = copy.Rows.Where(row => row.ScriptIndex >= 0).ToList();
                int replies = scripted.Count(row => !row.Spoken);
                Check(replies > 0 && replies % 3 == 0 && scripted.Count > replies, "教学选项数量");
                var clip = voices.版本.Select(take => take.塔的介绍).First(c => c);
                var first = scripted.First(row => row.Spoken);
                first.Text = "@终端一";
                Check(first.Error() != null, "禁止将教学对白替换为指令");
                first.Text = "一句\n两句";
                Check(first.Error() != null, "禁止片段跨行");
                first.Reset();
                var legacy = new SonnyVoiceBank.Take { 塔的介绍 = clip };
                Check(SonnyDialogue.Recording("兰，看见远处那座塔了吗？那是**修普诺斯塔**。", null, legacy) == clip &&
                    !SonnyDialogue.Recording("新入港台词", null, legacy), "入港录音应只匹配原词");
                for (int i = 0; i < copy.Rows.Count; i++)
                {
                    var row = copy.Rows[i];
                    row.Text = "检查第 " + i + " 句。";
                    if (row.Spoken) row.Clip = clip;
                }
                copy.Apply(script, value => script = value, _ => { });
                var roundTrip = SonnyDialogueBook.Capture(voices, bosses, extra, script);
                Check(copy.Rows.Count == roundTrip.Rows.Count, "脚本行数或分支被修改");
                for (int i = 0; i < copy.Rows.Count; ++i)
                {
                    var expected = copy.Rows[i];
                    var read = roundTrip.Rows[i];
                    Check(expected.Title == read.Title && expected.Spoken == read.Spoken &&
                        expected.Text == read.Text && expected.Clip == read.Clip, expected.Area + " / " + expected.Title);
                }
                Check(voices.入港台词 == copy.Rows[0].Text && extra.入港录音 == clip, "入港文本与录音");
                Check(roundTrip.Rows.Count(row => row.Area == DialogueArea.尼克斯终局 && !row.Spoken) == 2, "结局选项");
                var ask = SonnyDialogue.Voice(extra.终局提议[0], player, out bool generated);
                Check(!generated && player.clip == clip && ask.Plain == extra.终局提议[0].台词 &&
                    Mathf.Abs(ask.Duration - clip.length / player.pitch - .25f) < .01f, "自选录音与字幕时长");
                var line = SonnyDialogue.Voice(new BossSpeech.Line { 台词 = "检查未录制台词。" }, player, out generated);
                if (generated) temporary = player.clip;
                Check(generated && temporary && temporary != clip && line.Duration > 0, "缺少录音时选择电子语音");
                bool disabled = System.IO.File.ReadLines("ProjectSettings/AudioManager.asset")
                    .Any(setting => setting.Trim() == "m_DisableAudio: 1");
                float[] pcm;
                if (disabled)
                {
                    // 静音副本不分配 Unity 音频缓冲区，验证写入缓冲区前的合成波形。
                    float span = (line.Duration - .28f) * Mathf.Max(.1f, player.pitch);
                    pcm = SonnySpeech.Samples(line.Plain, span);
                    Check(pcm.Length == (int)(span * SonnySpeech.SampleRate), "电子语音样本时长");
                }
                else
                {
                    Check(temporary.samples > 0, "电子语音音频缓冲区");
                    pcm = new float[temporary.samples * temporary.channels];
                    Check(temporary.GetData(pcm, 0), "电子语音音频读取");
                }
                Check(pcm.All(value => !float.IsNaN(value) && !float.IsInfinity(value)) &&
                    pcm.Any(value => Mathf.Abs(value) > .001f), "电子语音波形");
                for (int i = 0; i < roundTrip.Rows.Count; ++i)
                {
                    roundTrip.Rows[i].Text = original.Rows[i].Text;
                    roundTrip.Rows[i].Clip = original.Rows[i].Clip;
                }
                roundTrip.Apply(script, value => script = value, _ => { });
                Check(script == original.SourceText, "序章换行、事件、发卡、选项标记、缩进必须原样保留");
                Debug.Log($"[SonnyDialogueCheck] PASS · {copy.Rows.Count} 条，其中配音栏 {copy.Rows.Count(row => row.Spoken)} 条，" +
                    $"序章玩家选项 {replies} 条。录音匹配、字幕时长、所有字段回读和脚本还原通过。" +
                    $"电子语音验证了 {(disabled ? "静音副本合成波形" : "音频缓冲区")} {pcm.Length} 个样本。");
            }
            finally
            {
                Object.DestroyImmediate(node);
                if (temporary) Object.DestroyImmediate(temporary);
                Object.DestroyImmediate(voices);
                Object.DestroyImmediate(bosses);
                Object.DestroyImmediate(extra);
            }
        }
    }
}
