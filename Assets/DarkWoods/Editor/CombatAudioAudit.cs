using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace DarkWoods.EditorTools
{
    // 只在显式执行菜单或调用方法时运行。无需打开、切换或保存场景。
    public static class CombatAudioAudit
    {
        const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        static readonly string[] LibraryKeys =
        {
            "S_Pistol", "S_BluePistol", "S_RedAlt", "S_BlueAlt", "S_Rifle", "S_Suppressed",
            "S_Draw", "S_Reload", "S_Empty", "S_KnifeDraw", "S_Swing", "S_SwingBack", "S_Stab",
            "S_Hit", "S_RatRed", "S_RatBlue", "S_FieldOverload", "S_PillarAlarm",
            "S_ShieldResonance", "S_CoreChime"
        };
        static readonly string[] FieldKeys =
        {
            "Impact", "Head", "Body", "Jump", "Land", "LandSoft", "Slide", "Door", "DoorStart", "DoorStop", "Scrape",
            "ScorpionDraw", "ScorpionRed", "ScorpionBlue", "Marksman",
            "EnemyStraight", "EnemySeek", "EnemyRat",
            "SlideMetal", "SlideGlass", "SlideWood", "SlideSoil", "SlideRubber", "ShieldBlock",
            "RifleCycleB", "RifleCycleC", "PillarAlarmShort", "PillarAlarmRise", "StepMetal5", "StepMetal6"
        };
        static void Require(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException("战斗声音检查失败　" + message);
        }

        [MenuItem("黑暗森林/验证/战斗音效与步态")]
        public static void Verify()
        {
            var library = AssetDatabase.LoadAssetAtPath<GameLibrary>("Assets/DarkWoods/Game/游戏资源.asset");
            Require(library && library.声音 != null, "找不到游戏资源声音表");
            var distinct = new HashSet<AudioClip>();
            void Validate(string key, AudioClip clip)
            {
                Require(clip && clip.name == key, key + " 引用丢失或名称错误");
                Require(distinct.Add(clip), key + " 与其他声音共用同一资源");
                Require(clip.channels == 1 && clip.frequency == 44100 && clip.samples >= 3000 && clip.length < 2,
                    key + " 声道、采样率或时长异常");
                if (clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
                Require(clip.loadState == AudioDataLoadState.Loaded, key + " 未加载完成");
                var samples = new float[clip.samples];
                Require(clip.GetData(samples, 0), key + " 无法解码");
                float peak = 0;
                foreach (float value in samples)
                {
                    Require(!float.IsNaN(value) && !float.IsInfinity(value), key);
                    peak = Mathf.Max(peak, Mathf.Abs(value));
                }
                Require(peak > .03f && peak < .99f, key + " 静音或削波");
            }

            foreach (var key in LibraryKeys)
            {
                var entry = library.声音.Single(s => s.name == key);
                Validate(key, entry.clip);
            }
            void Field(string key) => Validate(key, Resources.Load<AudioClip>("FieldAudio/" + key));
            foreach (var key in FieldKeys) Field(key);
            foreach (var surface in new[] { "Stone", "Metal", "Wood", "Glass", "Rubber", "Soil" })
            {
                Field("Cut" + surface);
                for (int i = 1; i <= 4; i++) Field("Step" + surface + i);
            }
            ValidateStride();
            ValidateDips();
            Debug.Log($"[CombatAudioAudit] PASS　{distinct.Count} 条声音成功加载和解码，步行、奔跑、悬空、落地、顶墙、滑铲与暂停检查通过。");
        }

        static void ValidateDips()
        {
            var type = typeof(Hunter).GetNestedType("Dip", BindingFlags.NonPublic);
            var dip = Activator.CreateInstance(type);
            var read = type.GetMethod("Level");
            float At(double when) => (float)read.Invoke(dip, new object[] { when });
            Require(At(0) == 1, "未触发时已有衰减");
            type.GetMethod("Start").Invoke(dip, new object[] { 1d, .1425f, .206f, .108f, .004f });
            Require(At(1.002) == 1 && At(1.080) < .15f && At(1.360) == 1, "击落音的延迟、让位或恢复异常");
        }

        static void ValidateStride()
        {
            // 直接驱动生产用计步逻辑。测试对象不创建玩家，不读写存档。
            Type type = typeof(Hunter).GetNestedType("FootfallClock", BindingFlags.NonPublic);
            object state = Activator.CreateInstance(type);
            var advance = type.GetMethod("Advance", Hidden);
            int frame = 0;
            int Step(float speed, bool ground = true, float fall = 0, bool suppress = false,
                float dt = .02f, float stride = 1.39f)
            {
                object[] args = { ++frame, dt, ground, fall, speed * dt, stride, suppress, 0f };
                return (int)advance.Invoke(state, args);
            }
            int walk = 0, sprint = 0;
            for (int i = 0; i < 100; ++i) walk += Step(3.3f);
            Require(walk == 5, "两秒步行的步数 " + walk);
            for (int i = 0; i < 50; ++i) Require(Step(0) == 0, "顶墙原地移动触发脚步");
            for (int i = 0; i < 100; ++i) sprint += Step(6.5f, stride: 1.80f);
            Require(sprint == 7, "两秒奔跑的步数 " + sprint);
            for (int i = 0; i < 20; ++i) Require(Step(6, false, 6) == 0, "悬空触发脚步");
            Require(Step(3.3f) == 2 && Step(0) == 0, "落地次数异常");
            for (int i = 0; i < 50; ++i) Require(Step(8, suppress: true) == 0, "滑铲触发脚步");
            Require(Step(6, dt: 0) == 0 && Step(40) == 0, "暂停或瞬移触发脚步");
            Step(4, false, 5);
            Require(Step(0) == 0, "单帧离地重复触发落地");
            for (int i = 0; i < 12; ++i) Step(4, false, 5);
            frame += 10;
            Require(Step(0) == 0, "恢复操作时播放过期脚步");
        }

        [MenuItem("黑暗森林/验证/运行中试听敌方发弹")]
        public static void VerifyLaunchInPlayMode()
        {
            var h = Hunter.Current;
            Require(Application.isPlaying && h && h.arena && Time.timeScale > 0, "请在运行中进入可操作的关卡");
            var emit = typeof(Hunter).GetMethod("EnemyLaunch", Hidden);
            var position = h.transform.position + h.transform.right * 3 + Vector3.up;
            foreach (var kind in new[] { Shot.直线, Shot.空中追踪, Shot.机械鼠 })
            {
                // 每种连续调用三次，不生成真实弹体。仅保留一条该类型的空间声源。
                for (int i = 0; i < 3; ++i) emit.Invoke(h, new object[] { h.transform, kind, position });
            }
            var sources = h.arena.GetComponentsInChildren<AudioSource>()
                .Where(a => a.name == "敌方发射声源" && (a.transform.position - position).sqrMagnitude < .001f)
                .ToArray();
            foreach (var key in new[] { "EnemyStraight", "EnemySeek", "EnemyRat" })
                Require(sources.Count(a => a.clip && a.clip.name == key && a.spatialBlend == 1 && a.isPlaying) == 1,
                    key + " 发弹未播放或同枪口多发未合并。请在无敌方开火且音频开启的关卡复测");
            Debug.Log("[CombatAudioAudit] PASS　九次请求合并为三种在播空间声源，未生成伤害。");
        }
    }
}
