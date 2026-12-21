using System.Collections;
using UnityEngine;

namespace DarkWoods
{
    // 门与升降台共用滑轨声。滑轨连续播放，解锁与到位仅在动作边沿各触发一次。
    internal sealed class RailAudio
    {
        AudioSource rail, latch;
        AudioClip start, stop;
        MonoBehaviour host;
        Coroutine fade;
        float level, speed;
        bool moving;

        public void Move(MonoBehaviour owner, AudioSource source, bool run)
        {
            if (!source || !source.clip || moving == run) return;
            if (!rail)
            {
                rail = source;
                host = owner;
                level = source.volume;
                speed = source.pitch;
                rail.volume = 0;
                rail.dopplerLevel = 0;
                rail.priority = 172;
                latch = source.gameObject.AddComponent<AudioSource>();
                latch.playOnAwake = false;
                latch.spatialBlend = source.spatialBlend;
                latch.minDistance = source.minDistance;
                latch.maxDistance = source.maxDistance;
                latch.volume = level;
                latch.priority = 128;
                latch.dopplerLevel = 0;
                start = Resources.Load<AudioClip>("FieldAudio/DoorStart");
                stop = Resources.Load<AudioClip>("FieldAudio/DoorStop");
            }
            moving = run;
            if (fade != null) host.StopCoroutine(fade);
            if (run && !rail.isPlaying)
            {
                rail.pitch = speed * .71f;
                rail.Play();
            }
            var cue = run ? start : stop;
            if (cue) latch.PlayOneShot(cue);
            fade = host.StartCoroutine(Fade(run));
        }

        IEnumerator Fade(bool run)
        {
            // 只给滑轨循环做起转和减速，锁扣单独播放。反向时从此刻音量、速度接续。
            float from = rail.volume, to = run ? level : 0;
            float initialPitch = rail.pitch, targetPitch = run ? speed : .54f * speed;
            float duration = run ? .255f : .134f;
            // 录制帧与墙钟速度可以不同，采集时跟随音频 DSP。正常游玩仍按不缩放的时间运行。
            bool capturing = Time.captureDeltaTime > 0f;
            double startTime = capturing ? AudioSettings.dspTime : Time.unscaledTimeAsDouble;
            while (rail)
            {
                double now = capturing ? AudioSettings.dspTime : Time.unscaledTimeAsDouble;
                float elapsed = (float)(now - startTime);
                if (elapsed < 0 || elapsed >= duration) break;
                rail.pitch = Mathf.SmoothStep(initialPitch, targetPitch, elapsed / duration);
                rail.volume = Mathf.SmoothStep(from, to, elapsed / (run ? .057f : duration));
                yield return null;
            }
            if (rail)
            {
                rail.volume = to;
                if (!run) rail.Stop();
                rail.pitch = speed;
            }
            fade = null;
        }

        public void Halt()
        {
            moving = false;
            if (host && fade != null) host.StopCoroutine(fade);
            fade = null;
            if (latch) latch.Stop();
            if (rail) { rail.Stop(); rail.volume = 0; rail.pitch = speed; }
        }
    }
}
