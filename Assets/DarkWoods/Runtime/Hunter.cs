using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
namespace DarkWoods
{
    [RequireComponent(typeof(CharacterController))]
    public partial class Hunter : MonoBehaviour
    {
        public static Hunter Current {get;private set;}
        internal int ShotMask => arena ? arena.射击检测层.value : Physics.AllLayers;
        public Arena arena; public Camera eye; public PlayerBalance balance;
        public float health,stamina,sensitivity=1; public int slot,blocks; public int[] magazine=new int[2],spent=new int[2];
        public FieldPack pack; public bool bag,wheel,guard;
        public int sampleWeapon=1;int[] sampleAmmo={30,12,4}; public bool Suppressed=>suppressed;public int targetsCleared;bool suppressed=true;float inspecting;int[] classicSpare={90,36};
        public void PickupSample(int type){sampleWeapon=Mathf.Clamp(type,0,2);sampleAmmo[sampleWeapon]=sampleWeapon==0?30:sampleWeapon==1?12:4;SetView();Notice(new[]{"步枪","手枪","榴弹发射器"}[sampleWeapon]);WeaponSound("S_Draw");}
         public int hits,fired; public float damageDealt;public string message=""; public float messageEnd;
        public bool Grounded => motor && motor.enabled && (motor.isGrounded || (vertical <= 0
            && Physics.Raycast(transform.position + Vector3.up * .08f, Vector3.down, out var groundHit, .20f, -1, QueryTriggerInteraction.Ignore)
            && (Vector3.Angle(groundHit.normal, Vector3.up) <= motor.slopeLimit || groundHit.collider.GetComponentInParent<SlideSurface>())));
        internal HunterHUD playerMenu;
        public bool Frozen=>Reconstructing||(playerMenu && playerMenu.MenuOpen)||StoryLocked||bag||tuning||map||cinematic||health<=0||framingPanel!=null||HarbourWorld.Loading;
        // 全屏地图打开、特殊区域过场播放时冻结角色操作。
        public bool map,cinematic;
        public bool Armed => !arena.IsPolarity || pack.Equipped(slot)!=null;
        void CheckEquippedWeapon()
        {
            if (!arena.IsPolarity) return;
            SyncGuns();
            if (Armed)
            {
                var currentKind = EquippedKind(slot);
                if (!held || heldKind != currentKind)
                {
                    if (slot < 2) magazine[slot] = Mathf.Min(magazine[slot], CapacityFor(slot));
                    SetView();
                }
                return;
            }
            guard=false; reloadEnd=0;
            if (held) { bayonet.Release(); ReleaseHeldView(); orchid=null; }
            for (int i=2;i>=0;i--)
            {
                if (pack.Equipped(i)==null) continue;
                Select(i); break;
            }
        }
        public WeaponSettings Weapon => WeaponFor(slot);
        WeaponSettings WeaponFor(int s) => s == 2 ? balance.刀 :
            IsCarbine(s) ? (s==0?balance.红色步枪:balance.蓝色步枪) :
            IsMarksman(s) ? (s==0 ? balance.远望红 : balance.远望蓝) :
            UsesOrb(s) ? (s == 1 ? (WeaponSettings)balance.零之顺转 : balance.壹之反转) :
            UsesScorpion(s) ? (s == 1 ? balance.沙漠之蝎蓝 : balance.沙漠之蝎红) :
            (s == 0 ? balance.红枪 : balance.蓝枪);
        int CapacityFor(int s)
        {
            if (arena.mode == Arena.Mode.经典靶场) return s == 0 ? 30 : 12;
            var w = WeaponFor(s);
            return w != null && w.magCapacity > 0 ? w.magCapacity : balance.弹匣容量;
        }
        public bool Classic=>arena.mode==Arena.Mode.经典靶场||arena.mode==Arena.Mode.射击;
        InputActionAsset controls; InputAction A(string name)=>controls["Player/"+name];
        public string PickupBinding
        {
            get
            {
                var use=A("Use");
                int index=use.activeControl==null ? -1 : use.GetBindingIndexForControl(use.activeControl);
                if(index<0 && Keyboard.current!=null) index=use.GetBindingIndexForControl(Keyboard.current.fKey);
                return use.GetBindingDisplayString(index>=0 ? index : 0);
            }
        }
        public bool Tired=>exhausted;
        public bool Broken=>Time.time<broken;
        public float BrokenRemaining=>Mathf.Max(0f,broken-Time.time);
        public bool Equipping=>Time.time<equipEnd;
        internal const float HealPayment = .9f;
        // Subtract the timestamps before rounding so the last frame reaches 100% even on a long run.
        public float HealFraction=>Healing?Mathf.Clamp01((float)((Time.timeAsDouble-healStart)/Mathf.Max(.1f,balance.治疗时间))):0;
        public float ReloadFraction=>reloadEnd>0?Mathf.Clamp01(1-(reloadEnd-Time.time)/Mathf.Max(.01f,reloadLength)):-1;
        public string WeaponName=>!Armed?"空手":arena.mode==Arena.Mode.射击?new[]{"步枪","手枪","榴弹发射器"}[sampleWeapon]:arena.mode==Arena.Mode.经典靶场?new[]{"AK","USP","匕首"}[slot]:(slot == 2 ? "归零之刃" : SlotName(slot));
        internal bool CanInspectUTL => bayonet.UsesCharacter && !ThirdPersonPreview && !CarAtDoor && !Healing && !guard && !Equipping;
        public string AmmoReadout=>!Armed?"—":arena.mode==Arena.Mode.射击?sampleAmmo[sampleWeapon]+" / "+new[]{30,12,4}[sampleWeapon]:slot==2?"":
            UnlimitedReserve && !Classic ? $"{magazine[slot]:00} / ∞" : $"{magazine[slot]:00} / {(Classic?classicSpare[slot]:pack.Count((Item)slot)):00}";
        internal int reportWave;int[] baseline=new int[2],previous=new int[2];
        public string AmmoReport=>($"已用弹药　红 {spent[0]-baseline[0]}　蓝 {spent[1]-baseline[1]}")+(reportWave>1?$"\n上一轮　红 {previous[0]}　蓝 {previous[1]}":"");
        public void WaveChanged(int next){for(int i=0;i<2;i++){previous[i]=spent[i]-baseline[i];baseline[i]=spent[i];}reportWave=next;}
        public float feedbackTime=-100,attackTime=-100,defenseTime=-100,lastTTK=-1;
        public int kills,deflected,incoming;
        public int SampleRounds=>sampleAmmo[sampleWeapon];public int SampleCapacity=>sampleWeapon==0?30:sampleWeapon==1?12:4;
        public bool critical,confirmed,absorbed,showTraces,showHitboxes;
        public Vector3 contactPoint,incomingDir; public Color feedbackColor,defenseColor;
        public string feedback="";
        int feedbackVersion;
        float reloadLength;
        readonly System.Collections.Generic.Queue<(float when,float damage)> recent=new();
        public float Dps {get{while(recent.Count>0&&Time.time-recent.Peek().when>1)recent.Dequeue();return recent.Sum(p=>p.damage);}}
        internal bool Rising => vertical > .25f;
        internal float VerticalSpeed => vertical;
        internal void SettleOnPlatform() { if (vertical > 0f) vertical = -1f; }
        internal float BodyCenterHeight => motor ? motor.height * .5f : .9f;
        internal float RecoilSpread => recoil * 95f;
        internal void ShowFeedback(string text, Color tint) => Feedback(text, tint);
        internal void RecordDeflect(Vector3 point, string msg)
        {
            attackTime = Time.time; contactPoint = point; critical = false; confirmed = false;
            deflected++;
            Feedback(string.IsNullOrEmpty(msg) ? "异色弹开" : msg, new Color(1f, .72f, .24f));
        }
        internal void RecordCarExplosionHit(TrafficCarMonster car, float dealt, Color tint, Vector3 contact)
        {
            if (!car) return;
            ReportDamage(car.transform, contact, dealt, false, car.Dead);
            contactPoint = car.transform.position; attackTime = Time.time; critical = false; confirmed = true;
            damageDealt += dealt; recent.Enqueue((Time.time, dealt));
            if (car.Dead)
            {
                kills++;
                Feedback(car.极性 == 0 ? "红车已爆毁 · 掉落物资" : "蓝车已爆毁 · 掉落物资", tint);
            }
            else Feedback("融合爆炸", tint);
        }
        internal void RestoreSlotSilent(int targetSlot)
        {
            if ((uint)targetSlot > 2 || (arena.IsPolarity && pack.Equipped(targetSlot) == null)) return;
            slot = targetSlot;
            if (targetSlot < 2) lastGun = targetSlot;
            reloadEnd = equipEnd = equipStart = 0; guard = false; Scope = 0;
            SetView();
        }
        void Feedback(string text,Color tint)
        {
            feedback=text;feedbackColor=tint;feedbackTime=Time.time;feedbackVersion++;
        }
        OrchidView orchid;
        void ShotVisual(Vector3 endpoint)
        {
            if(FurnaceCamera)return;
            if (HasStudioWeapon && ActiveStudioWeapon.isActiveAndEnabled)
            {
                if (showTraces) CombatVfx.Trace(ActiveStudioWeapon.WorldMuzzle,endpoint,Effects.Polar(slot));
                return;
            }
            if (orchid && orchid.isActiveAndEnabled && orchid.HasMuzzleFlash)
            {
                // The imported clip already includes the flash and sparks.
                if (showTraces) CombatVfx.Trace(orchid.PulseOrigin, endpoint, Effects.Polar(slot));
                return;
            }
            var muzzle = ThirdPersonPreview && Scope == 0
                ? transform.position + Vector3.up * Mathf.Lerp(1.42f, .92f, crouch) + transform.forward * .45f
                : (Scope == 0 && rifleMuzzle) ? rifleMuzzle.position : eye.transform.TransformPoint(new Vector3(.17f,-.14f,.55f));
            CombatVfx.Shot(muzzle,endpoint,Classic?new Color(1,.72f,.27f):Effects.Polar(slot),showTraces);
        }
        FirstPersonAid aidView;
        float guardPose;
        CharacterController motor; AudioSource audioOut; Transform weaponMount; GameObject held;
        HunterBody body;
        public bool Sliding { get; private set; }
        public Vector3 LocalMoveVelocity { get; private set; }
        public bool IsSprinting => wasSprinting;
        public float WalkReferenceSpeed => balance ? (slot == 2 ? balance.持刀走跑蹲.x : balance.持枪走跑蹲.x) : 4.5f;
        public bool ThirdPersonPreview { get; private set; }
        public event System.Action Jumped;
        public event System.Action WeaponFired;
        public void SetThirdPersonPreview(bool enabled)
        {
            if (ThirdPersonPreview == enabled) return;
            if(HasStudioSniper)Scope=0;
            ThirdPersonPreview = enabled;
            if (weaponMount && !Driving) weaponMount.gameObject.SetActive(!enabled);
            Notice(enabled ? "已切换：第三人称视角预览（按 C 切回）" : "已切换：第一人称视角");
        }
        bool wasSprinting, sprintToggled, carryingSlide;
        Vector3 carriedVelocity;
        public LootContainer Searching { get; private set; }
        public void Search(LootContainer box)
        {
            Searching = box;
            box.BeginSearch();
            box.OpenLid(true);
            bag = true; tuning = wheel = false;
            CancelModalActions(); selectedKit = null;
            Lock(false);
        }
        Pose? checkpoint;
        internal void SetCheckpoint(Vector3 position, Quaternion rotation, MemoryTerminal terminal=null)
        {
            checkpoint=new Pose(position,rotation);
            savedTerminal=terminal ? terminal : MemoryTerminal.AtCheckpoint(this,position);
        }

