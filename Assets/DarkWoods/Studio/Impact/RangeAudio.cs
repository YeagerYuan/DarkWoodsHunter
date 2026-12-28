using UnityEngine;
using ImpactResult = DarkWoods.StudioRange.Result;

namespace DarkWoods
{
    // Only CC0 excerpts from the recordings listed in StudioRangeAudio.txt.
    internal sealed class RangeAudio
    {
        static AudioClip Clip(string name) => Resources.Load<AudioClip>("RangeSounds/" + name);
        readonly AudioClip[] plate = { Clip("Plate1"), Clip("Plate2"), Clip("Plate3"), Clip("Plate4") };
        readonly AudioClip[] shell = { Clip("Shell1"), Clip("Shell2"), Clip("Shell3") };
        readonly AudioClip[] skip = { Clip("Skip1"), Clip("Skip2"), Clip("Skip3") };
        readonly AudioClip[] stone = { Clip("Stone1"), Clip("Stone2"), Clip("Stone3") };
        readonly AudioClip ping = Clip("Ping"), lens = Clip("Lens"), shatter = Clip("Shatter"),
            discharge = Clip("Short"), fracture = Clip("Break"), boom = Clip("Boom"),
            floor1 = Clip("Floor1"), floor2 = Clip("Floor2");
        readonly Hunter player;
        readonly AudioSource source;
        // A short gap separates the contact transient from the muzzle attack.
        readonly AudioSource[] contacts = new AudioSource[4];
        int strike, bounce, fall, cursor, miss;

        internal RangeAudio(Hunter hunter)
        {
            player = hunter;
            source = hunter.gameObject.AddComponent<AudioSource>();
            source.priority = 32;
            source.playOnAwake = false;
            for (int i = 0; i < contacts.Length; i++)
            {
                var voice = contacts[i] = hunter.gameObject.AddComponent<AudioSource>();
                voice.priority = 32;
                voice.playOnAwake = false;
            }
        }

        void Contact(AudioClip clip, float volume)
        {
            var voice = contacts[cursor++ % contacts.Length];
            voice.clip = clip;
            voice.volume = volume;
            voice.PlayDelayed(.022f);
        }

        internal void Play(ImpactResult result)
        {
            player.DuckStudioRifle(result);
            if (result == ImpactResult.Deflected)
            {
                Contact(skip[bounce++ % skip.Length], .62f);
                return;
            }
            if (result == ImpactResult.Immune)
            {
                source.PlayOneShot(discharge, .21f);
                return;
            }
            bool core = result == ImpactResult.Lens || result == ImpactResult.Shattered;
            bool broken = result == ImpactResult.Destroyed || result == ImpactResult.Shattered;
            if (!broken)
            {
                // Relatively prime take counts give 12 different attacks without repitching.
                source.PlayOneShot(shell[strike % shell.Length], core ? .23f : .37f);
                Contact(plate[strike++ % plate.Length], core ? .29f : .64f);
            }
            else
            {
                source.PlayOneShot(boom, .46f);
                source.PlayOneShot(fracture, .49f);
            }
            if (!core) return;
            Contact(ping, .65f);
            source.PlayOneShot(broken ? shatter : lens, broken ? .43f : .36f);
        }

        internal void Miss() => Contact(stone[miss++ % stone.Length], .29f);

        internal void Land()
        {
            if (fall++ % 2 == 0) source.PlayOneShot(floor1, .22f);
            else source.PlayOneShot(floor2, .34f);
        }
    }

    public partial class Hunter
    {
        // The standalone Leviathan level has no campaign range. Share its audio
        // per player so pods use the same rotating armour takes in either level.
        RangeAudio combatImpactAudio;
        internal RangeAudio CombatImpactAudio => combatImpactAudio ??= new RangeAudio(this);

        internal void DuckStudioRifle(ImpactResult result)
        {
            bool kill = result == ImpactResult.Destroyed || result == ImpactResult.Shattered;
            muzzleDip.Start(AudioSettings.dspTime, kill ? .31f : .42f, kill ? .17f : .074f, .062f);
        }
    }
}
