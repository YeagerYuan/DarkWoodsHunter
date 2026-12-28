using System;
using UnityEngine;
using UnityEngine.Video;
using Object = UnityEngine.Object;

namespace DarkWoods
{
    // 每个片段独立准备、计时和重试。回调只标记结果，切片和销毁统一在 HUD 帧内进行。
    internal sealed class SonnyFilm : IDisposable
    {
        static readonly string[] Ammo = { "PackReload", "PickupReload" };
        static readonly string[] Shield = { "ShieldSwitch" };
        readonly GameObject owner;
        readonly string[] sequence;
        VideoPlayer player;
        int index;
        long lastFrame;
        float idle;
        bool started, ended;
        string error;

        internal bool Failed => error != null;
        internal Texture Picture => !Failed && started && lastFrame >= 0 && player ? player.texture : null;
        internal float Progress => index >= sequence.Length ? 1 : (index + (player && player.frameCount > 0 ?
            Mathf.Clamp01((lastFrame + 1f) / player.frameCount) : 0)) / sequence.Length;

        internal SonnyFilm(GameObject owner, bool ammo)
        {
            this.owner = owner;
            sequence = ammo ? Ammo : Shield;
            Prepare();
        }

        void Prepare()
        {
            ReleasePlayer();
            error = null;
            started = ended = false;
            idle = 0;
            lastFrame = -1;
            try
            {
                var clip = Resources.Load<VideoClip>("SonnyFilms/" + sequence[index]);
                if (!clip) { Fail("未找到视频资源"); return; }
                player = owner.AddComponent<VideoPlayer>();
                player.playOnAwake = false;
                player.isLooping = false;
                player.renderMode = VideoRenderMode.APIOnly;
                player.audioOutputMode = VideoAudioOutputMode.None;
                player.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
                player.waitForFirstFrame = true;
                player.errorReceived += OnError;
                player.loopPointReached += OnEnd;
                player.clip = clip;
                player.Prepare();
            }
            catch (Exception e) { Fail(e.Message); }
        }

        void OnError(VideoPlayer source, string reason) { if (source == player) Fail(reason); }
        void OnEnd(VideoPlayer source) { if (source == player) ended = true; }

        void Fail(string reason)
        {
            if (Failed) return;
            Debug.LogWarning($"Sonny 教学片段 {sequence[index]} 无法播放，允许重试或跳过。{reason}");
            error = reason ?? "";
            idle = 0;
        }

        internal void Suspend()
        {
            if (player && player.isPlaying) player.Pause();
        }

        internal bool Tick(bool retry)
        {
            idle += Time.unscaledDeltaTime;
            if (Failed)
            {
                if (retry) { Prepare(); return false; }
                if (idle < 6) return false;
            }
            else if (!ended)
            {
                try
                {
                    if (player && player.isPrepared)
                    {
                        if (!started || player.isPaused)
                        {
                            // 有些后端只在完成 Prepare 后才允许修改跳帧策略。
                            if (player.canSetSkipOnDrop) player.skipOnDrop = false;
                            player.Play();
                            started = true;
                        }
                        if (player.texture && player.frame > lastFrame)
                        {
                            idle = 0;
                            lastFrame = player.frame;
                        }
                    }
                    if (idle > 8) Fail("等待视频帧超时");
                }
                catch (Exception e) { Fail(e.Message); }
                return false;
            }

            if (++index >= sequence.Length) return true;
            Prepare();
            return false;
        }

        void ReleasePlayer()
        {
            if (!player) return;
            player.loopPointReached -= OnEnd;
            player.errorReceived -= OnError;
            player.Stop();
            Object.Destroy(player);
            player = null;
        }

        public void Dispose() => ReleasePlayer();
    }
}