        void CloseAllModalsForDeath()
        {
            guard = false; Scope = 0; reloadEnd = 0; CancelHeal();
            bag = tuning = false; Searching = null;
            if (wheel) { wheel = false; selectedKit = null; }
            HarbourMapUI.ForceClose(); map = false;
            Lock(true);
        }

        public void Kill(string reason = null)
        {
            if (health <= 0 || Reconstructing) return;
            if (dev && dev.God) return;
            if (!string.IsNullOrEmpty(reason)) Feedback(reason, new Color(1f, .18f, .08f));
            health = 0; BeginRecovery();
            Sound("S_Hit");
        }
        public void ApplyKnockback(Vector3 direction, float speed, float duration = .22f)
        {
            if (health <= 0 || speed <= 0) return;
            direction.y = 0;
            if (direction.sqrMagnitude < .0001f) direction = -transform.forward;
            flight = direction.normalized * speed;
            flightEnd = Time.time + Mathf.Max(.05f, duration);
            ResetSlide();
        }
        float respawnAt = -1f, coyoteUntil, jumpBufferUntil, lowStaminaNoticeAt;
        internal float BaseFov = 77f;
        public void ReloadCurrentScene()
        {
            if (HypnosTransit.TryLeave() || SpecialZoneSession.TryAbandon()) return;
            Time.timeScale = 1f; Time.fixedDeltaTime = .02f;
            if (InCampaign && (Prologue || gameObject.scene.name == Opening.OpeningMenu.Harbour))
            {
                ChapterEntry.Load(gameObject.scene.name);
                return;
            }
            string target = gameObject.scene.path;
            if (string.IsNullOrEmpty(target)) target = gameObject.scene.name;
            SceneManager.LoadScene(target);
        }
        internal void OnWeaponPickedUp(int pickedSlot, string label)
        {
            SyncGuns();
            if (pickedSlot >= 0 && pickedSlot < 2 && (slot == 2 || !Armed))
            {
                Select(pickedSlot);
                Notice($"已装备 {label}（按 1 红枪 / 2 蓝枪 / 3 刀切换）");
            }
            else
            {
                Notice($"已装备 {label}（按 {(pickedSlot == 0 ? "1" : pickedSlot == 1 ? "2" : "3")} 切换）");
            }
        }
        internal void ReturnToStreet(Transform point, bool landing = false)
        {
            RestoreFlight();motor.enabled=false;
            transform.SetPositionAndRotation(point.position,point.rotation);
            motor.enabled=true;falling=false;peak=point.position.y;vertical=0;pitch=landing?EntryPitch:0;
            guard=false;nexusPush=Vector3.zero;Scope=0;
        }
        void Respawn()
        {
            Deaths++;Scope=0;falling=false;respawnAt=-1f;
            knifeContactAt = -1f;
            RestoreFlight();
            HarbourMapUI.ForceClose();
            map = false;
            foreach (var bolt in FindObjectsByType<EnemyBolt>(FindObjectsSortMode.None))
                if (bolt && HarbourWorld.SameWorld(bolt.gameObject, gameObject)) Destroy(bolt.gameObject);
            foreach (var reg in FindObjectsByType<PlayerRegion>(FindObjectsSortMode.None))
                if (reg && HarbourWorld.SameWorld(reg.gameObject, gameObject)) reg.ResetInside();
            foreach (var mg in FindObjectsByType<MonsterGate>(FindObjectsSortMode.None))
                if (mg && HarbourWorld.SameWorld(mg.gameObject, gameObject)) mg.ResetEncounter();
            motor.enabled = false;
            if(TrafficNexus.Instance && TrafficNexus.Instance.Active)TrafficNexus.Instance.End(false);
            nexusPush=Vector3.zero;
            Pose destination = checkpoint ?? new Pose(arena.spawnPosition, arena.EntryRotation);
            transform.SetPositionAndRotation(destination.position, destination.rotation);
            motor.height = 1.8f; motor.center = Vector3.up * .9f;
            motor.enabled = true;
            health = balance.生命上限; stamina = balance.体力上限;
            guard = exhausted = bag = tuning = wheel = false;
            feedback = ""; feedbackTime = attackTime = defenseTime = -100f;
            confirmed = critical = absorbed = false;
            pitch = checkpoint.HasValue ? 0 : EntryPitch;
            stepLag = stepSpeed = 0;
            crouch = slideLean = recoil = vertical = stagger = broken = reloadEnd = slideReady = 0;
            equipEnd = equipStart = sampleNextShot = inspecting = dashRemaining = coyoteUntil = jumpBufferUntil = slideCoyoteUntil = slideBufferUntil = 0;
            System.Array.Clear(slotNextShot, 0, slotNextShot.Length);
            weaponNextShot.Clear();
            airSprint = false;
            patternIndex = 0;
            LocalMoveVelocity = Vector3.zero;
            CancelHeal(); selectedKit = null; Searching = null;
            RestoreSupplies();
            bool topped = false;
            if (!hasSupplySave && Prologue && pack != null)
            {
                for (int c = 0; c < 2; c++)
                {
                    if (pack.Equipped(c) == null) continue;
                    int total = magazine[c] + pack.Count((Item)c) + pack.CountStorage((Item)c);
                    if (total < 18 && pack.Add((Item)c, 18 - total, true) > 0) topped = true;
                }
            }
            Lock(true);
            string where = checkpoint.HasValue ? "已在记忆体电脑旁复活" : "已在关卡入口复活";
            Notice(topped ? where + "（已补充应急弹药）" : where);
        }
        static readonly System.Collections.Generic.Dictionary<string, AudioClip> fieldClipCache = new();
        AudioSource[] sfxPool;
        int sfxCursor;
        AudioSource NextSfxSource(float pitch)
        {
            if (sfxPool == null)
            {
                sfxPool = new AudioSource[8];
                for (int i = 0; i < sfxPool.Length; i++)
                {
                    var src = gameObject.AddComponent<AudioSource>();
                    src.playOnAwake = false;
                    sfxPool[i] = src;
                }
            }
            for (int i = 0; i < sfxPool.Length; i++)
            {
                var candidate = sfxPool[(sfxCursor + i) % sfxPool.Length];
                if (!candidate.isPlaying) { sfxCursor = (sfxCursor + i + 1) % sfxPool.Length; return candidate; }
            }
            for (int i = 0; i < sfxPool.Length; i++)
            {
                var candidate = sfxPool[(sfxCursor + i) % sfxPool.Length];
                if (Mathf.Approximately(candidate.pitch, pitch)) { sfxCursor = (sfxCursor + i + 1) % sfxPool.Length; return candidate; }
            }
            var chosen = sfxPool[sfxCursor];
            sfxCursor = (sfxCursor + 1) % sfxPool.Length;
            return chosen;
        }
        internal void FieldSound(string name,float volume=1f,float pitch=1f)
        {
            var clip = FieldClip(name);
            if (!clip) return;
            var src = FieldVoice(name, pitch);
            src.pitch = pitch;
            src.PlayOneShot(clip, volume);
        }
        float slideBegan, slideReady, slideLean, slideCoyoteUntil, slideBufferUntil;
        bool airSprint;
        Vector3 slideDirection, slideCoyoteVelocity;
        readonly float[] slotNextShot = new float[3];
        readonly System.Collections.Generic.Dictionary<Stack, float> weaponNextShot = new();
        float NextShotTime(int targetSlot)
        {
            int idx = Mathf.Clamp(targetSlot, 0, 2);
            if (arena && arena.IsPolarity && pack != null)
            {
                var gun = pack.Equipped(idx);
                if (gun != null) return weaponNextShot.TryGetValue(gun, out float t) ? t : 0f;
            }
            return slotNextShot[idx];
        }
        void SetNextShotTime(int targetSlot, float readyAt)
        {
            int idx = Mathf.Clamp(targetSlot, 0, 2);
            slotNextShot[idx] = readyAt;
            if (arena && arena.IsPolarity && pack != null)
            {
                var gun = pack.Equipped(idx);
                if (gun != null) weaponNextShot[gun] = readyAt;
            }
        }
        float sampleNextShot;
        Vector3 launchFrom,flightTarget; float flightStart,flightTime; float pitch,vertical,equipEnd,equipStart,reloadEnd,broken,stagger,crouch,flightEnd,sway,recoil; Vector3 flight;
        ArenaObject landing; Collider[] ignored; bool healPaid,exhausted; public Stack selectedKit; Stack healingKit; int pendingReload;
        double healStart=-100;
        public bool Healing=>healStart>-99;
        void CancelHeal(){healStart=-100;healingKit=null;if(!wheel)selectedKit=null;if(aidView)aidView.Clear();}
        internal void CancelModalActions(){Scope=0;guard=false;reloadEnd=0;CancelHeal();}
        float EntryPitch => arena.gameObject.scene.name=="Boss_PillarOfLament" ? -16f : arena.Nyx ? -11f : arena.GetComponent<PortDistrict>() ? -8f : 0;
        void Awake()
        {
            Current=this;controls=Instantiate(Resources.Load<InputActionAsset>("DarkWoodsControls"));controls.Enable();motor=GetComponent<CharacterController>();motor.minMoveDistance=0;motor.height=1.8f;motor.radius=.34f;motor.center=Vector3.up*.9f;
            if(!arena)arena=FindFirstObjectByType<Arena>();balance=Instantiate(arena.balance?arena.balance:arena.library.玩家);
            encounterBoundary = EncounterBoundary.Create(arena);
            pitch = EntryPitch;
            motor.stepOffset = Mathf.Clamp(balance.最大台阶高度, .05f, .85f);
            motor.slopeLimit = Mathf.Clamp(balance.最大步行坡度, 5, 80);
            if(arena.mode==Arena.Mode.射击 && arena.射击示例本地玩家数>1){controls.devices=new UnityEngine.InputSystem.InputDevice[]{Keyboard.current,Mouse.current};}
            health=balance.生命上限;stamina=balance.体力上限;
            ChapterEntry.Arrive(this);
            if (pack == null)
            {
                bool useStartingGuns=arena.IsPolarity && !Prologue && !InStudio;
                pack=new FieldPack(balance,Prologue,(InHarbour || InNexus || arena.Nyx)?2:0,useStartingGuns);
                if(Prologue) slot=2;
                else if(useStartingGuns)slot=(int)balance.开局手持武器;
                if(InStudio) PrepareStudioPlayer();
                lastGun=slot==2?-1:slot;
            }
            SyncGuns();
            if(arena.mode==Arena.Mode.经典靶场){magazine[0]=30;magazine[1]=12;}sensitivity=PlayerPrefs.GetFloat("DarkWoods.Mouse",1);
            audioOut=gameObject.AddComponent<AudioSource>();weaponAudio=gameObject.AddComponent<AudioSource>();weaponAudio.playOnAwake=false;weaponMount=new GameObject("第一人称装备").transform;weaponMount.SetParent(eye.transform,false);
            if(arena.mode==Arena.Mode.恐怖){var l=eye.gameObject.AddComponent<Light>();l.type=LightType.Spot;l.range=12;l.spotAngle=50;l.intensity=3;}
            if(arena.IsPolarity)weaponMount.gameObject.AddComponent<Studio.WeaponGuardField>().Bind(this);
            SetupCampaignView();
            SetView();Lock(true);
            body = gameObject.AddComponent<HunterBody>();
            body.Bind(this);
            if (DebugPlay.Enabled) AttachDebugControls();

        }
        void OnDestroy(){EndRecovery();bayonet.Release();if(Current==this)Current=null;if(balance)Destroy(balance);if(controls){controls.Disable();Destroy(controls);}RestoreFlight();}
        public void Sound(string name,float speed=1)=>arena.library.Sound(name,Mathf.Approximately(speed,1f)?audioOut:NextSfxSource(speed),speed);
        // Set only by the local port or its active battle transfer. Never shared across scenes.
        internal HunterHUD portHUD;
        public void Notice(string text)
        {
            message=text;messageEnd=Time.time+2;
        }
        readonly BayonetMotion bayonet=new BayonetMotion();
        float knifeContactAt = -1f;
        bool dryFireNotified;
        bool Automatic => Classic ? slot==0 : arena.IsPolarity && slot<2 && Weapon.fullAuto;
        bool NotifyEmpty()
        {
            if(dryFireNotified)return false;
            dryFireNotified=Automatic;
            Sound("S_Empty");
            return true;
        }
        bool redAlternate,blueAlternate;
        AudioSource weaponAudio;
        Transform outgoing;
        Vector3 outgoingStart;
        Quaternion outgoingRotation;
        float outgoingTime;
        void WeaponSound(string key)=>arena.library.Sound(key,WeaponVoice(key));
        void LowerForKnife(){
            if(!held || orchid || HasStudioWeapon || ThirdPersonPreview || equipEnd<=equipStart)return;
            outgoing=new GameObject("收起上一件装备").transform;
            outgoing.SetParent(eye.transform,false);
            outgoing.localPosition=outgoingStart=weaponMount.localPosition;
            outgoing.localRotation=outgoingRotation=weaponMount.localRotation;
            held.transform.SetParent(outgoing,false);held=null;
            outgoingTime=Mathf.Min(.14f,(equipEnd-equipStart)*.22f);
        }
        internal bool InHarbour => arena.FreeExplore;
        internal bool InNexus => arena.NexusBattle;
        internal bool UsesHarbourRig => InHarbour || InNexus || InStudio;
        Item? heldKind;
        void SetView(){
            Scope=0;
            knifeContactAt = -1f;
            bayonet.Release();
            bayonet.Reset();
            dryFireNotified=false;
            inspecting=0;
            patternIndex=0;rifleMuzzle=null;
            heldKind = EquippedKind(slot);
            ReleaseHeldView();
            orchid = null;
            if(!Armed)return;
            if(arena.mode==Arena.Mode.基础||arena.mode==Arena.Mode.恐怖)return;
            if((InStudio || CampaignFirstPerson || IsCarbine(slot)) && TryEquipStudioWeapon(heldKind))return;
            // Only the two standard pistols share this rig. The orb variants still use the library meshes.
            if (heldKind == Item.红枪 || heldKind == Item.蓝枪)
            {
                var prefab = UsesHarbourRig ? Resources.Load<GameObject>("HarbourOrchid04") : null;
                if (!prefab) prefab = Resources.Load<GameObject>("OrchidFPS");
                if (prefab && prefab.TryGetComponent<OrchidView>(out var view))
                {
                    orchid = Instantiate(view, weaponMount, false);
                    held = orchid.gameObject;
                    return;
                }
            }
            if(IsCarbine(slot)){held=BuildCarbine(weaponMount,slot,out rifleMuzzle);return;}
            if(IsMarksman(slot)){held=BuildMarksman(weaponMount,slot,out rifleMuzzle);return;}
            if(arena.IsPolarity && UsesScorpion(slot))
            {
                held = BuildScorpionGeometry(weaponMount, slot, true);
                return;
            }
            int index=Classic?(slot==0?3:slot==1?4:2):slot;var views=arena.library.手持模型;
            if(arena.mode==Arena.Mode.射击){views=arena.library.示例武器;index=sampleWeapon;}
            if(views!=null&&index<views.Length&&views[index]){
                var model = views[index];
                // Only the UTL character rig has the matching 25 skinning slots.
                if (slot == 2 && (UsesHarbourRig || CampaignFirstPerson) && model.name == "UTLCharacterFirstPerson")
                {
                    var harbourKnife = Resources.Load<GameObject>("HarbourKnife04");
                    if (harbourKnife) model = harbourKnife;
                }
                held=Instantiate(model,weaponMount);
                foreach(var c in held.GetComponentsInChildren<Collider>())c.enabled=false;
                DressOrbWeapon();
                if(slot==2 && arena.mode!=Arena.Mode.射击)bayonet.Bind(held);
            }
        }
        public void Select(int i){
            if(arena.mode==Arena.Mode.射击)return;
            var entry=pack.Equipped(i);if(StoryLocked||entry==null||i==slot||Healing||Time.time<stagger)return;
            if(arena.IsPolarity && i<2)
            {
                if(lastGun>=0 && lastGun!=i && Time.time>=stagger){stamina=balance.体力上限;exhausted=false;}
                lastGun=i;
            }
            slot=i;Draw();
        }
        void Draw(){
            SyncGuns();reloadEnd=0;guard=false;equipStart=Time.time;
            equipEnd=equipStart+((dev && dev.FastDraw)?0:Weapon.draw);
            if(outgoing){Destroy(outgoing.gameObject);outgoing=null;}
            if(slot==2)LowerForKnife();
            SetView();
            if(slot==2)WeaponSound("S_KnifeDraw");
            else if(arena.IsPolarity && UsesScorpion(slot))FieldSound("ScorpionDraw",.78f,1f);
            else WeaponSound("S_Draw");
        }
        int Capacity=>CapacityFor(slot);
        public void CycleSample(){if(arena.mode==Arena.Mode.射击)PickupSample((sampleWeapon+1)%3);}
        bool HasReloadReserve => arena.mode == Arena.Mode.经典靶场
            ? classicSpare[slot] > 0
            : UnlimitedReserve || pack.Count((Item)slot) > 0;
        public void Reload(){
            if(arena.mode==Arena.Mode.射击){sampleAmmo[sampleWeapon]=sampleWeapon==0?30:sampleWeapon==1?12:4;WeaponSound("S_Reload");return;}
            if(StoryLocked||reloadEnd>0||Time.time<equipEnd||Healing)return;
            if(!Armed||slot>1){
                if(arena.IsPolarity)
                    Feedback(!Armed ? "请先装备枪械" : "持归零之刃无法换弹（按 1 红枪 / 2 蓝枪）", new Color(1f,.76f,.32f));
                return;
            }
            if(Prologue && !SonnySignals.AllowReload(this))return;
            if(magazine[slot]>=Capacity){Feedback("当前弹匣已满",Color.white);return;}
            if(!HasReloadReserve){
                if(arena.IsPolarity && pack.CountStorage((Item)slot)>0)
                    Notice($"装备区无{(slot==0?"红":"蓝")}备弹 — 按 B 从背包仓储拖入装备区");
                else if(arena.IsPolarity)
                    Feedback((slot==0?"红弹已耗尽":"蓝弹已耗尽")+(Prologue?"（按 3 切刀 / 终端按 F 补弹）":"（按 3 切刀近战）"),Effects.Polar(slot));
                return;
            }
            var sniper=StudioSniper;
            if(sniper!=null && sniper.DeferReload())return;
            Scope=0;pendingReload=slot;
            bool empty=magazine[slot]==0;
            reloadLength=sniper!=null ? Studio.KV5RMotion.ReloadTime(empty) : empty?Weapon.emptyReload:Weapon.reload;
            reloadEnd=Time.time+reloadLength;
            WeaponSound("S_Reload");
        }
        public void Heal(Stack item){
            if(!SonnySignals.Allow(this,"治疗"))return;
            Scope=0;
            if(Healing||item==null||!pack.items.Contains(item)||!pack.Tactical(item)||item.kind!=Item.急救包||health>=balance.生命上限){
                if(!Healing && item!=null && pack.items.Contains(item) && item.kind==Item.急救包 && pack.Tactical(item) && health>=balance.生命上限){
                    PracticedKit=true;
                    Notice("急救演练完成（满血不消耗急救包）");
                    Sound("S_ShieldResonance");
                }
                return;
            }
            healingKit=item;selectedKit=item;healStart=Time.timeAsDouble;healPaid=false;reloadEnd=0;guard=false;
            if(!aidView)aidView=weaponMount.gameObject.AddComponent<FirstPersonAid>();
        }
        Vector2 Look(){if(focusLost || captureFrame==Time.frameCount)return Vector2.zero;var action=A("Look");return action.ReadValue<Vector2>()*(action.activeControl?.device is Gamepad?Time.unscaledDeltaTime*1700:1);}
        void Actions(){
            var mouse=Mouse.current;
            if(dev && dev.InputTick()){guard=false;return;}

            if(cinematic||HarbourWorld.Loading){guard=false;return;}
            if(health<=0)return;
            if(map){CancelModalActions();return;}
            if(arena.IsPolarity&&A("Pack").WasPressedThisFrame()){bag=!bag;tuning=wheel=false;if(bag){CancelModalActions();selectedKit=null;}Lock(!bag);}
            if(A("Cancel").WasPressedThisFrame()){if(wheel){wheel=false;selectedKit=null;}bag=tuning=false;Lock(true);}
            if (!bag) Searching = null;
            if (bag && Searching && A("Use").WasPressedThisFrame()) { bag=false; Searching=null; Lock(true); return; }
            if(bag||tuning){SyncGuns();Scope=0;guard=false;return;}CheckEquippedWeapon();
            if(DebugPlay.Enabled && Keyboard.current!=null && Keyboard.current.cKey.wasPressedThisFrame && !wheel) SetThirdPersonPreview(!ThirdPersonPreview);
            if(arena.IsPolarity&&A("Wheel").WasPressedThisFrame()){
                if(Healing){Feedback("正在急救中（右键可取消）",new Color(1f,.76f,.32f));}
                else{wheel=true;Scope=0;Lock(false);selectedKit=null;GetComponent<HunterHUD>().BeginWheel();}
            }
            if(wheel){GetComponent<HunterHUD>().TrackWheel(Look());if(A("Guard").WasPressedThisFrame()){wheel=false;selectedKit=null;Lock(true);return;}if(A("Wheel").WasReleasedThisFrame()){wheel=false;Lock(true);var kit=selectedKit;selectedKit=null;Heal(kit);}guard=false;return;}
            if(A("Red").WasPressedThisFrame())Select(0);if(A("Blue").WasPressedThisFrame())Select(1);if(A("Knife").WasPressedThisFrame())Select(2);
            if(A("CycleGun").WasPressedThisFrame()) CycleGun();
            else if(arena.IsPolarity && mouse!=null)
            {
                float scrollDelta=mouse.scroll.ReadValue().y;
                if(scrollDelta!=0) CycleGun(scrollDelta<0?1:-1);
            }
            bool interactF = A("Inspect").WasPressedThisFrame() || A("Use").WasPressedThisFrame();
            bool boardedHeli = interactF && SonnySignals.TryBoardHelicopter(this);
            var computer = !boardedHeli && interactF ? MemoryTerminal.Nearby(this) : null;
            if(interactF && !computer && !boardedHeli && arena.TowerGate && arena.TowerGate.InReach(this))
            {
                arena.TowerGate.Insert(this);
                return;
            }
            PassageDoor door = null;
            ColorGate signalDoor = null;
            ArenaObject aimedLoot = null;
            if (!boardedHeli && interactF && !computer) InteractionTargets(out door, out signalDoor, out aimedLoot);
            if (boardedHeli) { }
            else if (computer) computer.Upload(this);
            else if (signalDoor) signalDoor.Submit(this);
            else if (door) door.TryOpen(this);
            else if (interactF && !aimedLoot && CanInspectUTL && Time.time>=inspecting && Time.time>=NextShotTime(slot))
                inspecting=Time.time+bayonet.InspectDuration;
            if(arena.mode==Arena.Mode.经典靶场){
                if(mouse!=null&&mouse.scroll.ReadValue().y!=0)Select((slot+(mouse.scroll.ReadValue().y>0?2:1))%3);
                if(interactF && !door && !computer && !signalDoor && !aimedLoot && !bayonet.UsesCharacter)inspecting=Time.time+1.4f;
                if(CanGuardInput && A("Guard").WasPressedThisFrame()&&Time.time>=equipEnd){if(slot==1){suppressed=!suppressed;equipEnd=Time.time+1.1f;equipStart=Time.time;WeaponSound("S_Draw");}else if(slot==2)Fire(true);}
            }
            if(DebugPlay.Enabled && A("NextWave").WasPressedThisFrame()&&arena.IsPolarity)arena.NextWave();
            if(A("Reload").WasPressedThisFrame())Reload();
            if(!(dev && dev.Flying) && aimedLoot){aimedLoot.Use(this);if(bag)return;}
            if(DebugPlay.Enabled)
            {
                if(A("Mode1").WasPressedThisFrame())arena.SetMode(0);
                if(A("Mode2").WasPressedThisFrame())arena.SetMode(1);
                if(A("Mode3").WasPressedThisFrame())arena.SetMode(2);
            }
            bool guardPressed = CanGuardInput && A("Guard").WasPressedThisFrame();
            bool wasHealing = Healing;
            if(wasHealing && guardPressed)CancelHeal();
            if(guardPressed)
            {
                if(arena.IsPolarity && Armed)
                {
                    if(slot==2 && !wasHealing && Time.time>=equipEnd)
                        Feedback("持归零之刃无法举盾（按 1/2 切枪）", new Color(1f,.76f,.32f));
                    else if(slot<2 && !IsMarksman(slot))
                    {
                        if(Broken) Feedback($"护盾过载恢复中（{broken-Time.time:0.0} 秒）", new Color(1f,.52f,.24f));
                        else if(reloadEnd>0 && Time.time>=equipEnd && !wasHealing) reloadEnd=0;
                    }
                }
                if(!wasHealing && StudioSniper==null) CycleScope();
            }
            guard=CanGuardInput&&Armed&&arena.IsPolarity&&slot<2&&!IsMarksman(slot)&&A("Guard").IsPressed()&&Time.time>=broken&&Time.time>=equipEnd&&!Healing&&reloadEnd==0
                && (!Prologue || SonnySignals.Allow(this,"红盾"));
            if (bayonet.UsesCharacter && (guard || Healing || ThirdPersonPreview)) inspecting=0;
            var sniper=StudioSniper;
            bool fire=CanFireInput && A("Fire").WasPressedThisFrame();
            if(sniper!=null)sniper.Input(fire);
            else
            {
                if(fire && reloadEnd>0 && slot<2 && magazine[slot]>0 && !Healing && Time.time>=equipEnd) reloadEnd=0;
                if(fire || (Automatic && CanFireInput && A("Fire").IsPressed()))Fire();
            }
            var delta=Look()*(.09f*sensitivity/(sniper?.LookScale ?? Magnification));transform.Rotate(0,delta.x,0);pitch=Mathf.Clamp(pitch-delta.y,-85,85);
        }
        public void Fire(bool heavy=false)
        {
            if(StudioSniper?.Cycling==true)return;
            float nextReady = arena.mode == Arena.Mode.射击 ? sampleNextShot : NextShotTime(slot);
            if(StoryLocked||Time.time<stagger||!Armed||guard||Healing||reloadEnd>0||Time.time<equipEnd||Time.time<nextReady||arena.mode==Arena.Mode.恐怖||arena.mode==Arena.Mode.基础)return;
            if(arena.mode==Arena.Mode.射击){
                if(sampleAmmo[sampleWeapon]<=0){NotifyEmpty();return;}sampleAmmo[sampleWeapon]--;sampleNextShot=Time.time+(sampleWeapon==0?.12f:.3f);WeaponFired?.Invoke();
                ShotVisual(eye.transform.position+eye.transform.forward*60);
                if(sampleWeapon==2)
                {
                    SampleGrenade.Throw(eye.transform.position+eye.transform.forward*.55f,eye.transform.forward,this);
                    WeaponSound("S_Rifle");
                    return;
                }
                if(Physics.Raycast(eye.transform.position,eye.transform.forward,out var hit,180,ShotMask,QueryTriggerInteraction.Ignore))
                {
                    ImpactPrint.Apply(this,hit,false);
                    if(HitBarrier(hit,null,false)){recoil=.055f;WeaponSound(sampleWeapon==0?"S_Rifle":"S_Pistol");return;}
                    if(arena.localMatch && arena.localMatch.DamageGuest(hit.collider,0,30))return;
                    var npc=hit.collider.GetComponentInParent<Monster>();
                    if(npc)HitSample(npc,hit.collider,hit.point,sampleWeapon==0?30:38,2);
                    var target=hit.collider.GetComponentInParent<ArenaObject>();
                    if(target)target.TargetHit(35,this,hit.point);
                }
                recoil=.055f;WeaponSound(sampleWeapon==0?"S_Rifle":"S_Pistol");return;
            }
            inspecting=0;bool blade=slot==2;
            if(!blade && magazine[slot]<=0){
                // 一次扣扳机只提示一次，持续按住时仍能接收新备弹并自动换弹。
                bool notify=NotifyEmpty();
                if(!Automatic)SetNextShotTime(slot,Time.time+.28f);
                if(HasReloadReserve) Reload();
                else if(!notify) return;
                else if(arena.IsPolarity && pack.CountStorage((Item)slot)>0)
                    Notice($"装备区{(slot==0?"红弹":"蓝弹")}已空 — 按 B 将背包仓储弹药拖入装备区");
                else if(arena.IsPolarity)
                    Feedback((slot==0?"红弹已耗尽":"蓝弹已耗尽")+(Prologue?"（按 3 切刀 / 终端按 F 补弹）":"（按 3 切刀近战）"),Effects.Polar(slot));
                return;
            }
            if(!blade){magazine[slot]--;SaveRounds(slot);spent[slot]++;fired++;WeaponFired?.Invoke();}
            else WeaponFired?.Invoke();
            var round=Weapon;float hitDamage=arena.mode==Arena.Mode.经典靶场?(blade?(heavy?100:50):slot==0?36:26):round.damage;SetNextShotTime(slot,Time.time+60/Mathf.Max(1,Classic&&slot==0?600:round.rpm));
            if(blade)
            {
                WeaponSound(bayonet.Attack(heavy));
                // The FPP cuts reach the aim line at different points in their arcs.
                // Keep the original timing on all other rigs, including third person.
                if (!ThirdPersonPreview && bayonet.ContactDelay > 0)
                {
                    knifeContactAt = Time.time + bayonet.ContactDelay;
                    return;
                }
            }
            else if(Classic)WeaponSound(slot==0?"S_Rifle":suppressed?"S_Suppressed":"S_Pistol");
            else if(IsCarbine(slot))WeaponSound("S_Rifle");
            else if(IsMarksman(slot))FieldSound("Marksman",1,slot==0?.97f:1.04f);
            else if(UsesOrb(slot))Sound("S_CoreChime",slot==0?.92f:1.12f);
            else if(UsesScorpion(slot))FieldSound(slot==0?"ScorpionRed":"ScorpionBlue",.76f,Random.Range(.96f,1.05f));
            else if(slot==0){WeaponSound(redAlternate?"S_RedAlt":"S_Pistol");redAlternate=!redAlternate;}
            else{WeaponSound(blueAlternate?"S_BlueAlt":"S_BluePistol");blueAlternate=!blueAlternate;}
            recoil=round.recoil>0?round.recoil:.055f;
            if (UsesOrb(slot)) { MassOrb.Fire(this); return; }
            CastWeaponRay(blade, round, hitDamage);
        }
        static bool IsWeaponTriggerTarget(Collider col)
        {
            if(col.TryGetComponent<NyxTarget>(out _))return true;
            var bolt = col.GetComponentInParent<EnemyBolt>();
            if (bolt) return bolt.kind == Shot.机械鼠 || bolt.kind == Shot.空中追踪 || bolt.kind == Shot.直线;
            if (col.GetComponentInParent<Monster>() || col.GetComponentInParent<ColorSwitch>() ||
                col.GetComponentInParent<BreakableBarrier>() || col.GetComponentInParent<TrafficCarMonster>())
                return true;
            var prop = col.GetComponentInParent<ArenaObject>();
            if (prop && prop.类型 == Role.靶子) return true;
            return TrafficNexus.Instance && col.transform.IsChildOf(TrafficNexus.Instance.transform);
        }
        internal void ResolveOrbOriginAndDirection(float range, int colorSlot, out Vector3 origin, out Vector3 direction)
        {
            Vector3 camOrigin = eye.transform.position;
            Vector3 camDir = eye.transform.forward;
            Vector3 charOrigin = transform.position + Vector3.up * Mathf.Lerp(1.48f, .94f, crouch);
            Vector3 aimPoint = camOrigin + camDir * range;
            float bestDist = range;
            foreach (var aimHit in Physics.RaycastAll(camOrigin, camDir, range, ShotMask, QueryTriggerInteraction.Collide).OrderBy(h => h.distance))
            {
                if (aimHit.transform.IsChildOf(transform) || arena && arena.IsDeckBoundary(aimHit.collider)) continue;
                if (Vector3.Dot(aimHit.point - charOrigin, camDir) <= 0f) continue;
                if (aimHit.collider.isTrigger)
                {
                    var aimBolt = aimHit.collider.GetComponentInParent<EnemyBolt>();
                    if (aimBolt) { if (aimBolt.kind != Shot.机械鼠 || aimBolt.polarity != colorSlot) continue; }
                    else if (!IsWeaponTriggerTarget(aimHit.collider)) continue;
                }
                aimPoint = aimHit.point;
                bestDist = aimHit.distance;
                break;
            }
            if (arena)
            {
                MassOrb[] candidates = { arena.ActiveMassOrb, arena.FlyingMassOrbs[1 - Mathf.Clamp(colorSlot, 0, 1)] };
                foreach (var orb in candidates)
                {
                    if (!orb || orb.ColorSlot == colorSlot) continue;
                    Vector3 toOrb = orb.transform.position - camOrigin;
                    float proj = Vector3.Dot(toOrb, camDir);
                    if (proj <= 0f || proj >= bestDist || Vector3.Dot(orb.transform.position - charOrigin, camDir) <= 0f) continue;
                    Vector3 closestOnRay = camOrigin + camDir * proj;
                    if ((orb.transform.position - closestOnRay).sqrMagnitude <= .75f * .75f)
                    {
                        aimPoint = orb.transform.position;
                        bestDist = proj;
                    }
                }
            }
            origin = charOrigin;
            Vector3 toAim = aimPoint - charOrigin;
            direction = toAim.sqrMagnitude > .0001f ? toAim.normalized : camDir;
        }
        void CastWeaponRay(bool blade, WeaponSettings round, float hitDamage)
        {
            var direction=ShotDirection();
            float range = blade ? (ThirdPersonPreview ? 2.45f : 2.25f) : (IsMarksman(slot) ? Mathf.Max(240f, round.dropEnd) : 160f);
            Vector3 origin = eye.transform.position;
            if (ThirdPersonPreview && (blade || Scope == 0))
            {
                Vector3 charOrigin = transform.position + Vector3.up * Mathf.Lerp(blade ? 1.42f : 1.48f, blade ? .92f : .94f, crouch);
                if (!blade)
                {
                    Vector3 aimPoint = origin + direction * range;
                    foreach (var aimHit in Physics.RaycastAll(origin, direction, range, ShotMask, QueryTriggerInteraction.Collide).OrderBy(h => h.distance))
                    {
                        if (aimHit.transform.IsChildOf(transform) || arena && arena.IsDeckBoundary(aimHit.collider)) continue;
                        if (Vector3.Dot(aimHit.point - charOrigin, direction) <= 0f) continue;
                        if (aimHit.collider.isTrigger)
                        {
                            var aimBolt = aimHit.collider.GetComponentInParent<EnemyBolt>();
                            if (aimBolt) { if (aimBolt.kind != Shot.机械鼠) continue; }
                            else if (!IsWeaponTriggerTarget(aimHit.collider)) continue;
                        }
                        aimPoint = aimHit.point;
                        break;
                    }
                    Vector3 toAim = aimPoint - charOrigin;
                    if (toAim.sqrMagnitude > .0001f) direction = toAim.normalized;
                }
                origin = charOrigin;
            }
            var rayHits=Physics.RaycastAll(origin,direction,range,ShotMask,QueryTriggerInteraction.Collide);
            var endpoint=origin+direction*(IsMarksman(slot)?Mathf.Min(range,200f):90f);
            Shot? passedWhiteKind = null;
            int prevFeedbackVersion = feedbackVersion;
            foreach(var hit in rayHits.OrderBy(h=>h.distance)){
                if(hit.transform.IsChildOf(transform) || arena && arena.IsDeckBoundary(hit.collider))continue;
                if(hit.collider.isTrigger){
                    var triggerBolt = hit.collider.GetComponentInParent<EnemyBolt>();
                    if(triggerBolt){
                        if(blade)continue;
                        if(triggerBolt.kind==Shot.空中追踪||triggerBolt.kind==Shot.直线){passedWhiteKind??=triggerBolt.kind;continue;}
                        if(triggerBolt.kind!=Shot.机械鼠)continue;
                    }
                    else if(!IsWeaponTriggerTarget(hit.collider))continue;
                }
                endpoint=hit.point;
                ResolveWeaponHit(hit, slot, blade, round, hitDamage, hit.distance);
                break;
            }
            if(!blade && passedWhiteKind.HasValue && feedbackVersion==prevFeedbackVersion)
                Feedback(passedWhiteKind.Value==Shot.直线?"白色直线弹不可击落（举盾格挡）":"白色追踪弹不可击落（举盾格挡）", Color.white);
            if(!blade)ShotVisual(endpoint);
        }
        internal void HitSample(Monster target, Collider part, Vector3 point, float damage, float multiplier)
        {
            float before = target.health;
            bool core = target.Hit(part, 0, damage, multiplier);
            ReportDamage(target.transform, point, before - target.health, core, target.health <= 0);
        }

