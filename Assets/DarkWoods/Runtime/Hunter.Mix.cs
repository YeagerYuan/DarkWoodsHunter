using UnityEngine;

namespace DarkWoods
{
    public partial class Hunter
    {
        struct Dip
        {
            double begin;
            float from, target, hold, release;

            public float Level(double now)
            {
                float t = (float)(now - begin);
                if (release <= 0 || t >= hold + release) return 1;
                if (t <= 0) return from;
                if (t < .008f) return Mathf.SmoothStep(from, target, t / .008f);
                return Mathf.SmoothStep(target, 1, (t - hold) / release);
            }

            public void Start(double now, float floor, float duration, float recovery, float delay = 0)
            {
                float current = Level(now);
                if (current < floor && now < begin + hold) return;
                begin = now + delay;
                from = current;
                target = floor;
                hold = duration;
                release = recovery;
            }
        }

        // 只压低自己的枪和滑铲，不接触对白、背景音乐、系统音量和游戏时钟。
        Dip muzzleDip, slideDip, ratTailDip;
        AudioSource ratVoice;
        double lastRatBreak = double.NegativeInfinity;
        double lastWarning = double.NegativeInfinity;
        int rifleCycle;
        ResourceRequest rifleB, rifleC, warningShort, warningRise, leftHeel, rightHeel;
        AudioClip knownRifle, knownWarning;
        bool stockRifle, stockWarning;

        void Start()
        {
            // 预取六条短采样。射击中只读已完成的请求，不等待加载。
            rifleB = Resources.LoadAsync<AudioClip>("FieldAudio/RifleCycleB");
            rifleC = Resources.LoadAsync<AudioClip>("FieldAudio/RifleCycleC");
            warningShort = Resources.LoadAsync<AudioClip>("FieldAudio/PillarAlarmShort");
            warningRise = Resources.LoadAsync<AudioClip>("FieldAudio/PillarAlarmRise");
            leftHeel = Resources.LoadAsync<AudioClip>("FieldAudio/StepMetal5");
            rightHeel = Resources.LoadAsync<AudioClip>("FieldAudio/StepMetal6");
        }

        internal AudioClip CombatVariant(string key, float pitch, AudioClip original)
        {
            // 仅在原始武器和连续预警上轮换，外部替换与低音单次预警保持原样。
            ResourceRequest next;
            if (key == "S_Rifle")
            {
                if (knownRifle != original)
                {
                    knownRifle = original;
                    stockRifle = original.name == key;
                    rifleCycle = 0;
                }
                if (!stockRifle) return original;
                int cycle = rifleCycle;
                rifleCycle = (rifleCycle + 1) % 3;
                if (cycle == 0) return original;
                next = cycle == 1 ? rifleB : rifleC;
            }
            else if (key == "S_PillarAlarm" && pitch > 1f)
            {
                if (knownWarning != original)
                {
                    knownWarning = original;
                    stockWarning = original.name == key;
                    lastWarning = double.NegativeInfinity;
                }
                if (!stockWarning) return original;
                double now = AudioSettings.dspTime;
                bool repeat = now >= lastWarning && now - lastWarning < .95;
                lastWarning = now;
                next = repeat ? warningRise : warningShort;
            }
            else return original;
            if (next == null || !next.isDone) return original;
            var variant = next.asset as AudioClip;
            return variant && variant.loadState == AudioDataLoadState.Loaded ? variant : original;
        }

        AudioSource feedbackVoice, slideVoice, singleVoice;
        readonly AudioSource[] rapidVoices = new AudioSource[6];
        int rapidCursor;
        AudioSource Voice(ref AudioSource source, int priority)
        {
            if (!source)
            {
                source = gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.priority = priority;
            }
            return source;
        }

        AudioSource WeaponVoice(string key)
        {
            if (key is not ("S_Pistol" or "S_RedAlt" or "S_BluePistol" or "S_BlueAlt" or "S_Rifle" or "S_Suppressed"))
                return weaponAudio;
            var voice = Voice(ref singleVoice, 96);
            voice.volume = muzzleDip.Level(AudioSettings.dspTime);
            return voice;
        }

        AudioSource FieldVoice(string key, float tone)
        {
            double now = AudioSettings.dspTime;
            switch (key)
            {
                case "Head":
                    muzzleDip.Start(now, .60f, .100f, .073f, .012f);
                    return Voice(ref feedbackVoice, 32);
                case "Body":
                    muzzleDip.Start(now, .49f, .124f, .078f, .014f);
                    return Voice(ref feedbackVoice, 32);
                case "Slide":
                case "SlideMetal":
                case "SlideGlass":
                case "SlideWood":
                case "SlideSoil":
                case "SlideRubber":
                    var slide = Voice(ref slideVoice, 160);
                    slide.volume = slideDip.Level(now);
                    return slide;
                case "ScorpionRed":
                case "ScorpionBlue":
                case "Marksman":
                    var src = Voice(ref rapidVoices[rapidCursor], 96);
                    rapidCursor = (rapidCursor + 1) % rapidVoices.Length;
                    src.volume = muzzleDip.Level(now);
                    return src;
                default:
                    return NextSfxSource(tone);
            }
        }

        // Keep vehicle ignition and other resonance cues free of block impacts.
        float previousParry = -1f;
        void ShieldParryAudio()
        {
            Sound("S_ShieldResonance");
            float now = Time.unscaledTime;
            if (now - previousParry < .045f) return;
            previousParry = now;
            FieldSound("ShieldBlock", .70f);
        }

        internal void RatDestroyed(int color)
        {
            lastRatBreak = AudioSettings.dspTime;
            muzzleDip.Start(lastRatBreak, .1425f, .206f, .108f, .004f);
            ratTailDip = default;
            var voice = Voice(ref ratVoice, 32);
            voice.volume = 1f;
            arena.library.Sound(color == 0 ? "S_RatRed" : "S_RatBlue", voice);
        }

        void DirectionalWarning(Shot shot)
        {
            double now = AudioSettings.dspTime;
            switch (shot)
            {
                case Shot.机械鼠:
                    slideDip.Start(now, .105f, .285f, .112f, -.008f);
                    if (slideVoice) slideVoice.volume = slideDip.Level(now);
                    break;
                case Shot.空中追踪:
                    slideDip.Start(now, .51f, .120f, .084f);
                    // 仅追踪弹叠在击毁尾音上时让位，身体和核心命中仍走独立声源。
                    if (ratVoice && ratVoice.isPlaying && now - lastRatBreak > .058 && now - lastRatBreak < .36)
                    {
                        ratTailDip.Start(now, .496f, .083f, .068f, -.008f);
                        ratVoice.volume = ratTailDip.Level(now);
                    }
                    break;
                case Shot.直线:     slideDip.Start(now, .58f, .095f, .084f); break;
            }
        }

        void LateUpdate()
        {
            double now = AudioSettings.dspTime;
            float gun = muzzleDip.Level(now);
            if (singleVoice && singleVoice.volume != gun) singleVoice.volume = gun;
            foreach (var src in rapidVoices)
                if (src && src.volume != gun) src.volume = gun;
            if (ratVoice)
            {
                float tail = ratTailDip.Level(now);
                if (ratVoice.volume != tail) ratVoice.volume = tail;
            }
            float slide = slideDip.Level(now);
            if (slideVoice && slideVoice.volume != slide) slideVoice.volume = slide;
        }
    }
}
