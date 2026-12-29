using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace DarkWoods.EditorTools
{
    // 窗口中的改动是草稿。只有保存时才更新原始资源，逐条检查其他工具的并发修改。
    [Serializable]
    internal sealed class SonnyDialogueBook
    {
        public enum Group { 全部, 修普诺斯港, 巨构序章, 巴贝奇, 利维坦, 赫尔墨斯, 复活, 尼克斯终局 }

        [Serializable]
        internal sealed class Row
        {
            public Group Area;
            public string Title, Path, Text, Original;
            public AudioClip Clip, OriginalClip;
            public ScriptableObject Owner;
            public bool Spoken;
            public int ScriptIndex = -1;
            public bool Changed => Text != Original || Clip != OriginalClip;
            public string Error()
            {
                if (ScriptIndex >= 0)
                {
                    string word = Text.Trim();
                    if (word.Contains("\n") || word.Contains("\r")) return "序章每行对应一个步骤，请用 <beat> 分页。";
                    if (Spoken && (word.StartsWith("@") || word.StartsWith("+") || SonnyLine.IsAnswer(word)))
                        return "序章对白不能以事件、发卡或选项标记开头。";
                }
                if (string.IsNullOrWhiteSpace(new SonnyLine(Text).Plain) &&
                    (ScriptIndex >= 0 || !Spoken || Area == Group.尼克斯终局))
                    return "这条内容不能为空。";
                return null;
            }

            public void Reset() { Text = Original; Clip = OriginalClip; }
        }

        public List<Row> Rows = new();
        public SonnyVoiceBank Voices;
        public SonnyDialogue Extra;
        public string SourcePath, SourceText;

        public static SonnyDialogueBook Load()
        {
            var chapter = Resources.Load<SonnyChapter>("Sonny");
            var path = AssetDatabase.GetAssetPath(chapter.对话);
            var book = Capture(SonnyVoiceBank.Load(), BossSpeech.Load(), SonnyDialogue.Load(), File.ReadAllText(path));
            book.SourcePath = path;
            return book;
        }

        internal static SonnyDialogueBook Capture(SonnyVoiceBank bank, BossSpeech bosses, SonnyDialogue dialog, string script)
        {
            var book = new SonnyDialogueBook { Voices = bank, Extra = dialog, SourceText = script };
            var rows = book.Rows;
            void Add(Group group, string title, ScriptableObject owner, string path, string words, AudioClip clip, bool spoken = true)
            {
                rows.Add(new Row { Area = group, Title = title, Owner = owner, Path = path, Spoken = spoken,
                    Text = words ?? "", Original = words ?? "", Clip = clip, OriginalClip = clip });
            }
            void Line(Group group, string title, string path, BossSpeech.Line item, ScriptableObject owner = null) =>
                Add(group, title, owner ? owner : dialog, path, item.台词, item.录音);
            void Label(Group group, string title, string path, string words) => Add(group, title, dialog, path, words, null, false);

            const Group port = Group.修普诺斯港, prologue = Group.巨构序章, finale = Group.尼克斯终局;
            Add(port, "入港 · 进入修普诺斯港后", bank, "入港台词", bank.入港台词, dialog.入港录音);
            Line(port, "机关开门后", "机关开门", dialog.机关开门);
            Line(port, "首次看见障碍石", "初见障碍石", dialog.初见障碍石);
            Line(port, "原版港区 · 运输船", "旧港运输船", dialog.旧港运输船);

            Line(port, "混合拦截 · 首次弹车提示", "混合拦截", dialog.混合拦截);

            string section = "苏醒";
            int choice = 0;
            var steps = script.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < steps.Length; ++i)
            {
                string text = steps[i].Trim();
                if (text.StartsWith("@")) { section = text.Substring(1); continue; }
                if (text.Length == 0 || text.StartsWith("+")) continue;
                bool answer = SonnyLine.IsAnswer(text);
                choice = answer ? choice % 3 + 1 : 0;
                string title = $"{i+1:000} · {section}" + (answer ? $" · 玩家选项 {choice}" : "");
                Add(prologue, title, dialog, "", answer ? SonnyLine.Answer(text) : text,
                    answer ? null : dialog.TutorialClip(i, text), !answer);
                rows[rows.Count-1].ScriptIndex = i;
            }
            Line(prologue, "机房 · 追踪弹受击", "追踪弹受击", dialog.追踪弹受击);
            Label(prologue, "登机 · 完成提示", "登机提示", dialog.登机提示);
            Label(prologue, "登机 · 玩家选项 1", "飞往港区", dialog.飞往港区);
            Label(prologue, "登机 · 玩家选项 2", "重玩序章", dialog.重玩序章);
            Label(prologue, "登机 · 玩家选项 3", "留在停机坪", dialog.留在停机坪);

            void Boss(BossSpeaker id, Group area)
            {
                var set = bosses.For(id);
                for (int i = 0; i < set.各阶段.Length; ++i)
                {
                    string stage = id == BossSpeaker.巴贝奇 && i == 3 ? "第 4 阶段 · 炉顶核心" : $"第 {i+1} 阶段";
                    Line(area, stage, $"{id}.各阶段.Array.data[{i}]", set.各阶段[i], bosses);
                }
                Line(area, "击败后", $"{id}.击败", set.击败, bosses);
            }
            Boss(BossSpeaker.巴贝奇, Group.巴贝奇);
            Line(Group.巴贝奇, "首次释放逻辑强力场", "逻辑强力场", bosses.逻辑强力场, bosses);
            Boss(BossSpeaker.利维坦, Group.利维坦);
            Boss(BossSpeaker.交通中枢, Group.赫尔墨斯);
            Line(Group.赫尔墨斯, "交通中枢 · 首次遭轰炸", "首次轰炸", dialog.首次轰炸);
            Line(Group.复活, "生物分子打印机 · 出舱", "出舱", bosses.出舱, bosses);

            for (int i = 0; i < dialog.终局提议.Length; ++i)
                Line(finale, $"击败尼克斯 · 第 {i+1} 句", $"终局提议.Array.data[{i}]", dialog.终局提议[i]);
            Label(finale, "玩家选项 1 · 毁灭", "毁灭选项", dialog.毁灭选项);
            Label(finale, "玩家选项 2 · 拒绝", "拒绝选项", dialog.拒绝选项);
            for (int i = 0; i < dialog.拒绝回应.Length; ++i)
                Line(finale, $"拒绝毁灭 · 第 {i+1} 句", $"拒绝回应.Array.data[{i}]", dialog.拒绝回应[i]);
            return book;
        }

        public void Save()
        {
            string current = File.ReadAllText(SourcePath);
            Apply(current, text =>
            {
                // 保留原换行、空行、缩进、UTF-8 签名和所有指令。只替换被修改的台词或选项正文。
                var bytes = File.ReadAllBytes(SourcePath);
                bool bom = bytes.Length >= 3 && bytes[0] == 0xef && bytes[1] == 0xbb && bytes[2] == 0xbf;
                File.WriteAllText(SourcePath, text, new UTF8Encoding(bom));
                AssetDatabase.ImportAsset(SourcePath);
            }, AssetDatabase.SaveAssetIfDirty);
        }

        internal void Apply(string current, Action<string> writeScript, Action<ScriptableObject> save)
        {
            var changes = Rows.Where(item => item.Changed).ToList();
            var objects = new Dictionary<ScriptableObject, SerializedObject>();
            SerializedObject Edit(ScriptableObject owner)
            {
                if (!objects.TryGetValue(owner, out var obj)) objects.Add(owner, obj = new SerializedObject(owner));
                return obj;
            }
            void Conflict(Row item) => throw new InvalidOperationException($"{item.Area} · {item.Title} 已在别处修改。请先备份草稿并重新载入。");
            var lines = new Dictionary<int, Row>();
            var recordings = Extra.序章录音.ToList();
            bool recordingsChanged = false;
            foreach (var item in changes)
            {
                string problem = item.Error();
                if (problem != null) throw new InvalidOperationException($"{item.Area} · {item.Title}　{problem}");
                if (item.ScriptIndex >= 0)
                {
                    int i = item.ScriptIndex;
                    if (current != SourceText || (item.Spoken && Extra.TutorialClip(i, item.Original) != item.OriginalClip))
                        Conflict(item);
                    if (item.Text != item.Original) lines[i] = item;
                    if (item.Spoken && (item.Clip || item.OriginalClip))
                    {
                        recordings.RemoveAll(entry => entry.脚本行 == i);
                        if (item.Clip) recordings.Add(new SonnyDialogue.PrologueTake
                            { 脚本行 = i, 原句 = item.Text.Trim(), 录音 = item.Clip });
                        recordingsChanged = true;
                    }
                    continue;
                }

                var asset = Edit(item.Owner);
                bool arrival = item.Owner == Voices;
                var text = asset.FindProperty(!item.Spoken || arrival ? item.Path : item.Path + ".台词");
                if (text == null || text.stringValue != item.Original) Conflict(item);
                text.stringValue = item.Text;
                if (!item.Spoken) continue;
                var audio = arrival ? Edit(Extra).FindProperty("入港录音") : asset.FindProperty(item.Path + ".录音");
                if (audio == null || audio.objectReferenceValue != item.OriginalClip) Conflict(item);
                audio.objectReferenceValue = item.Clip;
            }
            if (lines.Count > 0)
            {
                int i = 0;
                writeScript(Regex.Replace(current, @"[^\r\n]+", match =>
                {
                    if (!lines.TryGetValue(i++, out var row)) return match.Value;
                    string source = match.Value;
                    // 原句是剔除前缀和首尾空白后的正文。保留 ?、A. 等选项标记。
                    int offset = source.TrimEnd().Length - row.Original.Length;
                    return source.Remove(offset, row.Original.Length).Insert(offset, row.Text.Trim());
                }));
            }
            var dirty = new HashSet<ScriptableObject>();
            foreach (var pair in objects)
                if (pair.Value.ApplyModifiedPropertiesWithoutUndo()) dirty.Add(pair.Key);
            if (recordingsChanged)
            {
                Extra.序章录音 = recordings.ToArray();
                dirty.Add(Extra);
            }
            foreach (var asset in dirty)
            {
                EditorUtility.SetDirty(asset);
                save(asset);
            }
        }
    }
}
