using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using DialogueArea = DarkWoods.EditorTools.SonnyDialogueBook.Group;
using Row = DarkWoods.EditorTools.SonnyDialogueBook.Row;

namespace DarkWoods.EditorTools
{
    public sealed class SonnyDialogueWindow : EditorWindow
    {
        [SerializeField] SonnyDialogueBook book;
        GUIStyle textArea;
        [SerializeField] DialogueArea area;
        [SerializeField] string query = "";
        [SerializeField] int selected;
        [SerializeField] Vector2 list, detail;
        SonnyVoiceEditor preview;
        string failure;

        [MenuItem("工具/Sonny/全部台词与录音", false, 1)]
        public static void Open()
        {
            var window = GetWindow<SonnyDialogueWindow>("Sonny 台词与录音");
            window.minSize = new Vector2(760, 460);
            window.Show();
        }

        void OnEnable()
        {
            saveChangesMessage = "是否保存修改过的 Sonny 台词、选项和录音？";
            if (book == null || !book.Rows.Any(row => row.Changed)) Reload();
            else hasUnsavedChanges = true;
        }

        void OnFocus()
        {
            if (!hasUnsavedChanges && book != null) Reload();
        }

        void OnDisable()
        {
            if (preview) DestroyImmediate(preview);
        }

        void Reload()
        {
            try
            {
                book = SonnyDialogueBook.Load();
                failure = null;
                hasUnsavedChanges = false;
            }
            catch (Exception error) { failure = "无法载入 Sonny 台词。" + error.Message; }
        }

        public override void SaveChanges()
        {
            if (hasUnsavedChanges)
            {
                try { book.Save(); }
                catch (Exception error)
                {
                    failure = error.Message;
                    ShowNotification(new GUIContent("未保存，请检查提示"));
                    return;
                }
                ShowNotification(new GUIContent("已保存台词与录音"));
            }
            base.SaveChanges();
            Reload();
        }

        public override void DiscardChanges()
        {
            base.DiscardChanges();
            Reload();
        }

