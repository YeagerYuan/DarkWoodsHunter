using UnityEngine;

namespace DarkWoods
{
    public partial class Hunter
    {
        static AudioClip FieldClip(string key)
        {
            if (fieldClipCache.TryGetValue(key, out var clip) && clip) return clip;
            clip = Resources.Load<AudioClip>("FieldAudio/" + key);
            if (clip) fieldClipCache[key] = clip;
            return clip;
        }

        // SurfaceKind 顺序与 ImpactSurface 一致。鞋跟、鞋尖和衣料已混在一次踩踏里。
        static readonly string[,] footClips =
        {
            { "StepStone1",  "StepStone2",  "StepStone3",  "StepStone4"  },
            { "StepMetal1",  "StepMetal2",  "StepMetal3",  "StepMetal4"  },
            { "StepWood1",   "StepWood2",   "StepWood3",   "StepWood4"   },
            { "StepGlass1",  "StepGlass2",  "StepGlass3",  "StepGlass4"  },
            { "StepRubber1", "StepRubber2", "StepRubber3", "StepRubber4" },
            { "StepSoil1",   "StepSoil2",   "StepSoil3",   "StepSoil4"   },
        };
        // 局部序列使音色、力度和音调不重复，不改变战斗或掉落的随机数。
        uint footSeed = 0x52E27u;
        int lastFoot = -1;
        int metalStep, leftMetal, rightMetal;
        int lightSteps = 1;
        int lastLeftStep = -1, lastRightStep = -1;
        uint plateSeed = 0x9A1Fu;
        uint FootVariation()
        {
            footSeed = unchecked(footSeed * 1664525u + 1013904223u);
            return footSeed >> 16;
        }
        FootfallClock footfalls;
        // 每个整数表示一次落脚，左右脚合为一个循环。静音时也按实际位移推进。
        internal float GroundStepCycle { get; private set; }

        struct FootfallClock
        {
            float distance, airborne, fallSpeed;
            int previousFrame;
            bool rightFoot;

            internal float Cycle(float stride) => (rightFoot ? 1f : 0f) + distance / stride;

            // 0 无声，1 脚步，2 落地。累积角色实际水平位移，避免顶墙、静止和滑铲时原地踏步。
            internal int Advance(int frame, float dt, bool grounded, float down, float metres,
                float stride, bool suppress, out float strength)
            {
                strength = 0;
                if (previousFrame + 1 != frame || dt <= 0) distance = airborne = fallSpeed = 0;
                previousFrame = frame;
                if (dt <= 0) return 0;
                if (!grounded)
                {
                    airborne += dt;
                    fallSpeed = Mathf.Max(fallSpeed, down);
                    distance = 0;
                    return 0;
                }
                bool landed = airborne >= .11f && Mathf.Max(fallSpeed, down) >= 2.7f;
                if (landed) strength = Mathf.InverseLerp(2.7f, 10f, Mathf.Max(fallSpeed, down));
                airborne = fallSpeed = 0;
                if (landed || suppress || metres <= .14f * dt || metres > 12f * dt + .12f)
                {
                    distance = 0;
                    return landed ? 2 : 0;
                }
                if (distance == 0) distance = stride * .46f;
                distance += metres;
                if (distance < stride) return 0;
                distance = Mathf.Max(.001f, distance % stride);
                rightFoot = !rightFoot;
                return 1;
            }
        }

        void MovementAudio(Vector3 delta, bool grounded, bool moving, bool sprint, bool duck, bool suppress)
        {
            float stride = duck ? .97f : sprint ? 1.80f : 1.39f;
            float travelled = new Vector2(delta.x, delta.z).magnitude;
            int action = footfalls.Advance(Time.frameCount, Time.deltaTime, grounded, -vertical, travelled,
                stride, !moving || suppress, out float weight);
            GroundStepCycle = footfalls.Cycle(stride);
            if (action == 2) LandAudio(weight);
            else if (action == 1) FootAudio(duck ? .24f : sprint ? .66f : .48f, duck ? .95f : sprint ? 1.05f : 1);
        }

