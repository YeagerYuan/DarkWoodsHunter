using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkWoods
{
    internal sealed partial class FinaleCity
    {
        sealed class Charge
        {
            internal float at, life;
            internal MeshRenderer sprite;
            internal Light light;
            internal readonly MaterialPropertyBlock block = new();
        }

        readonly List<Charge> charges = new();
        readonly List<(float time, AudioSource source)> sounds = new();
        static readonly int Phase = Shader.PropertyToID("_Phase");
        static readonly int Timecode = Shader.PropertyToID("_Timecode");
        Material ash;

        void BuildBlasts()
        {
            var settings = BlastSettings.Load();
            // Keep the scene's existing listener volume. The stage stops every cue
            // on a cut, including the bass tail of the last blast before the vault.
            void Cue(float at, AudioClip clip, float volume, float pitch)
            {
                if (!Application.isPlaying || !clip || volume <= 0) return;
                var source = stage.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0;
                source.volume = volume;
                source.pitch = pitch;
                source.clip = clip;
                sounds.Add((at, source));
            }
            var distant = settings.sounds[(int)BlastSettings.Style.反应堆过载];
            Cue(6.37f, distant, settings.音量 * .16f, .38f);
            Cue(13.46f, distant, settings.音量 * .085f, .29f);
            Cue(6.54f, Resources.Load<AudioClip>("FieldAudio/Door"), .14f, .84f);
            Cue(9.84f, Resources.Load<AudioClip>("FieldAudio/DoorStart"), .31f, 1.28f);
            Cue(10.22f, Resources.Load<AudioClip>("FieldAudio/DoorStop"), .25f, 1.1f);
            Cue(11.09f, Resources.Load<AudioClip>("FieldAudio/SlideMetal"), .1f, .63f);
            var particles = new List<(Vector3 start, Vector4 motion, float at, float seed, float life, int kind)>();
            void Puff(Vector3 pos, Vector3 velocity, float radius, float start, float duration, int kind)
            {
                particles.Add((pos, new Vector4(velocity.x, velocity.y, velocity.z, radius),
                    start, Range(0,1), duration, kind));
            }
            void ChargeAt(float time, Vector3 origin, float size, BlastSettings.Style style, bool report)
            {
                var go = Child("塔身 · 爆破点");
                go.transform.position = origin;
                go.transform.localScale = Vector3.one * size;
                go.AddComponent<MeshFilter>().sharedMesh = DeathBlast.Geometry;
                var sprite = go.AddComponent<MeshRenderer>();
                sprite.sharedMaterial = DeathBlast.Surface(settings, style);
                sprite.shadowCastingMode = ShadowCastingMode.Off;
                sprite.enabled = false;
                var charge = new Charge { at = time, sprite = sprite, life = 1.82f * DeathBlast.Look(style).seconds };
                if (report)
                {
                    charge.light = Point(origin + Vector3.back * 6, new Color(1,.43f,.13f), size * .85f);
                    Cue(time, settings.sounds[(int)style], settings.音量 * .76f, Range(.56f,.81f));
                }
                charges.Add(charge);
                for (int j = 0; j < 13; j++)
                {
                    // Bursts vent from the fracture towards the south face.
                    var plume = new Vector3(Range(-24,24), Range(1,17), Range(-13,4));
                    Puff(origin + plume * .27f, plume, size * Range(.13f,.30f),
                        time + Range(.04f,.66f), Range(7,14), 0);
                }
                for (int j = 0; j < 126; j++)
                {
                    var velocity = new Vector3(Range(-43,43), Range(-19,44), Range(-33,18));
                    bool ember = j % 3 == 0;
                    Puff(origin, velocity, ember ? Range(.12f,.32f) : Range(.24f,1.45f),
                        time + Range(0,.38f), Range(1.7f,4), ember ? 1 : 2);
                }
            }
            ChargeAt(2.08f, new(-16,46,315), 88, BlastSettings.Style.重装殉爆, true);
            ChargeAt(2.23f, new(22,63,316), 69, BlastSettings.Style.燃气爆燃, false);
            ChargeAt(2.45f, new(2,101,315), 96, BlastSettings.Style.反应堆过载, true);
            ChargeAt(2.55f, new(-24,125,320), 75, BlastSettings.Style.熔芯喷发, false);
            ChargeAt(2.79f, new(25,151,317), 65, BlastSettings.Style.余烬翻卷, false);
            ChargeAt(2.98f, new(-7,177,310), 109, BlastSettings.Style.重装殉爆, true);
            ChargeAt(3.14f, new(13,204,316), 87, BlastSettings.Style.熔芯喷发, false);
            ChargeAt(3.58f, new(-33,82,302), 79, BlastSettings.Style.燃气爆燃, false);
            ChargeAt(4.14f, new(15,25,300), 99, BlastSettings.Style.钢壳崩解, true);
            ChargeAt(5.28f, new(-25,11,291), 68, BlastSettings.Style.余烬翻卷, true);
            for (int i = 0; i < 80; i++)
            {
                var dust = new Vector3(Range(-31,31), Range(.6f,8), Range(-22,9));
                Puff(new Vector3(Range(-44,44), 7, Range(289,330)), dust,
                    Range(13,31), Range(3.4f,6.55f), Range(11,21), 0);
            }
            // Slow, continuous columns over the rubble after the fast shock front.
            for (int i = 0; i < 112; i++)
            {
                var wind = new Vector3(Range(-7,9), Range(1,5), Range(-6,2));
                Puff(new Vector3(Range(-29,27), 8, Range(302,339)), wind,
                    Range(14,33), Range(6.7f,19.5f), Range(11,23), 0);
            }
            // Fine soot carried across the intersection at eye level.
            for (int i = 0; i < 880; i++)
                Puff(new(Range(-18,11), Range(4,12), Range(196,229)), new(Range(.9f,1.8f),
                    Range(-1.1f,-.54f), Range(-.9f,.13f)), Range(.006f,.031f), Range(2.5f,6.6f), 12, 3);

            for (int i = 0; i < 220; i++)
                Puff(new(Range(-55,-39), Range(11,19), Range(195,223)), new(Range(.8f,1.5f),
                    Range(-.97f,-.38f), Range(-.9f,.13f)), Range(.012f,.044f), Range(6,10), 12, 3);

            // Sort smoke cards for both southern views of the tower, then submit
            // one static mesh. The material evaluates motion without CPU particle ticks.
            particles.Sort((a,b) => b.start.z.CompareTo(a.start.z));
            int count = particles.Count;
            var verts = new Vector3[count * 4];
            var motion = new List<Vector4>(verts.Length);
            var birth = new List<Vector4>(verts.Length);
            var kind = new Vector2[verts.Length];
            var indices = new int[count * 6];
            for (int j = 0; j < count; j++)
            {
                var item = particles[j];
                int v = j * 4;
                for (int k = 0; k < 4; k++)
                {
                    verts[v + k] = item.start;
                    birth.Add(new(k == 1 || k == 2 ? 1 : -1, k < 2 ? -1 : 1, item.at, item.seed));
                    motion.Add(item.motion);
                    kind[v + k] = new(item.life, item.kind);
                }
                int b = 6 * j;
                indices[b] = indices[b + 3] = v;
                indices[b + 1] = v + 1;
                indices[b + 2] = indices[b + 4] = v + 2;
                indices[b + 5] = v + 3;
            }
            var mesh = Own(new Mesh { name = "港区 · 余烬", vertices = verts, triangles = indices });
            mesh.SetUVs(0, birth);
            mesh.SetUVs(1, motion);
            mesh.uv3 = kind;
            mesh.bounds = new Bounds(new(0, 125, 310), new(460, 410, 410));
            mesh.UploadMeshData(true);
            var noise = Own(new Texture2D(128, 128, TextureFormat.RGBA32, true, true));
            var pixels = new Color32[128 * 128];
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = new Color32((byte)random.Next(256), (byte)random.Next(256), 0, 255);
            noise.SetPixels32(pixels);
            noise.Apply(true, true);
            var cloud = Child(mesh.name);
            cloud.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = cloud.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            ash = Own(new Material(Resources.Load<Shader>("DarkWoodsVFX/FinaleCityAsh")));
            ash.SetTexture("_Noise", noise);
            renderer.sharedMaterial = ash;
        }

        float Blast(float seconds, float last)
        {
            ash.SetFloat(Timecode, seconds);
            foreach (var cue in sounds)
                if (last < cue.time && seconds >= cue.time && seconds - cue.time < .25f) cue.source.Play();
            float kick = 0;
            foreach (var charge in charges)
            {
                float time = seconds - charge.at;
                charge.sprite.enabled = time >= 0 && time < charge.life;
                if (charge.sprite.enabled)
                {
                    charge.block.SetFloat(Phase, time / charge.life);
                    charge.sprite.SetPropertyBlock(charge.block);
                }
                if (!charge.light) continue;
                float power = time >= 0 ? Mathf.Exp(-6 * time) : 0;
                charge.light.intensity = power * 6200;
                charge.light.enabled = power > .002f;
                kick += power;
            }
            return Mathf.Min(1, kick);
        }
    }
}
