using System.Collections;
using UnityEngine;

namespace DarkWoods
{
    public partial class Monster
    {
        public P15Rig P15 { get; private set; }
        public bool P15Final { get; private set; }
        public Transform P15Lift => hoist ? hoist.Deck : null;
        P15Hoist hoist;
        bool holdRotor;
        const float ChimneyHeight = 12.4f;

        bool BindP15()
        {
            P15 = P15Rig.Attach(this);
            if (!P15) return false;
            opening = System.Array.Empty<bool>();
            eyes.AddRange(P15.eyes);
            CloseFurnace();
            if (spawnSettings != null && !spawnSettings.允许攻击) RunAI(PassiveCore());
            else RunAI(Pillar());
            return true;
        }

        void TurnFurnace()
        {
            if (P15Final || holdRotor || Pulsing || SpawnStunned || dummy || health <= 0) return;
            P15.rotor.Rotate(Vector3.up, (9 + 3 * PhaseIndex) * Time.deltaTime, Space.Self);
        }

        void FurnaceShot(Shot kind, int color, float speed, float damage, float turn)
        {
            if (P15Final || health <= 0 || player.health <= 0) return;
            var target = player.transform.position;
            Vector3 muzzle;
            if (kind == Shot.机械鼠)
            {
                // Re-evaluate each shot, never cache an outlet for a whole volley.
                muzzle = P15.Port(target);
                muzzle.y = transform.position.y + .095f;
                target.y = muzzle.y;
            }
            else
            {
                muzzle = transform.position + Vector3.up * (ChimneyHeight + .08f);
                target.y += 1.1f;
                // A white puff rises out of the stack, clears the lip, then homes in.
                if (kind == Shot.空中追踪) target.y = muzzle.y;
            }
            EnemyBolt.Fire(this, kind, color, muzzle, target, Mathf.Max(.1f, speed) * BoltSpeedScale, damage * DamageScale, turn);
        }

        IEnumerator ExposeFurnace(float seconds)
        {
            holdRotor = true;
            threshold = false;
            real = Random.Range(0, eyes.Count);
            cue = "护盖展开 · 绕到亮眼前方";
            for (int i = 0; i < eyes.Count; ++i)
                P15.SetEye(i, true, i == real ? Effects.Polar(polarity) : new Color(.065f, .055f, .035f));
            yield return WaitAI(.40f);
            Vulnerable = true;
            cue = "核心暴露 · 用" + (polarity == 0 ? "红" : "蓝") + "枪瞄准最亮的眼睛";
            float end = AIClock + seconds;
            while (!threshold && AIClock < end) yield return null;
            CloseFurnace();
            cue = "护盖闭合";
            yield return WaitAI(.40f);
            holdRotor = false;
        }

        void CloseFurnace()
        {
            Vulnerable = false;
            real = -1;
            for (int i = 0; i < eyes.Count; ++i) P15.SetEye(i, false, Color.black);
        }

        void ClearFurnaceBolts()
        {
            foreach (var bolt in FindObjectsByType<EnemyBolt>(FindObjectsSortMode.None))
            {
                if (!bolt.OwnedBy(transform)) continue;
                bolt.gameObject.SetActive(false);
                Destroy(bolt.gameObject);
            }
        }

        void EnterFurnaceFinal()
        {
            StopAllCoroutines();
            health = 1;
            P15Final = true;
            threshold = true;
            Pulsing = false;
            CloseFurnace();
            Glow(false, 0);
            ClearFurnaceBolts();
            polarity = 0;
            cue = "炉心失稳 · 前往金色升降台";
            hoist = P15Hoist.Build(this);
            if (!player) return;
            player.pack.Add(Item.红弹, 12, true);
            player.Sound("S_PillarAlarm", .8f);
            player.Notice("登上金色升降台，从高处用红枪击中岩浆");
        }

        bool FinishFurnace(Collider hit, int gun)
        {
            if (gun != 0 || !player || !player.eye || !hit.enabled || !P15.lava ||
                !hit.transform.IsChildOf(P15.lava) || player.eye.transform.position.y <= transform.position.y + ChimneyHeight)
                return false;
            health = 0;
            cue = "炉心引爆";
            player.Notice("炉心引爆 · 叹息之柱已摧毁");
            player.Sound("S_FieldOverload", .55f);
            player.FieldSound("Impact", .94f, .5f);
            foreach (var collider in GetComponentsInChildren<Collider>()) collider.enabled = false;
            StartCoroutine(FurnaceRupture());
            return true;
        }

