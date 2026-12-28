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
        int enteredPhase=-1;
        bool summoning;
        int warnedOnLife=-1;
        FurnaceField field;
        const float ChimneyHeight = 12.4f;
        PortFoundry portFoundry;
        string FurnaceKey => portFoundry ? "DarkWoods.Babbage.P1.Third" : "DarkWoods.Babbage.P15.Third";

        bool TestingFurnace
        {
            get
            {
#if UNITY_EDITOR
                var district=portFoundry?portFoundry.GetComponentInParent<PortDistrict>():null;
                if(!district && arena)district=arena.GetComponent<PortDistrict>();
                return district && district.testBoss==0;
#else
                return false;
#endif
            }
        }

        void SaveFurnaceCheckpoint(bool unlocked)
        {
            if(TestingFurnace)return;
            if(unlocked)PlayerPrefs.SetInt(FurnaceKey,1);
            else PlayerPrefs.DeleteKey(FurnaceKey);
            PlayerPrefs.Save();
        }

        bool BindP15()
        {
            P15 = P15Rig.Attach(this);
            if (!P15) return false;
            portFoundry=GetComponentInParent<PortFoundry>();
            opening = System.Array.Empty<bool>();
            eyes.AddRange(P15.eyes);
            CloseFurnace();
            if (spawnSettings != null && !spawnSettings.允许攻击) RunAI(PassiveCore());
            else
            {
                // Protect the first summon during spawn stun, before the AI coroutine starts.
                if(!TestingFurnace && HasStages && data.阶段.Length>2 && PlayerPrefs.GetInt(FurnaceKey)==1)
                {
                    PhaseIndex=2;
                    health=StageBase(1);
                }
                summoning=HasStages && data.阶段[PhaseIndex].HasGuards;
                StartCoroutine(FurnaceEntrance());
            }
            return true;
        }

        void TurnFurnace()
        {
            if (FurnacePlaying || P15Final || holdRotor || Pulsing || summoning || SpawnStunned || dummy || health <= 0) return;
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

        void SpawnFurnaceGroup(Phase phase,MonsterData unitData,int amount,bool inSequence=false)
        {
            if(amount<=0 || !Phase.CanSummon(unitData))return;
            summonedGuards.RemoveAll(g=>!g || g.health<=0 || !g.gameObject.activeInHierarchy);
            // 只限制战中召唤。每个步骤执行时重新计数，满员的部分直接略过。
            if(inSequence)
            {
                amount=Mathf.Min(amount,2-summonedGuards.Count);
                if(amount<=0)return;
            }
            // 已在场的护卫占用前面的点位，后续并行召唤接着分配。零坐标是炉体内部。
            var points=phase.召唤点==null ? System.Array.Empty<Vector3>() :
                System.Array.FindAll(phase.召唤点,p=>p!=Vector3.zero);
            int count=points.Length;
            int index=summonedGuards.Count;
            for(int i=0;i<amount;i++,index++)
            {
                // Points are offsets from the stationary furnace, never from its turning drum.
                Vector3 local;
                if(count==0)
                    local=Quaternion.Euler(0,30f+index*60f,0)*Vector3.forward*(8f+index/6*1.25f);
                else
                {
                    local=points[index%count];
                    int extra=index/count;
                    if(extra>0)local+=Quaternion.Euler(0,extra*137.5f,0)*Vector3.forward*(1.2f*Mathf.Sqrt(extra));
                }
                float clearance=unitData.种类 is Family.工蜂 or Family.射击敌人 ? .66f : .05f;
                var unit=arena.Spawn(unitData,transform.TransformPoint(local+Vector3.up*clearance));
                if(!unit)continue;
                summonedGuards.Add(unit);
                if(player)
                {
                    var dir=Vector3.ProjectOnPlane(player.transform.position-unit.transform.position,Vector3.up);
                    if(dir.sqrMagnitude>.001f)unit.transform.rotation=Quaternion.LookRotation(dir);
                }
            }
        }

        IEnumerator EnterFurnaceStage(Phase phase)
        {
            enteredPhase=PhaseIndex;
            summoning=phase.HasGuards;
            if(!summoning)yield break;
            CloseFurnace();
            ClearFurnaceBolts();
            foreach(var group in phase.开场召唤)
                if(group!=null)SpawnFurnaceGroup(phase,group.怪物,group.数量);
            int last=-1;
            while(summonedGuards.Count>0)
            {
                summonedGuards.RemoveAll(g=>!g || g.health<=0 || !g.gameObject.activeInHierarchy);
                if(summonedGuards.Count==0)break;
                if(last!=summonedGuards.Count)
                {
                    last=summonedGuards.Count;
                    cue="召唤护卫 · 剩余 "+last+" 只";
                }
                yield return null;
            }
            summoning=false;
            cue="";
        }

        internal Vector3 FurnaceOrigin=>field ? field.transform.position : transform.position;
        internal string EyeDirection
        {
            get
            {
                var axis=Vector3.ProjectOnPlane(FurnaceOrigin-transform.position,Vector3.up).normalized;
                var toPlayer=Vector3.ProjectOnPlane(player.transform.position-transform.position,Vector3.up).normalized;
                float dot=Vector3.Dot(axis,toPlayer);
                if(Mathf.Abs(dot)>.7071f)return dot>0 ? "正面" : "背面";
                return Vector3.Dot(axis,Vector3.Cross(toPlayer,Vector3.up))>0 ? "右侧" : "左侧";
            }
        }

        IEnumerator FurnacePulse(float delay,float speed)
        {
            if(!player || health<=0)yield break;
            Pulsing=true;
            LockedHeight=player.transform.position.y;
            warningColor=Random.Range(0,2);
            if(debugPulse>=0)warningColor=debugPulse;
            else if(DevDebugController.ColorLock is 0 or 1)
                warningColor=DevDebugController.ColorLock;
            polarity=warningColor;
            // 常规阶段锁定之后要打开的眼，终结阶段始终从烟囱正上方发出。
            real=P15Final ? -1 : Random.Range(0,eyes.Count);
            var origin=P15Final ? transform.position+Vector3.up*(ChimneyHeight+.55f) : eyes[real].transform.position;
            if(!field)field=FurnaceField.Create(transform);
            field.Begin(origin,Effects.Polar(warningColor),P15Final);
            // The standalone fight keeps this furnace when the player respawns.
            if(!P15Final && player.health>0 && warnedOnLife!=player.Deaths && player.TryGetComponent<HunterHUD>(out var hud))
            {
                warnedOnLife=player.Deaths;
                hud.WarnFurnaceField();
            }
            float start=AIClock,next=start;
            delay=Mathf.Max(.01f,delay);
            speed=speed>0 ? speed : 12f;
            string color=warningColor==0 ? "红" : "蓝";
            while(AIClock-start<delay)
            {
                float remaining=delay-(AIClock-start);
                field.Charge(1-remaining/delay);
                cue="逻辑强力场　"+color+"　"+remaining.ToString("0.0")+" 秒　·　面向炉体举同色盾　·　"+
                    (P15Final ? "来自炉顶" : "弱眼在"+EyeDirection);
                if(AIClock>=next && player)
                {
                    player.Sound("S_PillarAlarm",1.2f);
                    next=AIClock+Mathf.Clamp(remaining*.35f,.18f,.85f);
                }
                yield return null;
            }
            cue=color+"色逻辑强力场"+(P15Final ? " · 炉顶扩散" : " · 留意发出力场的眼睛");
            const float range=22f;
            bool resolved=false;
            start=AIClock;
            while(true)
            {
                float radius=Mathf.Min(range,1.3f+(AIClock-start)*speed);
                field.Expand(radius,range);
                if(!resolved && player && player.health>0)
                {
                    Vector3 delta=player.transform.position+Vector3.up-origin;
                    if(delta.magnitude<=radius+.25f)
                    {
                        resolved=true;
                        player.Hit(90*DamageScale,warningColor,Shot.领域,delta.normalized);
                    }
                }
                if(radius>=range)break;
                yield return null;
            }
            field.Hide();
            Pulsing=false;
        }

        IEnumerator ExposeFurnace(float seconds)
        {
            holdRotor = true;
            threshold = false;
            // Direct weak-point preview and passive training skip the field.
            if(real<0)real=Random.Range(0,eyes.Count);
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

        int FurnaceLens()
        {
            if(real>=0)return real;
            // 装甲也可击破阶段，选择朝向玩家的镜组。
            int lens=0;
            if(player)
                for(int i=1;i<eyes.Count;i++)
                    if((eyes[i].transform.position-player.transform.position).sqrMagnitude <
                       (eyes[lens].transform.position-player.transform.position).sqrMagnitude)lens=i;
            return lens;
        }

        void BreakFurnaceStage(int lens)
        {
            CleanupSummons();
            var point=eyes[lens].transform.position;
            var outward=Vector3.ProjectOnPlane(point-transform.position,Vector3.up).normalized;
            DeathBlast.Play(point+outward*.72f,false,1.6f);
        }

        bool overloading;
        void StartOverload()
        {
            StopAllCoroutines();
            ClearFurnaceBolts();
            if(field)field.Hide();
            overloading=threshold=holdRotor=true;
            Vulnerable=Pulsing=false;
            int lens=FurnaceLens();
            for(int i=0;i<eyes.Count;i++)if(i!=lens)P15.SetEye(i,false,Color.black);
            StartCoroutine(Overload(lens));
        }

        IEnumerator Overload(int lens)
        {
            var color=Effects.Polar(polarity);
            bool struck=false;
            for(float t=0;t<1.36f;t+=Time.deltaTime)
            {
                float fade=1-Mathf.SmoothStep(0,1,t/.63f);
                float surge=Mathf.SmoothStep(0,1,(t-.94f)/.09f);
                P15.SetEye(lens,true,color*fade+Color.Lerp(color,Color.white,.58f)*(surge*1.9f));
                if(!struck && surge>.4f)
                {
                    struck=true;
                    BreakFurnaceStage(lens);
                    player.FieldSound("Impact",.86f,.73f);
                    CombatVfx.Burst(eyes[lens].transform.position,color,32);
                }
                yield return null;
            }
            EnterFurnaceFinal();
        }

        void EnterFurnaceFinal()
        {
            if(P15Final || health<=0)return;
            StopAllCoroutines();
            EndFurnaceShot();
            debugPulse=-1;
            if(field)field.Hide();
            CleanupSummons();
            summoning=false;
            health = 1;
            overloading=holdRotor=false;
            P15Final = true;
            threshold = true;
            Pulsing = false;
            CloseFurnace();
            Glow(false, 0);
            ClearFurnaceBolts();
            polarity = 0;
            StartCoroutine(FurnaceCollapse());
        }

        void StartCoreBattle()
        {
            if(portFoundry && !SharedPit)hoist=P15Hoist.Build(this,portFoundry);
            cue=FinalObjective;
            RunAI(FinalPulses());
            if (!player) return;
            player.pack.Add(Item.红弹, 12, true);
            player.Sound("S_PillarAlarm", .8f);
            player.Notice(hoist ? "登上金色升降台，从高处用红枪击中岩浆" : "沿悬浮的碎石和钢筋跳到高处，用红枪射进烟囱内的岩浆");
            // The final cue is played after the camera returns to the player.
        }

        string FinalObjective=>hoist ? "炉心失稳 · 前往金色升降台" : "炉心失稳 · 跳上平台，用红枪射击炉心";

        IEnumerator FinalPulses()
        {
            while(P15Final && health>0)
            {
                float a=Mathf.Max(.1f,data.炉顶大招最短间隔);
                float b=Mathf.Max(.1f,data.炉顶大招最长间隔);
                yield return WaitAI(Random.Range(Mathf.Min(a,b),Mathf.Max(a,b)));
                while(!player || player.health<=0)yield return null;
                yield return FurnacePulse(data.炉顶大招预警,data.炉顶大招扩散速度);
                cue=FinalObjective;
            }
        }

        bool FinishFurnace(Collider hit, int gun)
        {
            if (FurnacePlaying || gun != 0 || !player || !player.eye || !hit.enabled || !P15.lava ||
                !hit.transform.IsChildOf(P15.lava) || player.eye.transform.position.y <= transform.position.y + ChimneyHeight)
                return false;
            health = 0;
            SaveFurnaceCheckpoint(false);
            StopAllCoroutines();
            if(field)field.Hide();
            Pulsing=false;
            cue = "炉心引爆";
            player.Notice("炉心引爆 · 叹息之柱已摧毁");
            player.Sound("S_FieldOverload", .55f);
            player.FieldSound("Impact", .94f, .5f);
            foreach (var collider in GetComponentsInChildren<Collider>()) collider.enabled = false;
            StartCoroutine(FurnaceFinale());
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
            Destroy(flash.gameObject);
        }

        void ResetFurnace()
        {
            EndFurnaceShot();
            var plume=P15.GetComponentInChildren<ParticleSystem>();
            if(plume && !plume.isPlaying)plume.Play();
            fragments?.Reset();
            fragments=null;
            ClearFurnaceBolts();
            if(field)field.Hide();
            summoning=false;
            CloseFurnace();
            overloading=false;
            P15Final = false;
            holdRotor = false;
            if (hoist) Destroy(hoist.gameObject);
            if(SharedPit && SharedPit.platforms)SharedPit.platforms.gameObject.SetActive(false);
            else if(arena.TryGetComponent<P15Layout>(out var layout))layout.HidePlatforms();
        }
    }
}