        void LandAudio(float weight)
        {
            float level = Mathf.Lerp(.36f, .94f, weight);
            float pitchScale = Mathf.Lerp(1.09f, .91f, weight);
            float heavy = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.35f, .83f, weight));
            if (heavy < 1) FieldSound("LandSoft", level * (1 - heavy), pitchScale);
            if (heavy > 0) FieldSound("Land", level * heavy, pitchScale);
            FootAudio(Mathf.Lerp(.23f, .41f, weight), .92f);
        }

        SurfaceKind Underfoot()
        {
            return Physics.Raycast(transform.position + Vector3.up * .18f, Vector3.down,
                out var hit, .62f, -1, QueryTriggerInteraction.Ignore)
                ? ImpactSurface.Resolve(hit) : SurfaceKind.混凝土;
        }

        static readonly string[] slideClips =
            { "Slide", "SlideMetal", "SlideWood", "SlideGlass", "SlideRubber", "SlideSoil" };

        void SlideAudio()
        {
            int surface = Mathf.Clamp((int)Underfoot(), 0, slideClips.Length - 1);
            FieldSound(slideClips[surface], .75f);
        }

        void FootAudio(float level, float pitchScale)
        {
            var surface = Underfoot();
            // 奔跑时金属接触更密，降低其增益而不改动落地力度。
            bool runningOnMetal = surface == SurfaceKind.金属 && level > .55f;
            if (runningOnMetal) level *= .83f;
            string quietClip = null;
            int index = (int)(FootVariation() % 4u);
            if (index == lastFoot) index = (index + 1 + (int)(FootVariation() % 3u)) % 4;
            lastFoot = index;
            if (surface == SurfaceKind.金属)
            {
                // 1、3、5 为左脚，2、4、6 为右脚。奔跑中交替轻踏和刮擦，落地与慢走沿用原有四条。
                bool right = (metalStep & 1) != 0;
                index = (metalStep & 2) == 0 ? (index & 2) | (right ? 1 : 0)
                    : (right ? rightMetal : leftMetal) ^ 2;
                if (right) rightMetal = index;
                else leftMetal = index;
                metalStep = (metalStep + 1) & 3;
                pitchScale *= right ? 1.023f : .982f;
                if (runningOnMetal)
                {
                    plateSeed = unchecked(plateSeed * 1664525u + 1013904223u);
                    // 1、2 带短擦。3、4 为干踏，5、6 为轻踏。同侧连续两次干踏或轻踏时换样。
                    if (lightSteps == 0)
                    {
                        lightSteps = 2 + (int)(((plateSeed >> 16) ^ (plateSeed >> 9)) % 3u);
                        index = right ? 1 : 0;
                    }
                    else
                    {
                        lightSteps--;
                        bool quiet = (plateSeed & 0x08000000u) != 0u;
                        int last = right ? lastRightStep : lastLeftStep;
                        if (last >= 2) quiet = last < 4;
                        var request = right ? rightHeel : leftHeel;
                        index = right ? 3 : 2;
                        if (quiet && request != null && request.isDone &&
                            request.asset is AudioClip clip && clip.loadState == AudioDataLoadState.Loaded)
                            quietClip = right ? "StepMetal6" : "StepMetal5";
                    }
                    if (right) lastRightStep = quietClip == null ? index : 5;
                    else lastLeftStep = quietClip == null ? index : 4;
                }
            }
            float gain = .925f + .126f * (FootVariation() / 65535f);
            float pitchFactor = .958f + .082f * (FootVariation() / 65535f);
            FieldSound(quietClip ?? footClips[Mathf.Clamp((int)surface, 0, footClips.GetLength(0) - 1), index],
                level * gain, pitchScale * pitchFactor);
        }

        struct LaunchVoice
        {
            internal AudioSource audio;
            internal Transform owner;
            internal Shot kind;
            internal float began;
            internal int frame;
            internal AudioLowPassFilter distanceFilter;
        }
        readonly LaunchVoice[] launchVoices = new LaunchVoice[8];
        int launchSequence;

        internal void EnemyLaunch(Transform source, Shot type, Vector3 muzzle)
        {
            if (!Application.isPlaying || !arena || !isActiveAndEnabled || Time.timeScale <= 0) return;
            string key = type switch
            {
                Shot.直线 => "EnemyStraight",
                Shot.空中追踪 => "EnemySeek",
                Shot.机械鼠 => "EnemyRat",
                _ => null
            };
            const float radius = 68f;
            float metres = Vector3.Distance(muzzle, transform.position);
            if (key == null || metres >= radius) return;
            bool closeRat = type == Shot.机械鼠 && metres <= 36f;
            int slot = -1, overlapping = 0, replace = -1;
            float farthest = -1f;
            for (int i = 0; i < launchVoices.Length; i++)
            {
                var voice = launchVoices[i];
                if (voice.audio && Time.time - voice.began < .056f)
                {
                    // 同一枪口同种弹的扇形连发只响一次，多个方向同时开火时留出混音余量。
                    if (voice.owner == source && voice.kind == type) return;
                    overlapping++;
                    // 近处机械鼠若在同一帧最后发射，允许替换最远的普通发弹声。
                    // 不截断上一帧的声音，也不增加同时播放数。
                    if (closeRat && voice.frame == Time.frameCount && voice.kind != Shot.机械鼠)
                    {
                        float range = (voice.audio.transform.position - transform.position).sqrMagnitude;
                        if (range > farthest) { farthest = range; replace = i; }
                    }
                }
                else if (slot == -1 && (!voice.audio || !voice.audio.isPlaying)) slot = i;
            }
            if ((slot < 0 || overlapping >= 3) && replace >= 0)
            {
                slot = replace;
                overlapping--;
            }
            if (slot < 0 || overlapping >= 3) return;
            var clip = FieldClip(key);
            if (!clip) return;
            ref var channel = ref launchVoices[slot];
            if (!channel.audio)
            {
                var go = new GameObject("敌方发射声源");
                go.transform.SetParent(arena.transform, false);
                channel.audio = go.AddComponent<AudioSource>();
                channel.audio.playOnAwake = false;
                channel.audio.spatialBlend = 1;
                channel.audio.dopplerLevel = 0;
                channel.audio.rolloffMode = AudioRolloffMode.Linear;
                channel.audio.minDistance = 6f;
                channel.audio.maxDistance = radius;
            }
            if (channel.audio.isPlaying) channel.audio.Stop();
            // 短音效按出膛时的距离调高频，方位与实时响度继续由 Unity 空间声计算。
            // 滤波器跟随池中声源复用，近处保留原始瞬态。
            if (metres > 12f)
            {
                if (!channel.distanceFilter)
                {
                    channel.distanceFilter = channel.audio.gameObject.AddComponent<AudioLowPassFilter>();
                    channel.distanceFilter.lowpassResonanceQ = 1f;
                }
                float depth = Mathf.InverseLerp(12f, 62f, metres);
                channel.distanceFilter.enabled = true;
                channel.distanceFilter.cutoffFrequency = 17600f / (1f + 5.45f * depth * depth);
            }
            else if (channel.distanceFilter) channel.distanceFilter.enabled = false;
            channel.audio.priority = type == Shot.机械鼠 ? 36 : 72;
            if (metres <= 36f) DirectionalWarning(type);
            channel.frame = Time.frameCount;
            channel.owner = source;
            channel.kind = type;
            channel.began = Time.time;
            channel.audio.transform.position = muzzle;
            channel.audio.pitch = .967f + .022f * (launchSequence++ & 3);
            // 同帧混战时给近处机械鼠保留辨识度，单独发射时不改原音量。
            channel.audio.volume = .71f / (1 + overlapping * (closeRat ? .31f : .57f));
            channel.audio.clip = clip;
            channel.audio.Play();
        }
    }
}
