using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Style = DarkWoods.BlastSettings.Style;

namespace DarkWoods.EditorTools
{
    public sealed class BlastWindow : EditorWindow
    {
        [MenuItem("工具/击破反馈/爆炸试听与选择")]
        static void Open() => GetWindow<BlastWindow>("爆炸试听与选择");

        BlastSettings settings;
        PreviewRenderUtility preview;
        readonly MaterialPropertyBlock block = new();
        Style selected;
        double started = -10;
        bool playing, sound;
        static readonly Type Audio = typeof(AudioImporter).Assembly.GetType("UnityEditor.AudioUtil");
        const BindingFlags Flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        void OnEnable()
        {
            minSize = new Vector2(450, 540);
            settings = BlastSettings.Load();
            if (settings) selected = settings.普通怪;
        }

        void StopSound()
        {
            if (sound) Audio?.GetMethod("StopAllPreviewClips", Flags)?.Invoke(null, null);
            sound = false;
        }

        void OnDisable()
        {
            StopSound();
            preview?.Cleanup();
            preview = null;
        }

        void Play(Style style)
        {
            StopSound();
            selected = style;
            started = EditorApplication.timeSinceStartup;
            playing = true;
            var play = Audio?.GetMethod("PlayPreviewClip", Flags, null, new[] {typeof(AudioClip), typeof(int), typeof(bool)}, null);
            if (play == null) ShowNotification(new GUIContent("当前编辑器无法试听音频"));
            else
            {
                play.Invoke(null, new object[] {settings.sounds[(int)selected], 0, false});
                sound = true;
            }
        }

        void DrawPreview(Rect rect)
        {
            if (Event.current.type != EventType.Repaint) return;
            preview ??= new PreviewRenderUtility();
            var camera = preview.camera;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.085f,.115f,.145f);
            camera.transform.position = Vector3.back * 7;
            camera.nearClipPlane = .1f;
            camera.farClipPlane = 24;
            camera.fieldOfView = 52;
            var effect = DeathBlast.Look(selected);
            float t = (float)(EditorApplication.timeSinceStartup - started) / effect.seconds;
            if (t >= 1) playing = false;
            block.SetFloat("_Phase", playing ? t : .23f);
            preview.BeginPreview(rect, GUIStyle.none);
            preview.DrawMesh(DeathBlast.Geometry, Matrix4x4.Scale(Vector3.one * effect.size * settings.尺寸),
                DeathBlast.Surface(settings, selected), 0, block);
            preview.Render(true);
            GUI.DrawTexture(rect, preview.EndPreview(), ScaleMode.StretchToFill, false);
            if (playing) Repaint();
        }

        void Save(Style monster, Style pod, float volume, float size)
        {
            Undo.RecordObject(settings, "选择击破音画");
            settings.普通怪 = monster;
            settings.孵化仓 = pod;
            settings.音量 = volume;
            settings.尺寸 = size;
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssetIfDirty(settings);
        }

        void OnGUI()
        {
            if (!settings) { EditorGUILayout.HelpBox("缺少 DeathBlast 配置。", MessageType.Error); return; }
            GUILayout.Label("当前预览　" + selected, EditorStyles.boldLabel);
            DrawPreview(GUILayoutUtility.GetRect(1, Mathf.Clamp(position.height - 360, 155, 310), GUILayout.ExpandWidth(true)));
            EditorGUILayout.LabelField("试听播放原音，游戏内按音量和距离衰减。选择后自动保存。", EditorStyles.miniLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label("方案", EditorStyles.boldLabel, GUILayout.MinWidth(80));
                GUILayout.Label("音画", GUILayout.Width(74));
                GUILayout.Label("普通怪", GUILayout.Width(87));
                GUILayout.Label("缺模备用仓", GUILayout.Width(87));
            }
            foreach (Style style in Enum.GetValues(typeof(Style)))
            {
                using var row = new EditorGUILayout.HorizontalScope();
                GUILayout.Label($"{(int)style+1:00}　{style}", style == selected ? EditorStyles.boldLabel : EditorStyles.label);
                if (GUILayout.Button("预览", GUILayout.Width(74))) Play(style);
                if (GUILayout.Button(style == settings.普通怪 ? "● 使用中" : "选用", GUILayout.Width(87)))
                    Save(style, settings.孵化仓, settings.音量, settings.尺寸);
                if (GUILayout.Button(style == settings.孵化仓 ? "● 使用中" : "选用", GUILayout.Width(87)))
                    Save(settings.普通怪, style, settings.音量, settings.尺寸);
            }
            EditorGUI.BeginChangeCheck();
            float volume = EditorGUILayout.Slider("游戏内音量", settings.音量, 0, 1);
            float size = EditorGUILayout.Slider("爆炸尺寸", settings.尺寸, .5f, 1.8f);
            if (EditorGUI.EndChangeCheck()) Save(settings.普通怪, settings.孵化仓, volume, size);
        }
    }
}