        void ResolveWeaponHit(RaycastHit hit, int color, bool blade, WeaponSettings round, float hitDamage, float distance)
        {
            ImpactPrint.Apply(this,hit,blade,bayonet.CutAngle);
            GateColor? gun = !blade && arena.IsPolarity ? (GateColor?)color : null;
            float scaledDamage = blade ? hitDamage : hitDamage * Mathf.Lerp(1, round.minDamage, Mathf.InverseLerp(round.dropStart, round.dropEnd, distance));
            if(arena.Nyx && hit.collider.TryGetComponent<NyxTarget>(out var seal) && seal.owner==arena.Nyx)
            {
                contactPoint=hit.point;
                // 锁环和蓄能眼只影响机关进度，核心只统计本阶段实际扣血。
                float before=arena.Nyx.Life;
                if(arena.Nyx.Strike(seal,blade?2:color,scaledDamage,this) && arena.Nyx.Life<before)
                    ReportDamage(seal.transform,hit.point,before-arena.Nyx.Life,true,arena.Nyx.Life<=0);
                return;
            }
            if (arena.Whale && hit.collider.transform.IsChildOf(arena.Whale.transform))
            {
                float before=arena.Whale.Life;
                bool pod=arena.Whale.IsPod(hit.collider);
                confirmed=arena.Whale.StrikeAt(hit.collider,blade?2:color,scaledDamage,hit.point);
                critical=arena.Whale.Life<before;
                contactPoint=hit.point;
                attackTime=Time.time;
                if(confirmed)
                {
                    hits++;
                    damageDealt+=before-arena.Whale.Life;
                    if(pod) StudioRange.Mechanical(this)?.StrikePart(hit.point, hit.normal,
                        hit.collider.enabled ? StudioRange.Result.Body : StudioRange.Result.Destroyed);
                    else FieldSound(critical?"Head":"Body",.75f);
                }
                return;
            }
            if (TrafficNexus.Instance && TrafficNexus.Instance.Strike(hit,color,blade,scaledDamage,this)) return;
            if (HitBarrier(hit,gun,blade)) return;
            var button = hit.collider.GetComponentInParent<ColorSwitch>();
            if (button)
            {
                if (!blade && arena.IsPolarity)
                {
                    bool opened = button.Shoot(color);
                    var tint = Effects.Polar((int)button.颜色);
                    Feedback(opened ? "机关已触发" : color != (int)button.颜色 ? $"按钮颜色不匹配（需{(button.颜色 == GateColor.红色 ? "红枪 1" : "蓝枪 2")}）" : "机关正在运行或未绑定", tint);
                }
                else if (blade && arena.IsPolarity)
                {
                    Feedback($"请用{(button.颜色 == GateColor.红色 ? "红枪（按 1）" : "蓝枪（按 2）")}射击按钮", Effects.Polar((int)button.颜色));
                }
                return;
            }
            var gate = hit.collider.GetComponentInParent<ColorGate>();
            if (gate && arena.IsPolarity)
            {
                Feedback($"请用{(gate.颜色 == GateColor.红色 ? "红枪（按 1）" : "蓝枪（按 2）")}射击同色按钮开门", Effects.Polar((int)gate.颜色));
                return;
            }
            var bolt = hit.collider.GetComponentInParent<EnemyBolt>();
            if (bolt)
            {
                if (blade) return;
                if (bolt.Intercept(color)) Feedback("投射物已击落", Effects.Polar(color));
                else if (bolt.kind is Shot.空中追踪 or Shot.直线)
                    Feedback(bolt.kind == Shot.直线 ? "白色直线弹不可击落（举盾格挡）" : "白色追踪弹不可击落（举盾格挡）", Color.white);
                else if (bolt.kind == Shot.机械鼠 && bolt.polarity != color)
                {
                    RecordDeflect(hit.point, bolt.polarity == 0 ? "红机械鼠仅受红枪击落（按 1 切换）" : "蓝机械鼠仅受蓝枪击落（按 2 切换）");
                    StudioRange.Mechanical(this)?.StrikePart(hit.point, hit.normal, StudioRange.Result.Deflected);
                }
                return;
            }
            var loose=hit.collider.GetComponentInParent<HarbourBreakable>();if(loose){loose.Shot(eye.transform.forward,hit.point,hitDamage);if(!blade)FieldSound("Impact",.6f);return;}
            // 延迟命中的质量球不能借用切换后的枪械反馈。
            bool standardShot = !blade && HasStudioWeapon && round == Weapon;
            bool campaignShot = standardShot && combatImpact && !ThirdPersonPreview;
            var traffic=hit.collider.GetComponentInParent<TrafficCarMonster>();
            if(traffic){
                if(traffic.Dead) return;
                if(!blade && arena.IsPolarity){
                    float dealt=scaledDamage, oldLife=traffic.生命;
                    bool hurt=traffic.Hit(color,dealt,hit.point);
                    if (campaignShot) combatImpact.StrikeVehicle(hit, hurt, traffic.Dead);
                    attackTime=Time.time;contactPoint=hit.point;critical=false;confirmed=hurt;
                    if(hurt){
                        ReportDamage(traffic.transform, hit.point, oldLife-traffic.生命, false, traffic.Dead);
                        hits++;damageDealt+=dealt;recent.Enqueue((Time.time,dealt));
                        if(traffic.Dead){kills++;Feedback(traffic.极性==0?"红车已爆毁 · 掉落物资":"蓝车已爆毁 · 掉落物资",Effects.Polar(color));}
                        else Feedback($"击中{(traffic.极性==0?"红":"蓝")}车　{traffic.生命:0}/{traffic.最大生命:0}",Effects.Polar(color));
                        if (!campaignShot) FieldSound("Body",.72f);
                    }else{
                        deflected++;Feedback("异色弹开",new Color(1,.72f,.24f));
                    }
                }
                else if(blade && arena.IsPolarity && !traffic.Dead)
                {
                    Feedback($"近战无法击穿装甲，请用{(traffic.极性==0?"红枪":"蓝枪")}射击",Effects.Polar(traffic.极性));
                }
                return;
            }
            var enemy=hit.collider.GetComponentInParent<Monster>();if(enemy){
                if(!SonnySignals.Allow(this,"守卫"))return;
                if(enemy.P15Final)enemy.FurnaceImpact=hit.point;
                var mechanical = enemy.MechanicalWreck ? StudioRange.Mechanical(this) : null;
                bool useImpact = mechanical || (campaignShot && enemy.Ordinary && !enemy.dummy);
                float oldHP = enemy.health;
                bool wasImmune = enemy.Changing || enemy.polarity == 2;
                bool core = enemy.Hit(hit.collider, color, scaledDamage, round.headshot, useImpact);
                float dealt = oldHP - enemy.health;
                attackTime=Time.time;contactPoint=hit.point;critical=core&&dealt>0;confirmed=dealt>0;
                var impacts = mechanical ? mechanical : useImpact ? combatImpact : rangePreview;
                bool studioHit = (mechanical || standardShot) && impacts &&
                    impacts.Strike(enemy, hit, dealt, critical, !wasImmune && enemy.polarity != color);
                if(confirmed){
                    ReportDamage(enemy.transform, hit.point, dealt, critical, enemy.health <= 0);
                    if(!blade)hits++;damageDealt+=dealt;recent.Enqueue((Time.time,dealt));
                    if(enemy.firstDamage<0)enemy.firstDamage=Time.time;
                    if(enemy.health<=0){kills++;lastTTK=Time.time-enemy.firstDamage;}
                    Feedback(critical?(enemy.Major?$"核心暴击　{dealt:0}":enemy.health<=0?"爆头击杀":"爆头"):"同色穿透",critical?new Color(1,.76f,.24f):Effects.Polar(color));

                    if(!studioHit)FieldSound(critical?"Head":"Body",critical?.82f:.68f);
                }else{
                    bool bounced=!enemy.Major&&enemy.polarity!=color&&!blade&&!wasImmune;
                    if(bounced)deflected++;Feedback(bounced?"异色弹开":"免疫 · IMMUNE",bounced?new Color(1,.72f,.24f):Color.gray);
                }return;}
            if (campaignShot) combatImpact.Backstop(hit);
            else if (standardShot && rangePreview) rangePreview.Backstop(hit);
            var prop=hit.collider.GetComponentInParent<ArenaObject>();if(prop&&prop.类型==Role.靶子){if(prop.TargetHit(hitDamage,this,hit.point))targetsCleared++;confirmed=true;critical=false;attackTime=Time.time;Feedback("命中靶标",Color.white);}return;
        }
        bool HitBarrier(RaycastHit hit,GateColor? gun,bool blade)
        {
            var obstacle=hit.collider.GetComponentInParent<BreakableBarrier>();
            if(!obstacle)return false;
            if(!SonnySignals.AllowBarrier(obstacle))return true;
            bool accepted=obstacle.Strike(gun);
            if(!blade)FieldSound("Impact",.72f);
            Color tint=obstacle.颜色==BarrierColor.黑色?Color.gray:Effects.Polar(obstacle.颜色==BarrierColor.红色?0:1);
            string need = obstacle.颜色==BarrierColor.黑色 ? "需要归零之刃（按 3 挥刀）" : obstacle.颜色==BarrierColor.红色 ? "需要红色枪械（按 1 切换）" : "需要蓝色枪械（按 2 切换）";
            Feedback(accepted?(obstacle.Remaining==0?"障碍物已击破":$"障碍物剩余 {obstacle.Remaining} 击"):need,tint);

            return true;
        }
        public void Hit(float damage,int color,Shot shot,Vector3 dir)
        {
            if(tuning || FurnaceCamera || Reconstructing || health<=0)return;
            incoming++;incomingDir=dir;defenseTime=Time.time;defenseColor=shot==Shot.空中追踪||shot==Shot.直线||color<0?Color.white:Effects.Polar(color);absorbed=false;
            Vector3 flatIn=new Vector3(-dir.x,0f,-dir.z);
            float halfArc=balance.正面防护角度*.5f;
            bool horizontalFront=flatIn.sqrMagnitude>1e-6f?Vector3.Angle(transform.forward,flatIn)<=halfArc:shot==Shot.领域;
            bool viewFront=shot!=Shot.领域&&eye&&dir.sqrMagnitude>1e-6f&&Vector3.Angle(eye.transform.forward,-dir)<=halfArc;
            bool front=horizontalFront||viewFront;
            bool guarding=guard&&slot<2&&!IsMarksman(slot);
            if(guarding&&front&&shot!=Shot.机械鼠&&shot!=Shot.近战){
                float cost=shot==Shot.领域?70:shot==Shot.直线?balance.直线弹消耗:balance.追踪弹消耗;
                bool match=shot==Shot.直线||shot==Shot.空中追踪||slot==color;bool enough=stamina>=cost;
                stamina=match?Mathf.Max(0,stamina-cost):0;
                if(dev && dev.InfiniteStamina)stamina=balance.体力上限;
                if(stamina<=0){broken=Time.time+balance.破盾时长;guard=false;}
                if(match&&(shot!=Shot.领域||enough)){blocks++;absorbed=true;
                    Feedback(Broken?"护盾耗尽":"已格挡",defenseColor);
                    GuardRipple(dir);ShieldParryAudio();return;}
            }
            if(shot==Shot.领域)Sound("S_FieldOverload");
            string hitFeedback=shot==Shot.领域?"力场过载"
                :guarding&&shot==Shot.机械鼠?"机械鼠穿盾（用同色枪击落）"
                :guarding&&!front&&shot!=Shot.近战?"侧面受击（护盾仅防正面）"
                :"玩家受击";
            Feedback(hitFeedback,defenseColor);
            if(dev && dev.God)return;
            health=Mathf.Max(0,health-damage);if(Healing&&damage>balance.打断伤害)CancelHeal();
            if(shot==Shot.领域){stamina=0;guard=false;stagger=Time.time+1.5f;broken=Time.time+balance.破盾时长;Scope=0;if(wheel){wheel=false;selectedKit=null;if(!Frozen)Lock(true);}}
            Sound("S_Hit");if(health==0)BeginRecovery();
        }
        void Update(){
            if(aidView)aidView.RestoreSupport();
            UpdateCursor();
            if(health<=0 || Reconstructing){AdvanceRecovery();return;}
            RetrySupplies();
            if(playerMenu && playerMenu.MenuInput())return;
            if(DebugPanelInput())return;
            if(FurnaceCamera)return;
            var trigger=A("Fire");
            if(!trigger.IsPressed() || trigger.WasPressedThisFrame())dryFireNotified=false;
            if(StoryLocked){knifeContactAt = -1f;return;}
            bool editingView = FramingInput();
            if(!editingView && DriveTick()){knifeContactAt = -1f;return;}
            if(bag||tuning||map)CancelModalActions();
            if(reloadEnd>0&&Time.time>=reloadEnd){
                int added=0;
                if(arena.mode==Arena.Mode.经典靶场){added=Mathf.Min(CapacityFor(pendingReload)-magazine[pendingReload],classicSpare[pendingReload]);classicSpare[pendingReload]-=added;magazine[pendingReload]+=added;}
                else if(arena.IsPolarity && pack.Equipped(pendingReload)==null){reloadEnd=0;}
                else
                {
                    int need=Mathf.Max(0,CapacityFor(pendingReload)-magazine[pendingReload]);
                    added=UnlimitedReserve ? need : pack.Spend((Item)pendingReload,need);
                    magazine[pendingReload]+=added;
                }
                if(reloadEnd>0 && added>0){SaveRounds(pendingReload);Reloaded=true;}
                reloadEnd=0;
            }
            if(Healing)
            {
                float elapsed=HealFraction;
                if(elapsed>=HealPayment && !healPaid && healingKit!=null && pack.items.Remove(healingKit))
                {
                    health=Mathf.Min(balance.生命上限,health+balance.治疗量);
                    healPaid=true;PracticedKit=true;
                    if(selectedKit==healingKit)selectedKit=null;
                }
                if(elapsed>=1){healStart=-100;healingKit=null;if(!wheel)selectedKit=null;}
            }
            if(wheel && (Time.time<stagger || editingView || Frozen)){wheel=false;selectedKit=null;if(!Frozen && !editingView)Lock(true);}
            if(!editingView && Time.time>=stagger)Actions();
            // Firing can hand the camera to the boss before this Update finishes.
            if(FurnaceCamera)return;
            if (knifeContactAt >= 0)
            {
                if (Time.time < stagger || editingView || Frozen || wheel || !held || slot != 2 || !Armed || guard || Healing || ThirdPersonPreview || Driving)
                    knifeContactAt = -1f;
                else if (Time.time >= knifeContactAt)
                {
                    knifeContactAt = -1f;
                    var knifeSettings = Weapon;
                    recoil = knifeSettings.recoil > 0 ? knifeSettings.recoil : .055f;
                    CastWeaponRay(true, knifeSettings, knifeSettings.damage);
                }
            }
            if(!motor)return;
            if(!editingView && !Frozen && !(dev && dev.Popup)) Move();
            else { ResetSlide(); LocalMoveVelocity = Vector3.zero; }
            if(Reconstructing)return;
            recoil=Mathf.MoveTowards(recoil,0,Time.deltaTime*.3f);
            float lift=equipEnd>Time.time?Mathf.Clamp01((equipEnd-Time.time)/Mathf.Max(.02f,equipEnd-equipStart)):0;
            if(outgoing){
                float t=Mathf.Clamp01((Time.time-equipStart)/outgoingTime);
                outgoing.localPosition=outgoingStart+Vector3.down*(.46f*t*t);
                outgoing.localRotation=outgoingRotation*Quaternion.Euler(32*t,0,8*t);
                if(t>=1 || ThirdPersonPreview){Destroy(outgoing.gameObject);outgoing=null;}
            }
            bool knife=slot==2 && arena.mode!=Arena.Mode.射击;
            float gunLift=knife?0:lift;
            // The character rigs already animate in camera space.
            bool cameraRig=orchid || bayonet.UsesCharacter;
            weaponMount.localPosition=cameraRig ? Vector3.down*(gunLift*.18f) :
                new Vector3(.16f,-.19f-gunLift*.4f-(reloadEnd>0?.12f:0),.34f-recoil);
            weaponMount.localRotation=Quaternion.Euler(gunLift*(cameraRig?14f:34f),0,cameraRig ? 0 : Mathf.Sin(sway)*1.4f);
            if(held){var silencer=held.transform.Find("SM_USP_Suppressor");if(silencer)silencer.gameObject.SetActive(suppressed);
                float remaining=Mathf.Clamp01((inspecting-Time.time)/bayonet.InspectDuration);
                if(!bayonet.UsesCharacter){
                    float inspect=Mathf.Sin(remaining*Mathf.PI);
                    weaponMount.localRotation*=Quaternion.Euler(-15*inspect,40*inspect,24*inspect);
                }
                if(knife)bayonet.Apply(this,weaponMount,lift,1-remaining);}
            if(arena.IsPolarity){
                // The baked block already positions both arms in the camera frame.
                guardPose=bayonet.UsesClips ? 0 : Mathf.MoveTowards(guardPose,guard?1:0,Time.deltaTime*(guard?18.2f:11.1f));
                float reloadPose=ReloadFraction<0?0:Mathf.Sin(Mathf.PI*ReloadFraction);
                float mountDrop=cameraRig?(guardPose*.12f+reloadPose*.04f):(guardPose*.24f+reloadPose*.06f);
                weaponMount.localPosition+=Vector3.down*mountDrop;
                weaponMount.localRotation*=Quaternion.Euler(18*guardPose+reloadPose*12,0,guardPose*21+reloadPose*24);
                eye.fieldOfView=HarbourFov(BaseFov);
            }
            if (weaponMount) weaponMount.gameObject.SetActive(!ThirdPersonPreview && Scope==0);
            if(aidView && Healing)aidView.Equip(held);
            slideLean = Mathf.MoveTowards(slideLean, Sliding ? 1f : 0f, Time.deltaTime * 7);
            UpdateCameraTransform();
        }
        void UpdateCameraTransform()
        {
            if (!ThirdPersonPreview || Scope > 0)
            {
                eye.transform.localPosition = Vector3.up * (motor.height - .14f + stepLag);
                eye.transform.localRotation = Quaternion.Euler(pitch - recoil * 24, 0, HasStudioWeapon ? 0 : -3f * slideLean);
                return;
            }

            Quaternion aimRot = Quaternion.Euler(pitch, 0f, -2.5f * slideLean);
            Vector3 pivotLocal = Vector3.up * Mathf.Lerp(1.48f, 0.94f, crouch);
            Vector3 desiredLocal = pivotLocal + aimRot * new Vector3(0.42f, 0.08f, -2.55f);

            Vector3 pivotWorld = transform.TransformPoint(pivotLocal);
            Vector3 desiredWorld = transform.TransformPoint(desiredLocal);
            Vector3 toCam = desiredWorld - pivotWorld;
            float maxDist = toCam.magnitude;
            Vector3 finalWorld = desiredWorld;

            if (maxDist > 0.05f)
            {
                Vector3 dir = toCam / maxDist;
                float closest = maxDist;
                foreach (var hit in Physics.SphereCastAll(pivotWorld, 0.16f, dir, maxDist, -1, QueryTriggerInteraction.Ignore))
                {
                    if (hit.transform.IsChildOf(transform)) continue;
                    if (hit.distance < closest) closest = hit.distance;
                }
                finalWorld = pivotWorld + dir * Mathf.Max(0.35f, closest - 0.05f);
            }

            eye.transform.position = finalWorld;
            eye.transform.localRotation = aimRot;
        }
        public void Launch(ArenaObject target,float time,float height){
            if(Reconstructing || health<=0 || (dev && dev.Flying))return;
            RestoreFlight();vertical=Mathf.Sqrt(2*18*Mathf.Max(.5f,height));Jumped?.Invoke();FieldSound("Jump",.75f);if(!target)return;
            var diff=target.transform.position-transform.position;time=Mathf.Max(time,new Vector2(diff.x,diff.z).magnitude/11.5f,Mathf.Sqrt(2*Mathf.Abs(diff.y)/18)+.48f);
            launchFrom=transform.position;flightTarget=target.transform.position+Vector3.up*.025f;flightStart=Time.time;flightTime=time;flight=new Vector3(diff.x,0,diff.z)/time;vertical=diff.y/time+9*time;flightEnd=Time.time+time;landing=target;
            ignored=arena.objects.Where(o=>o&&o.类型==Role.弹射浮台).SelectMany(o=>o.GetComponentsInChildren<Collider>()).ToArray();
            foreach(var c in ignored)if(c&&c.enabled)Physics.IgnoreCollision(motor,c,true);
        }
        const float SprintTapSeconds = .30f;
        float sprintPressedAt = -1;
        bool tapMayToggle, wasSprintRequested;