        void Toolbar()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                EditorGUI.BeginChangeCheck();
                area = (DialogueArea)EditorGUILayout.EnumPopup(area, EditorStyles.toolbarPopup, GUILayout.Width(116));
                GUILayout.Label("查找", GUILayout.Width(32));
                query = EditorGUILayout.TextField(query, EditorStyles.toolbarSearchField);
                if (GUILayout.Button("清除", EditorStyles.toolbarButton, GUILayout.Width(45))) { query = ""; area = DialogueArea.全部; GUI.changed = true; }
                if (EditorGUI.EndChangeCheck()) { selected = -1; list = detail = default; }
                if (GUILayout.Button("声音试听与选择", EditorStyles.toolbarButton, GUILayout.Width(110)))
                {
                    Selection.activeObject = book.Voices;
                    EditorGUIUtility.PingObject(book.Voices);
                }
                if (GUILayout.Button("重新载入", EditorStyles.toolbarButton, GUILayout.Width(78)) &&
                    (!hasUnsavedChanges || EditorUtility.DisplayDialog("重新载入", "放弃本窗口中尚未保存的修改？", "放弃并载入", "取消")))
                {
                    GUI.FocusControl(null);
                    DiscardChanges();
                }
                using (new EditorGUI.DisabledScope(!hasUnsavedChanges))
                    if (GUILayout.Button("保存全部", EditorStyles.toolbarButton, GUILayout.Width(86)))
                    {
                        GUI.FocusControl(null);
                        SaveChanges();
                    }
            }
        }

        bool Match(Row row)
        {
            if (area != DialogueArea.全部 && area != row.Area) return false;
            if (string.IsNullOrWhiteSpace(query)) return true;
            var key = query.Trim();
            string hint = row.Area == DialogueArea.赫尔墨斯 ? "交通中枢" : row.Area == DialogueArea.巨构序章 ? "巨构新手关 教学" : "";
            return $"{row.Area} {hint} {row.Title} {row.Original} {row.Text}".IndexOf(key, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        void OnGUI()
        {
            if (book == null || !book.Voices || !book.Extra)
            {
                EditorGUILayout.HelpBox(failure ?? "请检查 Resources 中的 Sonny 资源。", MessageType.Error);
                if (GUILayout.Button("重试")) Reload();
                return;
            }
            Toolbar();
            if (failure != null) EditorGUILayout.HelpBox(failure, MessageType.Error);
            using var split = new EditorGUILayout.HorizontalScope();
            using (new EditorGUILayout.VerticalScope(GUILayout.Width(Mathf.Clamp(position.width * .37f, 310, 440))))
            {
                using var scroll = new EditorGUILayout.ScrollViewScope(list);
                list = scroll.scrollPosition;
                var style = new GUIStyle(EditorStyles.miniLabel) { clipping = TextClipping.Clip, wordWrap = false };
                int first = -1;
                DialogueArea group = DialogueArea.全部;
                for (int i = 0; i < book.Rows.Count; ++i)
                {
                    var item = book.Rows[i];
                    if (!Match(item)) continue;
                    if (first < 0) first = i;
                    if (item.Area != group)
                    {
                        group = item.Area;
                        EditorGUILayout.LabelField(group.ToString(), EditorStyles.boldLabel);
                    }
                    var rect = EditorGUILayout.GetControlRect(false, 40);
                    if (selected == i) EditorGUI.DrawRect(rect, new Color(.16f,.47f,.83f,.36f));
                    if (GUI.Button(rect, GUIContent.none, GUIStyle.none))
                    {
                        if (preview) preview.Stop();
                        GUI.FocusControl(null);
                        selected = i;
                        detail = default;
                    }
                    rect.xMin += 8;
                    rect.height = 18;
                    GUI.Label(rect, (item.Changed ? "● " : "") + item.Title, EditorStyles.label);
                    rect.y += 17;
                    GUI.Label(rect, item.Text.Length == 0 ? "（留空）" : item.Text.Replace('\n',' '), style);
                }
                if (selected < 0 || selected >= book.Rows.Count || !Match(book.Rows[selected])) selected = first;
            }
            using var right = new EditorGUILayout.ScrollViewScope(detail);
            detail = right.scrollPosition;
            if (selected < 0)
            {
                EditorGUILayout.HelpBox("没有匹配的台词。请切换到「全部」或缩短关键词。", MessageType.Info);
                return;
            }
            Draw(book.Rows[selected]);
        }

        void Draw(Row row)
        {
            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField($"{row.Area}　/　{row.Title}", EditorStyles.boldLabel);
            string note = row.Area switch
            {
                DialogueArea.巨构序章 when row.ScriptIndex >= 0 => "只改当前句。选项顺序、发卡与教学事件保持不变。",
                DialogueArea.利维坦 => "修普诺斯港与独立利维坦关共用这句台词。",
                DialogueArea.尼克斯终局 => "第三阶段结束后按顺序播放。选项只改显示文字，分支保持不变。",
                DialogueArea.修普诺斯港 => "港区的首领台词请按首领名称查找。",
                _ => ""
            };
            if (note.Length > 0) EditorGUILayout.HelpBox(note, MessageType.None);
            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField(row.Spoken ? "Sonny 台词" : "界面文字（不配音）");
            EditorGUI.BeginChangeCheck();
            textArea ??= new GUIStyle(EditorStyles.textArea) { wordWrap = true };
            row.Text = EditorGUILayout.TextArea(row.Text, textArea, GUILayout.MinHeight(row.Spoken ? 105 : 60));
            string problem = row.Error();
            if (row.Spoken)
            {
                EditorGUILayout.LabelField("用 **文字** 强调，用 <beat> 分页。", EditorStyles.wordWrappedMiniLabel);
                EditorGUILayout.Space(10);
                EditorGUILayout.LabelField("本句录音（可选）");
                row.Clip = (AudioClip)EditorGUILayout.ObjectField(row.Clip, typeof(AudioClip), false);
                var take = book.Voices.Current;
                var clip = SonnyDialogue.Recording(row.Text, row.Clip, take);
                string source = row.Clip ? "优先使用本句录音" : clip ? "使用音色库的匹配录音" : "使用电子语音合成";
                EditorGUILayout.HelpBox(string.IsNullOrWhiteSpace(row.Text) ? "不播放台词。" :
                    $"{take?.名称 ?? "默认音色"}　·　{source}" + (clip ? $"\n{clip.name}　{clip.length:F1} 秒" : ""), MessageType.None);
                using (new EditorGUILayout.HorizontalScope())
                {
                    using (new EditorGUI.DisabledScope(problem != null || string.IsNullOrWhiteSpace(row.Text)))
                        if (GUILayout.Button("试听这一句"))
                        {
                            if (!preview) preview = (SonnyVoiceEditor)Editor.CreateEditor(book.Voices, typeof(SonnyVoiceEditor));
                            preview.Play(row.Text, row.Clip);
                        }
                    if (GUILayout.Button("停止试听") && preview) preview.Stop();
                }
            }
            EditorGUILayout.Space(8);
            if (problem != null) EditorGUILayout.HelpBox(problem, MessageType.Warning);
            using (new EditorGUI.DisabledScope(!row.Changed))
                if (GUILayout.Button("撤销本句修改")) { GUI.FocusControl(null); row.Reset(); GUI.changed = true; }
            if (EditorGUI.EndChangeCheck())
            {
                failure = null;
                hasUnsavedChanges = book.Rows.Any(item => item.Changed);
            }
            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField($"共 {book.Rows.Count} 条　·　{book.Rows.Count(item => item.Changed)} 条未保存", EditorStyles.miniLabel);
        }
    }
}
