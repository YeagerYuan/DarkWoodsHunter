using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DarkWoods
{
    public partial class HunterHUD
    {
        bool ammoFilmShown, shieldFilmShown;

        // 插在脚本步之间。等台词结束（或按 Z 跳句），保留尚未检查的动作条件。
        bool TryStartFilm(string next)
        {
            if (ammoFilmShown && shieldFilmShown) return false;
            bool ammo = !ammoFilmShown && next == "@备弹";
            // 支持在台词编辑器中加样式、插句。整句改写后仍以本段结束指令为后备。
            bool shield = !shieldFilmShown && signals.Done("红盾") &&
                (next == "@通过" || (spokenText?.Contains("危急时刻别忘了切枪") ?? false));
            if (!ammo && !shield) return false;
            if (ShouldDeferModal()) return true;
            if (ammo) ammoFilmShown = true;
            else shieldFilmShown = true;

            EnsureSpeaker();
            Block(.28f);
            Show(overlay, false);
            savedAudioPause = AudioListener.pause;
            AudioListener.pause = true;
            h.BeginSonnyReply();
            h.Lock(false);
            modalCancel = Resume;
            try
            {
                sonny.BeginFilm(ammo);
            }
            catch (Exception error)
            {
                Debug.LogWarning("Sonny 教学投影启动失败，继续当前引导。" + error);
                sonny.EndFilm();
                h.EndSonnyReply();
                AudioListener.pause = savedAudioPause;
                Resume();
            }
            return true;
        }

        void FilmInput()
        {
            if (h.JustClosedDebug) h.Lock(false);
            bool accept = !h.JustClosedDebug && Time.unscaledTime >= acceptAt;
            if (sonny.AdvanceFilm(accept) || (accept && Keyboard.current?.zKey.wasPressedThisFrame == true))
                Resume();
            else HandleModalKeys();
        }

        void OnDisable()
        {
            if (sonny == null || !sonny.Projecting) return;
            if (h && h.tuning) h.tuning = false;
            ReleaseStory();
        }
    }
}