        bool WantsSprint(float forward, bool grounded)
        {
            var sprintAction = A("Sprint");
            bool canAdvance = forward > .1f && !exhausted;
            if (!canAdvance) tapMayToggle = false;
            if (exhausted || (grounded && forward <= .1f)) sprintToggled = false;
            if (sprintAction.WasPressedThisFrame())
            {
                sprintPressedAt = Time.unscaledTime;
                tapMayToggle = canAdvance;
            }
            if (sprintAction.WasReleasedThisFrame())
            {
                if (tapMayToggle && sprintPressedAt >= 0 && Time.unscaledTime - sprintPressedAt < SprintTapSeconds)
                    sprintToggled = !sprintToggled;
                tapMayToggle = false;
            }
            return canAdvance && (sprintToggled || sprintAction.IsPressed());
        }

        void ResetSlide() { Sliding = wasSprinting = sprintToggled = carryingSlide = airSprint = false; tapMayToggle = wasSprintRequested = false; slideCoyoteUntil = slideBufferUntil = 0; }
        void RestoreFlight(){dashRemaining=0;currentSurface=null;ResetSlide();if(ignored!=null&&motor)foreach(var c in ignored)if(c&&c.enabled)Physics.IgnoreCollision(motor,c,false);ignored=null;landing=null;flightEnd=0;}
        Vector3 SlideVelocity(float duration,float endSpeed)
        {
            float t = Mathf.Clamp01((Time.time-slideBegan)/duration);
            return slideDirection * Mathf.Lerp(balance.滑铲初速,endSpeed,Mathf.SmoothStep(0,1,t));
        }
        void Move(){
            if(dev && dev.Flying){
                ResetSlide();
                if(!wheel)dev.Fly(A("Move").ReadValue<Vector2>(),A("Jump").IsPressed(),A("Crouch").IsPressed(),A("Sprint").IsPressed());
                return;
            }

            var axis=wheel?Vector2.zero:A("Move").ReadValue<Vector2>();
            var wish=transform.TransformDirection(new Vector3(axis.x,0,axis.y).normalized);
            bool grounded = Grounded;
            CheckFall(grounded);
            var speeds=slot==2?balance.持刀走跑蹲:balance.持枪走跑蹲;
            bool wasOnSurface = currentSurface;
            bool onSurface = DetectSlideSurface(axis.x);
            if (wasOnSurface && !onSurface)
            {
                if (Sliding && !grounded && Time.time <= coyoteUntil)
                {
                    slideCoyoteUntil = coyoteUntil;
                    slideCoyoteVelocity = new Vector3(surfaceVelocity.x, 0f, surfaceVelocity.z);
                }
                Sliding = false;
            }
            bool sighting=WantsStudioAim;
            if (wheel || sighting) { if (grounded) sprintToggled = false; tapMayToggle = false; }
            bool sprintRequested = !wheel && !sighting && WantsSprint(axis.y, grounded);
            bool sprintStart = sprintRequested && !wasSprintRequested;
            wasSprintRequested = sprintRequested;
            if (!grounded && !sprintRequested) airSprint = false;
            if(grounded && vertical <= 0) { carryingSlide = false; slideCoyoteUntil = 0; }
            bool slideAllowedBase = vertical <= 0 && !landing && Time.time >= flightEnd &&
                Time.time >= stagger && !guard && !Healing;
            bool canSlide = grounded && slideAllowedBase;
            float duration = Mathf.Max(.05f, balance.滑铲时长);
            if (onSurface) { Sliding = true; sprintToggled = false; slideCoyoteUntil = 0; }
            else if (Sliding && (!canSlide || Time.time >= slideBegan + duration))
            {
                if (!grounded && slideAllowedBase && Time.time < slideBegan + duration && Time.time <= coyoteUntil)
                {
                    slideCoyoteUntil = coyoteUntil;
                    slideCoyoteVelocity = SlideVelocity(duration, speeds.z);
                }
                Sliding = false;
            }
            if (!wheel && A("Crouch").WasPressedThisFrame() && !Sliding && sprintRequested && !exhausted)
                slideBufferUntil = Time.time + .10f;
            bool slideRequested = !wheel && Time.time <= slideBufferUntil;
            if (!Dashing && !Sliding && canSlide && reloadEnd == 0 && Time.time >= equipEnd && (wasSprinting || airSprint) && sprintRequested && slideRequested &&
                axis.sqrMagnitude > 0 && !exhausted && stamina >= balance.滑铲体力消耗 && Time.time >= slideReady)
            {
                slideBufferUntil = 0;
                airSprint = false;
                Sliding = true;
                slideDirection = wish;
                slideBegan = Time.time;
                slideReady = Time.time + duration + balance.滑铲冷却;
                stamina -= balance.滑铲体力消耗;
                SlideAudio();
            }
            bool duck=Sliding || (!wheel && A("Crouch").IsPressed());float nextCrouch=Mathf.MoveTowards(crouch,duck?1:0,Time.deltaTime/Mathf.Max(.05f,balance.下蹲过渡));
            float wanted=Mathf.Lerp(1.8f,1.06f,Mathf.SmoothStep(0,1,nextCrouch));
            float rise = wanted - motor.height;
            var crown = transform.position + Vector3.up * (motor.height - motor.radius);
            if (rise <= 0 || !Physics.SphereCast(crown, motor.radius - .015f, Vector3.up, out _, rise + .015f, -1, QueryTriggerInteraction.Ignore))
            {
                crouch = nextCrouch;
                if (!Mathf.Approximately(wanted, motor.height))
                {
                    motor.height = wanted;
                    motor.center = Vector3.up * wanted * .5f;
                }
            }
            else duck = true;
            if(Scope>0 && sprintStart && !duck && !guard && !Healing && reloadEnd==0 && Time.time>=equipEnd) Scope=0;
            bool sprint=sprintRequested&&!guard&&!duck&&!exhausted&&!Healing&&reloadEnd==0&&Time.time>=equipEnd&&Scope==0;
            if((sprint || Sliding) && Scope>0) Scope=0;
            if(stamina<=0)exhausted=true;if(stamina>=balance.体力上限*.2f)exhausted=false;
            if(Time.time<stagger)stamina=0;else if(!Dashing && sprint&&Grounded)stamina=Mathf.Max(0,stamina-balance.奔跑每秒消耗*Time.deltaTime);else if(!Dashing && !guard && !Sliding)stamina=Mathf.Min(balance.体力上限,stamina+balance.每秒恢复*Time.deltaTime);
            if(arena.mode==Arena.Mode.恐怖){if(sprint)stamina=Mathf.Max(0,stamina-(balance.体力上限/3-balance.奔跑每秒消耗)*Time.deltaTime);if(exhausted&&stamina<balance.体力上限-.1f)sprint=false;}
            float speed=duck?speeds.z:sprint?speeds.y:speeds.x;if(arena.mode==Arena.Mode.恐怖)speed=sprint?6:exhausted?1.5f:2.5f;
            if(guard)speed*=balance.举盾移速系数;if(reloadEnd>0)speed=Mathf.Min(speed,balance.换弹移速);if(Time.time<equipEnd)speed=Mathf.Min(speed,balance.切换移速);
            if(grounded) coyoteUntil = Time.time + .11f;
            if(!wheel && A("Jump").WasPressedThisFrame()) jumpBufferUntil = Time.time + .10f;
            if(Grounded&&vertical<0)vertical=-1;
            bool wantsJump = !wheel && !Dashing && !landing && Time.time >= stagger && Time.time <= coyoteUntil && Time.time <= jumpBufferUntil;
            if(wantsJump && stamina>=balance.跳跃消耗)
            {
                coyoteUntil = jumpBufferUntil = 0;
                if(Sliding || Time.time <= slideCoyoteUntil)
                {
                    carryingSlide = true;
                    Vector3 baseSlide = Sliding ? (onSurface ? surfaceVelocity : SlideVelocity(duration, speeds.z)) : slideCoyoteVelocity;
                    baseSlide.y = 0f;
                    if (baseSlide.magnitude < speeds.x)
                    {
                        Vector3 fallbackDir = baseSlide.sqrMagnitude > .01f ? baseSlide.normalized
                            : (slideDirection.sqrMagnitude > .01f ? slideDirection : Vector3.zero);
                        if (fallbackDir.sqrMagnitude > .01f) baseSlide = fallbackDir * speeds.x;
                    }
                    carriedVelocity = baseSlide;
                    Sliding = false;
                    slideCoyoteUntil = 0;
                }
                vertical = JumpSpeed + Elevator.CurrentUpwardSpeed(this);
                stamina -= balance.跳跃消耗;
                Jumped?.Invoke();
                FieldSound("Jump",.75f);
            }
            else if(wantsJump && stamina<balance.跳跃消耗 && Time.time>=lowStaminaNoticeAt)
            {
                lowStaminaNoticeAt = Time.time + .7f;
                Feedback("体力不足，稍候起跳", new Color(1f,.76f,.32f));
            }
            vertical = Mathf.Max(vertical - 18 * Time.deltaTime, -38f);
            if(landing){ResetSlide();float t=Mathf.Clamp01((Time.time-flightStart)/flightTime);var point=Vector3.Lerp(launchFrom,flightTarget,t)+Vector3.up*(9*flightTime*flightTime*t*(1-t));MoveInEncounter(point-transform.position);if(t>=1){RestoreFlight();vertical=-1;motor.Move(Vector3.down*.08f);if(Grounded)LandAudio(.71f);}return;}
            var velocity=flightEnd>Time.time?flight:wish*speed;if(Time.time<stagger)velocity=Vector3.zero;
            if (Time.time >= stagger)
            {
                if (Sliding) velocity = onSurface ? surfaceVelocity : SlideVelocity(duration,speeds.z);
                else if (carryingSlide)
                {
                    carriedVelocity.y = 0f;
                    if (wish.sqrMagnitude > .01f)
                    {
                        float currentSpeed = carriedVelocity.magnitude;
                        float targetSpeed = Mathf.Max(currentSpeed, speeds.x);
                        bool braking = currentSpeed > .01f && Vector3.Dot(carriedVelocity / currentSpeed, wish) < -.05f;
                        if (braking)
                            carriedVelocity = Vector3.MoveTowards(carriedVelocity, wish * targetSpeed, 9f * Time.deltaTime);
                        else
                        {
                            float maxRadians = 9f / Mathf.Max(targetSpeed, 1f) * Time.deltaTime;
                            Vector3 nextDir = currentSpeed > .01f
                                ? Vector3.RotateTowards(carriedVelocity / currentSpeed, wish, maxRadians, 0f)
                                : wish;
                            carriedVelocity = nextDir * Mathf.MoveTowards(currentSpeed, targetSpeed, 9f * Time.deltaTime);
                        }
                    }
                    velocity = carriedVelocity;
                }
            }
            bool wasDashing = Dashing;
            if (wasDashing && Time.deltaTime > 0)
            {
                float slice = Mathf.Min(dashRemaining, Time.deltaTime);
                velocity = dashDirection * (balance.冲刺距离 / Mathf.Max(.02f, balance.冲刺时长) * slice / Time.deltaTime);
                dashRemaining -= slice;
            }
            Vector3 before = transform.position;
            var step=SonnySignals.LimitStep(this,(velocity+Vector3.up*vertical)*Time.deltaTime+PushStep());
            if(TrafficNexus.Instance && TrafficNexus.Instance.Active)
                step=TrafficNexus.Instance.LimitPlayer(transform.position,step);
            var collisions = MoveInEncounter(step);
            if (Reconstructing) return;
            if ((collisions & CollisionFlags.Above) != 0 && vertical>0) vertical=0;
            if (wasDashing && (collisions & CollisionFlags.Sides) != 0) dashRemaining = 0;
            if (!wasDashing && !onSurface) FollowStepDown(grounded,velocity);
            Vector3 frameDelta = transform.position - before;
            if(Prologue)FollowStairs(frameDelta, grounded && Grounded && !onSurface && !wasDashing && !Sliding);
            MovementAudio(frameDelta, vertical <= 0 && (motor.isGrounded || (collisions & CollisionFlags.Below) != 0),
                axis.sqrMagnitude > .01f, sprint, duck, wasDashing || Sliding || onSurface);
            LocalMoveVelocity = Time.deltaTime > 1e-4f ? transform.InverseTransformDirection(frameDelta / Time.deltaTime) : Vector3.zero;
            float advanced = Vector3.Dot(frameDelta, Sliding ? slideDirection : wish);
            if (!onSurface && Sliding && (collisions & CollisionFlags.Sides) != 0 && advanced < velocity.magnitude * Time.deltaTime * .25f)
                Sliding = false;
            bool prevSprinting = wasSprinting;
            wasSprinting = sprint && grounded && vertical <= 0 && advanced > speed * Time.deltaTime * .4f;
            if (grounded && vertical <= 0) airSprint = false;
            else if (prevSprinting || carryingSlide || Sliding) airSprint = sprintRequested && !exhausted;
            if(landing&&Time.time>=flightEnd)RestoreFlight();
            if(axis.sqrMagnitude>0)sway+=Time.deltaTime*speed*2;
            if(transform.position.y < arena.spawnPosition.y-35){vertical=0;Kill("坠入深渊");return;}
        }
    }
}