        // Reuse the foundry's soft smoke and additive materials. All fragments are visual only.
        ParticleSystem Ejecta(Vector3 at, Material material, bool sparks)
        {
            var g = new GameObject(sparks ? "飞溅熔渣" : "爆燃烟柱");
            g.transform.SetParent(transform,false);
            g.transform.position = at;
            var ps = g.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 2;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = sparks ? 400 : 128;
            main.gravityModifier = sparks ? 1.42f : .12f;
            var em = ps.emission;
            em.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, sparks ? 1f : .3f, 1, sparks ? .18f : 1.6f));
            var heat = new Gradient();
            heat.SetKeys(new[] {
                new GradientColorKey(new Color(1,.94f,.57f), 0),
                new GradientColorKey(new Color(1,.33f,.04f), .22f),
                new GradientColorKey(sparks ? new Color(.98f,.13f,.02f) : new Color(.17f,.11f,.09f), .54f),
                new GradientColorKey(new Color(.21f,.21f,.22f), 1)
            }, new[] {new GradientAlphaKey(1,0), new GradientAlphaKey(.92f,.46f), new GradientAlphaKey(0,1)});
            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            fade.color = heat;
            var r = g.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (sparks)
            {
                r.renderMode = ParticleSystemRenderMode.Stretch;
                r.lengthScale = 2f;
                r.velocityScale = .054f;
                var hdr = new MaterialPropertyBlock();
                hdr.SetColor("_Tint", new Color(9,4.25f,1.2f,1));
                hdr.SetFloat("_Soft", 1f);
                r.SetPropertyBlock(hdr);
            }
            ps.Play();
            return ps;
        }

        IEnumerator FurnaceRupture()
        {
            var heat = new Color(1f, .34f, .06f);
            var crown = transform.position + Vector3.up * (ChimneyHeight + .55f);
            var flash = CombatVfx.Lamp(transform, heat, 22f, 0f);
            flash.transform.position = crown;
            var rotor = P15.rotor;
            var origin = rotor.localPosition;
            var stack = P15.GetComponentInChildren<ParticleSystemRenderer>();
            var plume = stack ? Ejecta(crown, stack.sharedMaterial, false) : null;
            var slag = Ejecta(crown, CombatVfx.Beam, true);
            var random = new System.Random(1912);
            float Range(float a,float b) => Mathf.Lerp(a,b,(float)random.NextDouble());
            // The first pressure wave carries blazing cinders and ash just over the rim.
            for (int i = 0; i < 82; i++)
            {
                float a = i * 2.4f;
                Vector3 radial = new(Mathf.Cos(a),0,Mathf.Sin(a));
                bool smoke = i%2==0 && plume;
                var burst = new ParticleSystem.EmitParams {
                    position = crown + radial * Range(.75f,1.1f) - Vector3.up*.27f,
                    velocity = radial * (smoke ? Range(3.5f,6.1f) : Range(6,13))
                        + Vector3.up * (smoke ? Range(.4f,1.8f) : Range(2.5f,6)),
                    startSize = smoke ? Range(.83f,2.1f) : Range(.04f,.072f),
                    startLifetime = smoke ? Range(.65f,1.33f) : Range(.48f,.83f),
                    startColor = smoke ? new Color(.62f,.64f,.66f,.68f) : Color.white,
                    rotation = Range(0,360)
                };
                (smoke ? plume : slag).Emit(burst,1);
            }
            float start = Time.time;
            int bursts = 0;
            while (Time.time - start < 2f)
            {
                float t = (Time.time - start) * .5f;
                float pressure = Mathf.Clamp01(t * 20f) * (1 - t) * (1 - t);
                flash.intensity = pressure * (370f + 80 * Mathf.Cos(t * 50));
                // Meter the bursts by elapsed time, independent of the active frame rate.
                while (bursts < 16 && t * 36 >= bursts)
                {
                    var a = 2.4f * bursts++;
                    Vector3 radial = new(Mathf.Cos(a),0,Mathf.Sin(a));
                    for (int i = 0; i < 22; ++i)
                    {
                        bool fire = i < 4;
                        if (fire && !plume) continue;
                        var dir = Quaternion.Euler(0,Range(-35,35),0) * radial;
                        var particle = new ParticleSystem.EmitParams {
                            position = crown + dir * Range(.02f,1.02f) - Vector3.up * .4f,
                            velocity = dir * (fire ? Range(.4f,2.1f) : Range(1,7))
                                + Vector3.up * (fire ? Range(2.5f,6.5f) : Range(3,11)),
                            startSize = fire ? Range(1.1f,3.3f) : Range(.026f,.087f),
                            startLifetime = Range(.68f,1.15f),
                            startColor = Color.white,
                            rotation = Range(0,360)
                        };
                        (fire ? plume : slag).Emit(particle,1);
                    }
                }
                Vector3 tremor = new(Mathf.Sin(t*121), Mathf.Sin(t*81), Mathf.Cos(t*94));
                rotor.localPosition = origin + tremor * (.1f * pressure) + Vector3.down * (t * t * 2f);
                yield return null;
            }
            Destroy(gameObject);
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        void ResetFurnace()
        {
            ClearFurnaceBolts();
            CloseFurnace();
            P15Final = false;
            holdRotor = false;
            if (hoist) Destroy(hoist.gameObject);
        }
#endif
    }
}
