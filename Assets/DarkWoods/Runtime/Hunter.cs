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
        public Arena arena; public Camera eye; public PlayerBalance balance;
        public float health,stamina,sensitivity=1; public int slot,blocks; public int[] magazine=new int[2],spent=new int[2];
        public FieldPack pack; public bool bag,tuning,wheel,guard;
        public int sampleWeapon=1;int[] sampleAmmo={30,12,4}; public bool Suppressed=>suppressed;public int targetsCleared;bool suppressed=true;float inspecting;int[] classicSpare={90,36};
        public void PickupSample(int type){sampleWeapon=Mathf.Clamp(type,0,2);sampleAmmo[sampleWeapon]=sampleWeapon==0?30:sampleWeapon==1?12:4;SetView();Notice(new[]{"步枪","手枪","榴弹发射器"}[sampleWeapon]);WeaponSound("S_Draw");}
         public int hits,fired; public float damageDealt;public string message=""; public float messageEnd;
        public bool Grounded=>motor && motor.enabled && (motor.isGrounded || (vertical<=0 && Physics.Raycast(transform.position+Vector3.up*.08f,Vector3.down,.20f,-1,QueryTriggerInteraction.Ignore)));
        public bool Frozen=>bag||tuning||map||cinematic||health<=0||framingPanel!=null;
        // 全屏地图打开、特殊区域过场播放时冻结角色操作。
        public bool map,cinematic;
        public bool Armed => !arena.IsPolarity || pack.Equipped(slot)!=null;
        void CheckEquippedWeapon()
        {
            if (!arena.IsPolarity) return;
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
            if (held) { bayonet.Release(); Destroy(held); held=null; orchid=null; }
            for (int i=2;i>=0;i--)
            {
                if (pack.At(pack.GearStart+i)==null) continue;
                Select(i); break;
            }
        }
        public WeaponSettings Weapon => WeaponFor(slot);
        WeaponSettings WeaponFor(int s) => s == 2 ? balance.刀 :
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
                if(index<0 && Keyboard.current!=null) index=use.GetBindingIndexForControl(Keyboard.current.eKey);
                return use.GetBindingDisplayString(index>=0 ? index : 0);
            }
        }
        public bool Tired=>exhausted;
        public bool Broken=>Time.time<broken;
        public bool Equipping=>Time.time<equipEnd;
        public float HealFraction=>Healing?Mathf.Clamp01((Time.time-healStart)/Mathf.Max(.1f,balance.治疗时间)):0;
        public float ReloadFraction=>reloadEnd>0?Mathf.Clamp01(1-(reloadEnd-Time.time)/Mathf.Max(.01f,reloadLength)):-1;
        public string WeaponName=>!Armed?"空手":arena.mode==Arena.Mode.射击?new[]{"步枪","手枪","榴弹发射器"}[sampleWeapon]:arena.mode==Arena.Mode.经典靶场?new[]{"AK","USP","匕首"}[slot]:(slot == 2 ? "战斗刀" : SlotName(slot));
        internal bool CanInspectUTL => bayonet.UsesCharacter && !ThirdPersonPreview && !CarAtDoor && !Healing && !guard && !Equipping;
        public string AmmoReadout=>!Armed?"—":arena.mode==Arena.Mode.射击?sampleAmmo[sampleWeapon]+" / "+new[]{30,12,4}[sampleWeapon]:slot==2?"左键近身挥刀":$"{magazine[slot]:00} / {(Classic?classicSpare[slot]:pack.Count((Item)slot)):00}";
        int reportWave;int[] baseline=new int[2],previous=new int[2];
        public string AmmoReport=>($"已用弹药　红 {spent[0]-baseline[0]}　蓝 {spent[1]-baseline[1]}")+(reportWave>1?$"\n上一轮　红 {previous[0]}　蓝 {previous[1]}":"");
        public void WaveChanged(int next){for(int i=0;i<2;i++){previous[i]=spent[i]-baseline[i];baseline[i]=spent[i];}reportWave=next;}
        public float feedbackTime=-100,attackTime=-100,defenseTime=-100,lastTTK=-1;
        public int kills,deflected,incoming;
        public int SampleRounds=>sampleAmmo[sampleWeapon];public int SampleCapacity=>sampleWeapon==0?30:sampleWeapon==1?12:4;
        public bool critical,confirmed,absorbed,showTraces,showHitboxes;
        public Vector3 contactPoint,incomingDir; public Color feedbackColor,defenseColor;
        public string feedback="";
        float reloadLength;
        readonly System.Collections.Generic.Queue<(float when,float damage)> recent=new();
        public float Dps {get{while(recent.Count>0&&Time.time-recent.Peek().when>1)recent.Dequeue();return recent.Sum(p=>p.damage);}}
        void Feedback(string text,Color tint){feedback=text;feedbackColor=tint;feedbackTime=Time.time;}
        OrchidView orchid;
        void ShotVisual(Vector3 endpoint)
        {
            if (orchid && orchid.isActiveAndEnabled)
            {
                // The imported clip already includes the flash and sparks.
                if (showTraces) CombatVfx.Trace(orchid.PulseOrigin, endpoint, Effects.Polar(slot));
                return;
            }
            var muzzle = eye.transform.TransformPoint(new Vector3(.17f,-.14f,.55f));
            CombatVfx.Shot(muzzle,endpoint,Classic?new Color(1,.72f,.27f):Effects.Polar(slot),showTraces);
        }
        GameObject dressing;float guardPose;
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
            bag = true; tuning = wheel = guard = false;
            Lock(false);
        }
        Pose? checkpoint;
        internal void SetCheckpoint(Vector3 position, Quaternion rotation) => checkpoint = new Pose(position, rotation);

        public void Kill(string reason = null)
        {
            if (health <= 0) return;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (dev && dev.God) return;
#endif
            if (!string.IsNullOrEmpty(reason)) Feedback(reason, new Color(1f, .18f, .08f));
            health = 0; guard = false; healStart = -100;
            Sound("S_Hit"); Lock(false);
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
        void Respawn()
        {
            knifeContactAt = -1f;
            RestoreFlight();
            motor.enabled = false;
            Pose destination = checkpoint ?? new Pose(arena.spawnPosition, arena.EntryRotation);
            transform.SetPositionAndRotation(destination.position, destination.rotation);
            motor.height = 1.8f; motor.center = Vector3.up * .9f;
            motor.enabled = true;
            health = balance.生命上限; stamina = balance.体力上限;
            guard = exhausted = bag = tuning = wheel = false;
            pitch = crouch = slideLean = recoil = vertical = stagger = broken = reloadEnd = slideReady = 0;
            LocalMoveVelocity = Vector3.zero;
            healStart = -100; selectedKit = null; Searching = null;
            Lock(true); Notice(checkpoint.HasValue ? "已在记忆体电脑旁复活" : "已在关卡入口复活");
        }
        internal void FieldSound(string name,float volume=1f,float pitch=1f)
        {
            var clip=Resources.Load<AudioClip>("FieldAudio/" + name);
            if (!clip) return;
            if (!fieldAudio) { fieldAudio=gameObject.AddComponent<AudioSource>(); fieldAudio.playOnAwake=false; }
            fieldAudio.pitch=pitch;
            fieldAudio.PlayOneShot(clip,volume);
        }
        float slideBegan, slideReady, slideLean;
        AudioSource fieldAudio;
        Vector3 slideDirection;
        Vector3 launchFrom,flightTarget; float flightStart,flightTime; float pitch,vertical,nextShot,equipEnd,equipStart,reloadEnd,healStart=-100,broken,stagger,crouch,flightEnd,sway,recoil; Vector3 flight;
        ArenaObject landing; Collider[] ignored; bool healPaid,exhausted; public Stack selectedKit; int pendingReload;
        public bool Healing=>healStart>-99;
        void Awake()
        {
            Current=this;controls=Instantiate(Resources.Load<InputActionAsset>("DarkWoodsControls"));controls.Enable();motor=GetComponent<CharacterController>();motor.minMoveDistance=0;motor.height=1.8f;motor.radius=.34f;motor.center=Vector3.up*.9f;
            if(!arena)arena=FindFirstObjectByType<Arena>();balance=Instantiate(arena.balance?arena.balance:arena.library.玩家);
            motor.stepOffset = Mathf.Clamp(balance.最大台阶高度, .05f, .85f);
            motor.slopeLimit = Mathf.Clamp(balance.最大步行坡度, 5, 80);
            if(arena.mode==Arena.Mode.射击 && arena.射击示例本地玩家数>1){controls.devices=new UnityEngine.InputSystem.InputDevice[]{Keyboard.current,Mouse.current};}health=balance.生命上限;stamina=balance.体力上限;pack=new FieldPack(balance);magazine[0]=magazine[1]=balance.弹匣容量;
            if(arena.mode==Arena.Mode.经典靶场){magazine[0]=30;magazine[1]=12;}sensitivity=PlayerPrefs.GetFloat("DarkWoods.Mouse",1);
            audioOut=gameObject.AddComponent<AudioSource>();weaponAudio=gameObject.AddComponent<AudioSource>();weaponAudio.playOnAwake=false;weaponMount=new GameObject("第一人称装备").transform;weaponMount.SetParent(eye.transform,false);
            dressing=Effects.Shape("急救绷带",PrimitiveType.Cylinder,eye.transform,Vector3.zero,new Vector3(.055f,.0425f,.055f),new Color(.92f,.91f,.80f));dressing.SetActive(false);
            if(arena.mode==Arena.Mode.恐怖){var l=eye.gameObject.AddComponent<Light>();l.type=LightType.Spot;l.range=12;l.spotAngle=50;l.intensity=3;}
            SetView();Lock(true);
            body = gameObject.AddComponent<HunterBody>();
            body.Bind(this);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
dev=gameObject.AddComponent<DevDebugController>();
#endif

        }
        void OnDestroy(){bayonet.Release();if(Current==this)Current=null;if(balance)Destroy(balance);if(controls){controls.Disable();Destroy(controls);}RestoreFlight();}
        public void Lock(bool value){Cursor.lockState=value?CursorLockMode.Locked:CursorLockMode.None;Cursor.visible=!value;}
        public void Sound(string name,float speed=1)=>arena.library.Sound(name,audioOut,speed);
        public void Notice(string text){message=text;messageEnd=Time.time+2;}
        readonly BayonetMotion bayonet=new BayonetMotion();
        float knifeContactAt = -1f;
        bool redAlternate,blueAlternate;
        AudioSource weaponAudio;
        Transform outgoing;
        Vector3 outgoingStart;
        Quaternion outgoingRotation;
        float outgoingTime;
        void WeaponSound(string key)=>arena.library.Sound(key,weaponAudio);
        void LowerForKnife(){
            if(!held || ThirdPersonPreview || equipEnd<=equipStart)return;
            outgoing=new GameObject("收起上一件装备").transform;
            outgoing.SetParent(eye.transform,false);
            outgoing.localPosition=outgoingStart=weaponMount.localPosition;
            outgoing.localRotation=outgoingRotation=weaponMount.localRotation;
            held.transform.SetParent(outgoing,false);held=null;
            outgoingTime=Mathf.Min(.14f,(equipEnd-equipStart)*.22f);
        }
        internal bool InHarbour => arena.gameObject.scene.path == "Assets/DarkWoods/Game/Scenes/灰潮港.unity";
        Item? heldKind;
        void SetView(){
            knifeContactAt = -1f;
            bayonet.Release();
            bayonet.Reset();
            inspecting=0;
            heldKind = EquippedKind(slot);
            if(held)Destroy(held);
            orchid = null;
            if(!Armed)return;
            if(arena.mode==Arena.Mode.基础||arena.mode==Arena.Mode.恐怖)return;
            // Only the two standard pistols share this rig. The orb variants still use the library meshes.
            if (heldKind == Item.红枪 || heldKind == Item.蓝枪)
            {
                var prefab = InHarbour ? Resources.Load<GameObject>("HarbourOrchid04") : null;
                if (!prefab) prefab = Resources.Load<GameObject>("OrchidFPS");
                if (prefab && prefab.TryGetComponent<OrchidView>(out var view))
                {
                    orchid = Instantiate(view, weaponMount, false);
                    held = orchid.gameObject;
                    return;
                }
            }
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
                if (slot == 2 && InHarbour && model.name == "UTLCharacterFirstPerson")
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
            var entry=pack.At(pack.GearStart+i);if(entry==null)return;
            int next=entry.kind.Slot();if(next==slot||Healing)return;slot=next;
            if(slot<2)stamina=balance.体力上限;reloadEnd=0;guard=false;equipStart=Time.time;equipEnd=equipStart+
#if UNITY_EDITOR || DEVELOPMENT_BUILD
((dev && dev.FastDraw)?0:Weapon.draw);
#else
Weapon.draw;
#endif
if(outgoing){Destroy(outgoing.gameObject);outgoing=null;}
            if(slot==2)LowerForKnife();
            SetView();
            if(slot==2)WeaponSound("S_KnifeDraw");
            else if(arena.IsPolarity && UsesScorpion(slot))FieldSound("ScorpionDraw",.78f,1f);
            else WeaponSound("S_Draw");
        }
        int Capacity=>CapacityFor(slot);
        public void CycleSample(){if(arena.mode==Arena.Mode.射击)PickupSample((sampleWeapon+1)%3);}
        public void Reload(){if(arena.mode==Arena.Mode.射击){sampleAmmo[sampleWeapon]=sampleWeapon==0?30:sampleWeapon==1?12:4;WeaponSound("S_Reload");return;}if(!Armed||slot>1||reloadEnd>0||Time.time<equipEnd||Healing||magazine[slot]>=Capacity||(arena.mode==Arena.Mode.经典靶场?classicSpare[slot]:
#if UNITY_EDITOR || DEVELOPMENT_BUILD
dev && dev.Ammo ? 60 :
#endif
pack.Count((Item)slot))==0)return;pendingReload=slot;reloadLength=magazine[slot]==0?Weapon.emptyReload:Weapon.reload;reloadEnd=Time.time+reloadLength;WeaponSound("S_Reload");}
        public void Heal(Stack item){if(Healing||item==null||!pack.Tactical(item)||item.kind!=Item.急救包||health>=balance.生命上限)return;selectedKit=item;healStart=Time.time;healPaid=false;reloadEnd=0;guard=false;}
        Vector2 Look(){var action=A("Look");return action.ReadValue<Vector2>()*(action.activeControl?.device is Gamepad?Time.unscaledDeltaTime*1700:1);}
        void Actions(){
            var mouse=Mouse.current;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
if(dev && dev.InputTick()){guard=false;return;}
#endif

            if(cinematic){guard=false;return;}
            if(A("Restart").WasPressedThisFrame()){if(SpecialZoneSession.TryAbandon())return;SceneManager.LoadScene(gameObject.scene.name);return;}
            if(health<=0)return;
            if(map){guard=false;return;}
            if(arena.IsPolarity&&A("Pack").WasPressedThisFrame()){bag=!bag;tuning=wheel=false;Lock(!bag);}
            if(A("Debug").WasPressedThisFrame()){tuning=!tuning;bag=wheel=false;Lock(!tuning);}
            if(A("Cancel").WasPressedThisFrame()){if(wheel){wheel=false;selectedKit=null;}bag=tuning=false;Lock(true);}
            if (!bag) Searching = null;
            if (bag && Searching && A("Use").WasPressedThisFrame()) { bag=false; Searching=null; Lock(true); return; }
            if(bag||tuning){guard=false;return;}CheckEquippedWeapon();
            if(Keyboard.current!=null && Keyboard.current.cKey.wasPressedThisFrame && !wheel) SetThirdPersonPreview(!ThirdPersonPreview);
            if(arena.IsPolarity&&A("Wheel").WasPressedThisFrame()){wheel=true;Lock(false);selectedKit=null;GetComponent<HunterHUD>().BeginWheel();}
            if(wheel){GetComponent<HunterHUD>().TrackWheel(Look());if(A("Guard").WasPressedThisFrame()){wheel=false;Lock(true);return;}if(A("Wheel").WasReleasedThisFrame()){wheel=false;Lock(true);Heal(selectedKit);}guard=false;return;}
            if(A("Red").WasPressedThisFrame())Select(0);if(A("Blue").WasPressedThisFrame())Select(1);if(A("Knife").WasPressedThisFrame())Select(2);
            bool interactF = A("Inspect").WasPressedThisFrame();
            var computer = interactF ? MemoryTerminal.Nearby(this) : null;
            var door = interactF && !computer ? PassageDoor.Nearby(this) : null;
            if (computer) computer.Upload(this);
            else if (door) door.TryOpen(this);
            else if (interactF && CanInspectUTL && Time.time>=inspecting && Time.time>=nextShot)
                inspecting=Time.time+bayonet.InspectDuration;
            if(arena.mode==Arena.Mode.经典靶场){
                if(mouse!=null&&mouse.scroll.ReadValue().y!=0)Select((slot+(mouse.scroll.ReadValue().y>0?2:1))%3);
                if(interactF && !door && !computer && !bayonet.UsesCharacter)inspecting=Time.time+1.4f;
                if(A("Guard").WasPressedThisFrame()&&Time.time>=equipEnd){if(slot==1){suppressed=!suppressed;equipEnd=Time.time+1.1f;equipStart=Time.time;WeaponSound("S_Draw");}else if(slot==2)Fire(true);}
            }
            if(A("NextWave").WasPressedThisFrame()&&arena.IsPolarity)arena.NextWave();if(A("Reload").WasPressedThisFrame())Reload();if(
#if UNITY_EDITOR || DEVELOPMENT_BUILD
!(dev && dev.Flying) &&
#endif
A("Use").WasPressedThisFrame()){arena.Interact(this);if(bag)return;}
            if(A("Mode1").WasPressedThisFrame())arena.SetMode(0);if(A("Mode2").WasPressedThisFrame())arena.SetMode(1);if(A("Mode3").WasPressedThisFrame())arena.SetMode(2);
            if(Healing&&A("Guard").WasPressedThisFrame())healStart=-100;
            guard=Armed&&arena.IsPolarity&&A("Guard").IsPressed()&&Time.time>=broken&&Time.time>=equipEnd&&!Healing&&reloadEnd==0;
            if (bayonet.UsesCharacter && (guard || Healing || ThirdPersonPreview)) inspecting=0;
            bool autoFire = (Classic && slot == 0) || (arena.IsPolarity && slot < 2 && Weapon.fullAuto);
            if(A("Fire").WasPressedThisFrame() || (autoFire && A("Fire").IsPressed()))Fire();
            var delta=Look()*(.09f*sensitivity);transform.Rotate(0,delta.x,0);pitch=Mathf.Clamp(pitch-delta.y,-85,85);
        }
        public void Fire(bool heavy=false)
        {
            if(!Armed||guard||Healing||reloadEnd>0||Time.time<equipEnd||Time.time<nextShot||arena.mode==Arena.Mode.恐怖||arena.mode==Arena.Mode.基础)return;
            if(arena.mode==Arena.Mode.射击){
                if(sampleAmmo[sampleWeapon]<=0){Sound("S_Empty");return;}sampleAmmo[sampleWeapon]--;nextShot=Time.time+(sampleWeapon==0?.12f:.3f);WeaponFired?.Invoke();
                ShotVisual(eye.transform.position+eye.transform.forward*60);if(sampleWeapon==2){SampleGrenade.Throw(eye.transform.position+eye.transform.forward*.55f,eye.transform.forward);WeaponSound("S_Rifle");return;}
                if(Physics.Raycast(eye.transform.position,eye.transform.forward,out var hit,180,-1,QueryTriggerInteraction.Ignore)){if(HitBarrier(hit,null,false)){recoil=.055f;WeaponSound(sampleWeapon==0?"S_Rifle":"S_Pistol");return;}if(arena.localMatch&&arena.localMatch.DamageGuest(hit.collider,0,30))return;var npc=hit.collider.GetComponentInParent<Monster>();if(npc)npc.Hit(hit.collider,0,sampleWeapon==0?30:38,2);var target=hit.collider.GetComponentInParent<ArenaObject>();if(target)target.TargetHit(35);}
                recoil=.055f;WeaponSound(sampleWeapon==0?"S_Rifle":"S_Pistol");return;
            }
            inspecting=0;bool blade=slot==2;if(!blade && magazine[slot]<=0){Sound("S_Empty");return;}
            if(!blade){magazine[slot]--;spent[slot]++;fired++;WeaponFired?.Invoke();}
            var round=Weapon;float hitDamage=arena.mode==Arena.Mode.经典靶场?(blade?(heavy?100:50):slot==0?36:26):round.damage;nextShot=Time.time+60/Mathf.Max(1,Classic&&slot==0?600:round.rpm);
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
            else if(UsesScorpion(slot))FieldSound(slot==0?"ScorpionRed":"ScorpionBlue",.76f,Random.Range(.96f,1.05f));
            else if(slot==0){WeaponSound(redAlternate?"S_RedAlt":"S_Pistol");redAlternate=!redAlternate;}
            else{WeaponSound(blueAlternate?"S_BlueAlt":"S_BluePistol");blueAlternate=!blueAlternate;}
            recoil=round.recoil>0?round.recoil:.055f;
            if (UsesOrb(slot)) { MassOrb.Fire(this); return; }
            CastWeaponRay(blade, round, hitDamage);
        }
        void CastWeaponRay(bool blade, WeaponSettings round, float hitDamage)
        {
            var rayHits=Physics.RaycastAll(eye.transform.position,eye.transform.forward,blade?2.25f:160,-1,QueryTriggerInteraction.Collide);
            var endpoint=eye.transform.position+eye.transform.forward*90;
            foreach(var hit in rayHits.OrderBy(h=>h.distance)){
                if(hit.transform.IsChildOf(transform))continue;
                endpoint=hit.point;
                ResolveWeaponHit(hit, slot, blade, round, hitDamage, hit.distance);
                break;
            }
            if(!blade)ShotVisual(endpoint);
        }
        void ResolveWeaponHit(RaycastHit hit, int color, bool blade, WeaponSettings round, float hitDamage, float distance)
        {
            GateColor? gun = !blade && arena.IsPolarity ? (GateColor?)color : null;
            if (HitBarrier(hit,gun,blade)) return;
            var button = hit.collider.GetComponentInParent<ColorSwitch>();
            if (button)
            {
                if (!blade && arena.IsPolarity)
                {
                    bool opened = button.Shoot(color);
                    var tint = Effects.Polar((int)button.颜色);
                    Feedback(opened ? "机关已触发" : color != (int)button.颜色 ? "按钮颜色不匹配" : "机关正在运行或未绑定", tint);
                    CombatVfx.Burst(hit.point, tint, 5);
                }
                return;
            }
            var bolt=hit.collider.GetComponentInParent<EnemyBolt>();if(bolt){if(!blade){if(bolt.Intercept(color))Feedback("投射物已击落",Effects.Polar(color));else if(bolt.kind==Shot.空中追踪)Feedback("白色追踪弹不可击落（举盾格挡）",Color.white);}return;}
            var loose=hit.collider.GetComponentInParent<HarbourBreakable>();if(loose){loose.Shot(eye.transform.forward,hit.point,hitDamage);CombatVfx.Burst(hit.point,Classic?Color.white:Effects.Polar(color),6);FieldSound(blade?"Scrape":"Impact",.6f);return;}
            var traffic=hit.collider.GetComponentInParent<TrafficCarMonster>();
            if(traffic){
                if(!blade && arena.IsPolarity){
                    float dealt=hitDamage*Mathf.Lerp(1,round.minDamage,Mathf.InverseLerp(round.dropStart,round.dropEnd,distance));
                    bool hurt=traffic.Hit(color,dealt,hit.point);
                    attackTime=Time.time;contactPoint=hit.point;critical=false;confirmed=hurt;
                    if(hurt){
                        hits++;damageDealt+=dealt;recent.Enqueue((Time.time,dealt));
                        if(traffic.Dead){kills++;Feedback(traffic.极性==0?"红车已爆毁 · 掉落物资":"蓝车已爆毁 · 掉落物资",Effects.Polar(color));}
                        else Feedback($"击中{(traffic.极性==0?"红":"蓝")}车　{traffic.生命:0}/{traffic.最大生命:0}",Effects.Polar(color));
                        FieldSound("Body",.72f);
                    }else{
                        deflected++;Feedback("异色弹开",new Color(1,.72f,.24f));
                        CombatVfx.Burst(hit.point,new Color(1,.72f,.24f),7);
                    }
                }else{
                    CombatVfx.Burst(hit.point,Color.gray,5);
                    FieldSound("Scrape",.6f);
                }
                return;
            }
            var enemy=hit.collider.GetComponentInParent<Monster>();if(enemy){float oldHP=enemy.health;bool wasImmune=enemy.Changing;bool core=enemy.Hit(hit.collider,color,hitDamage*Mathf.Lerp(1,round.minDamage,Mathf.InverseLerp(round.dropStart,round.dropEnd,distance)),round.headshot);float dealt=oldHP-enemy.health;
                attackTime=Time.time;contactPoint=hit.point;critical=core&&dealt>0;confirmed=dealt>0;
                if(confirmed){
                    if(!blade)hits++;damageDealt+=dealt;recent.Enqueue((Time.time,dealt));
                    if(enemy.firstDamage<0)enemy.firstDamage=Time.time;
                    if(enemy.health<=0){kills++;lastTTK=Time.time-enemy.firstDamage;}
                    Feedback(critical?(enemy.Major?$"核心暴击　{dealt:0}":enemy.health<=0?"爆头击杀":"爆头"):"同色穿透",critical?new Color(1,.76f,.24f):Effects.Polar(color));
                    CombatVfx.Burst(hit.point,feedbackColor,critical?22:9);
                    FieldSound(critical?"Head":"Body",critical?.82f:.68f);
                }else{
                    bool bounced=!enemy.Major&&enemy.polarity!=color&&!blade&&!wasImmune;
                    if(bounced)deflected++;Feedback(bounced?"异色弹开":"免疫 · IMMUNE",bounced?new Color(1,.72f,.24f):Color.gray);
                    CombatVfx.Burst(hit.point,feedbackColor,7);
                }return;}
            var prop=hit.collider.GetComponentInParent<ArenaObject>();if(prop&&prop.类型==Role.靶子){if(prop.TargetHit(hitDamage))targetsCleared++;confirmed=true;critical=false;attackTime=Time.time;Feedback("命中靶标",Color.white);}CombatVfx.Burst(hit.point,Classic?Color.white:Effects.Polar(color),5);return;
        }
        bool HitBarrier(RaycastHit hit,GateColor? gun,bool blade)
        {
            var obstacle=hit.collider.GetComponentInParent<BreakableBarrier>();
            if(!obstacle)return false;
            bool accepted=obstacle.Strike(gun);
            FieldSound(blade?"Scrape":"Impact",.72f);
            Color tint=obstacle.颜色==BarrierColor.黑色?Color.gray:Effects.Polar(obstacle.颜色==BarrierColor.红色?0:1);
            Feedback(accepted?(obstacle.Remaining==0?"障碍物已击破":$"障碍物剩余 {obstacle.Remaining} 击"):"需要"+obstacle.颜色+"手枪",tint);
            CombatVfx.Burst(hit.point,tint,accepted?8:3);
            return true;
        }
        public void Hit(float damage,int color,Shot shot,Vector3 dir)
        {

            if(health<=0)return;
            incoming++;incomingDir=dir;defenseTime=Time.time;defenseColor=shot==Shot.空中追踪?Color.white:Effects.Polar(color);absorbed=false;
            bool front=Vector3.Angle(transform.forward,-new Vector3(dir.x,0,dir.z))<=balance.正面防护角度*.5f;
            if(guard&&front&&shot!=Shot.机械鼠&&shot!=Shot.近战){
                float cost=shot==Shot.领域?70:shot==Shot.直线?balance.直线弹消耗:balance.追踪弹消耗;
                bool match=shot!=Shot.领域||slot==color;bool enough=stamina>=cost;
                stamina=match?Mathf.Max(0,stamina-cost):0;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                if(dev && dev.InfiniteStamina)stamina=balance.体力上限;
#endif
                if(stamina<=0){broken=Time.time+balance.破盾时长;guard=false;}
                if(match&&(shot!=Shot.领域||enough)){blocks++;absorbed=true;
                    Feedback(Broken?"护盾耗尽":"已格挡",defenseColor);
                    CombatVfx.Burst(eye.transform.position+eye.transform.forward*.66f,defenseColor,12,.05f);Sound("S_ShieldResonance");return;}
            }
            if(shot==Shot.领域)Sound("S_FieldOverload");Feedback(shot==Shot.领域?"力场过载":"玩家受击",defenseColor);
            #if UNITY_EDITOR || DEVELOPMENT_BUILD
            if(dev && dev.God)return;
#endif
            health=Mathf.Max(0,health-damage);if(Healing&&damage>balance.打断伤害)healStart=-100;
            if(shot==Shot.领域)stagger=Time.time+1.5f;
            Sound("S_Hit");if(health==0){guard=false;Lock(false);}
        }
        void Update(){
            bool editingView = FramingInput();
            if(!editingView && DriveTick()){knifeContactAt = -1f;return;}
            if(health<=0)Respawn();
            if(!editingView)Actions();
            if (knifeContactAt >= 0)
            {
                if (editingView || Frozen || wheel || !held || slot != 2 || !Armed || guard || Healing || ThirdPersonPreview || Driving)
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
            if(reloadEnd>0&&Time.time>=reloadEnd){if(arena.mode==Arena.Mode.经典靶场){int n=Mathf.Min(Capacity-magazine[pendingReload],classicSpare[pendingReload]);classicSpare[pendingReload]-=n;magazine[pendingReload]+=n;}else 
#if UNITY_EDITOR || DEVELOPMENT_BUILD
if(dev && dev.Ammo)magazine[pendingReload]=CapacityFor(pendingReload);else
#endif
magazine[pendingReload]+=pack.Spend((Item)pendingReload,CapacityFor(pendingReload)-magazine[pendingReload]);reloadEnd=0;}
            if(Healing){float elapsed=(Time.time-healStart)/Mathf.Max(.1f,balance.治疗时间);if(elapsed>=.9f&&!healPaid&&selectedKit!=null&&pack.items.Remove(selectedKit)){health=Mathf.Min(balance.生命上限,health+balance.治疗量);healPaid=true;}if(elapsed>=1)healStart=-100;}
            if(!editingView && !Frozen && !wheel
#if UNITY_EDITOR || DEVELOPMENT_BUILD
&& !(dev && dev.Popup)
#endif
) Move(); else { ResetSlide(); LocalMoveVelocity = Vector3.zero; }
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
            weaponMount.localPosition=cameraRig ? Vector3.down*(gunLift*.4f) :
                new Vector3(.16f,-.19f-gunLift*.4f-(reloadEnd>0?.12f:0),.34f-recoil);
            weaponMount.localRotation=Quaternion.Euler(gunLift*34,0,cameraRig ? 0 : Mathf.Sin(sway)*1.4f);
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
                float dressingPose=Healing?Mathf.Clamp01(Mathf.Min(HealFraction,1-HealFraction)*12):0;
                weaponMount.localPosition+=Vector3.down*(guardPose*.24f+reloadPose*.06f+dressingPose*.46f);
                weaponMount.localRotation*=Quaternion.Euler(18*guardPose+reloadPose*12,0,guardPose*21+reloadPose*24+dressingPose*28);
                dressing.SetActive(Healing && !ThirdPersonPreview);if(Healing){float t=Time.time-healStart;dressing.transform.localPosition=new Vector3(.01f,-.12f+.02f*Mathf.Sin(t*9),.33f);dressing.transform.localRotation=Quaternion.Euler(20,10,80+15*Mathf.Sin(t*6));}
                eye.fieldOfView=77-2*Mathf.Clamp01(1-(Time.time-defenseTime)*8)*(absorbed?1:0)-recoil*18;
            }
            if (weaponMount) weaponMount.gameObject.SetActive(!ThirdPersonPreview);
            slideLean = Mathf.MoveTowards(slideLean, Sliding ? 1f : 0f, Time.deltaTime * 7);
            UpdateCameraTransform();
        }
        void UpdateCameraTransform()
        {
            if (!ThirdPersonPreview)
            {
                eye.transform.localPosition = Vector3.up * (motor.height - .14f);
                eye.transform.localRotation = Quaternion.Euler(pitch - recoil * 24, 0, -3f * slideLean);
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
            #if UNITY_EDITOR || DEVELOPMENT_BUILD
            if(dev && dev.Flying)return;
#endif
            RestoreFlight();vertical=Mathf.Sqrt(2*18*Mathf.Max(.5f,height));Jumped?.Invoke();if(!target)return;
            var diff=target.transform.position-transform.position;time=Mathf.Max(time,new Vector2(diff.x,diff.z).magnitude/11.5f,Mathf.Sqrt(2*Mathf.Abs(diff.y)/18)+.48f);
            launchFrom=transform.position;flightTarget=target.transform.position+Vector3.up*.025f;flightStart=Time.time;flightTime=time;flight=new Vector3(diff.x,0,diff.z)/time;vertical=diff.y/time+9*time;flightEnd=Time.time+time;landing=target;
            ignored=arena.objects.Where(o=>o&&o.类型==Role.弹射浮台).SelectMany(o=>o.GetComponentsInChildren<Collider>()).ToArray();
            foreach(var c in ignored)if(c&&c.enabled)Physics.IgnoreCollision(motor,c,true);
        }
        const float SprintTapSeconds = .30f;
        float sprintPressedAt = -1;
        bool tapMayToggle;

        bool WantsSprint(float forward)
        {
            var sprintAction = A("Sprint");
            bool canAdvance = forward > .1f && !exhausted;
            if (!canAdvance) { sprintToggled = false; tapMayToggle = false; }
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

        void ResetSlide() { Sliding = wasSprinting = sprintToggled = carryingSlide = false; tapMayToggle = false; }
        void RestoreFlight(){dashRemaining=0;currentSurface=null;ResetSlide();if(ignored!=null&&motor)foreach(var c in ignored)if(c&&c.enabled)Physics.IgnoreCollision(motor,c,false);ignored=null;landing=null;flightEnd=0;}
        Vector3 SlideVelocity(float duration,float endSpeed)
        {
            float t = Mathf.Clamp01((Time.time-slideBegan)/duration);
            return slideDirection * Mathf.Lerp(balance.滑铲初速,endSpeed,Mathf.SmoothStep(0,1,t));
        }
        void Move(){
#if UNITY_EDITOR || DEVELOPMENT_BUILD
if(dev && dev.Flying){ResetSlide();dev.Fly(A("Move").ReadValue<Vector2>(),A("Jump").IsPressed(),A("Crouch").IsPressed(),A("Sprint").IsPressed());return;}
#endif

            var axis=wheel?Vector2.zero:A("Move").ReadValue<Vector2>();
            var wish=transform.TransformDirection(new Vector3(axis.x,0,axis.y).normalized);
            bool grounded = Grounded;
            if (arena.IsPolarity && A("Dash").WasPressedThisFrame()) StartDash();
            bool wasOnSurface = currentSurface;
            bool onSurface = DetectSlideSurface(axis.x);
            if (wasOnSurface && !onSurface) Sliding = false;
            bool sprintRequested = WantsSprint(axis.y);
            if(grounded && vertical <= 0) carryingSlide = false;
            bool canSlide = grounded && vertical <= 0 && !landing && Time.time >= flightEnd &&
                Time.time >= stagger && !guard && !Healing && reloadEnd == 0 && Time.time >= equipEnd;
            float duration = Mathf.Max(.05f, balance.滑铲时长);
            if (onSurface) { Sliding = true; sprintToggled = false; }
            else if (Sliding && (!canSlide || Time.time >= slideBegan + duration)) Sliding = false;
            if (!Dashing && !Sliding && canSlide && wasSprinting && sprintRequested && A("Crouch").WasPressedThisFrame() &&
                axis.sqrMagnitude > 0 && !exhausted && stamina >= balance.滑铲体力消耗 && Time.time >= slideReady)
            {
                Sliding = true;
                slideDirection = wish;
                slideBegan = Time.time;
                slideReady = Time.time + duration + balance.滑铲冷却;
                stamina -= balance.滑铲体力消耗;
                FieldSound("Slide",.75f);
            }
            bool duck=Sliding || A("Crouch").IsPressed();float nextCrouch=Mathf.MoveTowards(crouch,duck?1:0,Time.deltaTime/Mathf.Max(.05f,balance.下蹲过渡));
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
            bool sprint=sprintRequested&&!guard&&!duck&&!exhausted&&!Healing&&reloadEnd==0&&Time.time>=equipEnd;
            if(stamina<=0)exhausted=true;if(stamina>=balance.体力上限*.2f)exhausted=false;
            if(!Dashing && sprint&&Grounded)stamina=Mathf.Max(0,stamina-balance.奔跑每秒消耗*Time.deltaTime);else if(!Dashing && !guard && !Sliding)stamina=Mathf.Min(balance.体力上限,stamina+balance.每秒恢复*Time.deltaTime);
            if(arena.mode==Arena.Mode.恐怖){if(sprint)stamina=Mathf.Max(0,stamina-(balance.体力上限/3-balance.奔跑每秒消耗)*Time.deltaTime);if(exhausted&&stamina<balance.体力上限-.1f)sprint=false;}var speeds=slot==2?balance.持刀走跑蹲:balance.持枪走跑蹲;
            float speed=duck?speeds.z:sprint?speeds.y:speeds.x;if(arena.mode==Arena.Mode.恐怖)speed=sprint?6:exhausted?1.5f:2.5f;
            if(guard)speed*=balance.举盾移速系数;if(reloadEnd>0)speed=Mathf.Min(speed,balance.换弹移速);if(Time.time<equipEnd)speed=Mathf.Min(speed,balance.切换移速);
            if(Grounded&&vertical<0)vertical=-1;if(!Dashing && grounded && !landing && A("Jump").WasPressedThisFrame() && stamina>=balance.跳跃消耗 && Time.time>=stagger)
            {
                if(Sliding)
                {
                    carryingSlide = true;
                    carriedVelocity = onSurface ? surfaceVelocity : SlideVelocity(duration,speeds.z);
                    Sliding = false;
                }
                vertical=6.4f; stamina-=balance.跳跃消耗;
                Jumped?.Invoke();
                FieldSound("Jump",.75f);
            }
            vertical-=18*Time.deltaTime;
            if(landing){ResetSlide();float t=Mathf.Clamp01((Time.time-flightStart)/flightTime);var point=Vector3.Lerp(launchFrom,flightTarget,t)+Vector3.up*(9*flightTime*flightTime*t*(1-t));motor.Move(point-transform.position);if(t>=1){RestoreFlight();vertical=-1;motor.Move(Vector3.down*.08f);}return;}
            var velocity=flightEnd>Time.time?flight:wish*speed;if(Time.time<stagger)velocity=Vector3.zero;
            if (Time.time >= stagger)
            {
                if (Sliding) velocity = onSurface ? surfaceVelocity : SlideVelocity(duration,speeds.z);
                else if (carryingSlide) velocity = carriedVelocity;
            }
            bool wasDashing = Dashing;
            if (wasDashing && Time.deltaTime > 0)
            {
                float slice = Mathf.Min(dashRemaining, Time.deltaTime);
                velocity = dashDirection * (balance.冲刺距离 / Mathf.Max(.02f, balance.冲刺时长) * slice / Time.deltaTime);
                dashRemaining -= slice;
            }
            Vector3 before = transform.position;
            var collisions = motor.Move((velocity+Vector3.up*vertical)*Time.deltaTime);
            if ((collisions & CollisionFlags.Above) != 0 && vertical>0) vertical=0;
            if (wasDashing && (collisions & CollisionFlags.Sides) != 0) dashRemaining = 0;
            if (!wasDashing && !onSurface) FollowStepDown(grounded,velocity);
            Vector3 frameDelta = transform.position - before;
            LocalMoveVelocity = Time.deltaTime > 1e-4f ? transform.InverseTransformDirection(frameDelta / Time.deltaTime) : Vector3.zero;
            float advanced = Vector3.Dot(frameDelta, Sliding ? slideDirection : wish);
            if (!onSurface && Sliding && (collisions & CollisionFlags.Sides) != 0 && advanced < velocity.magnitude * Time.deltaTime * .25f)
                Sliding = false;
            wasSprinting = sprint && grounded && vertical <= 0 && advanced > speed * Time.deltaTime * .4f;
            if(landing&&Time.time>=flightEnd)RestoreFlight();
            if(axis.sqrMagnitude>0)sway+=Time.deltaTime*speed*2;
            if(transform.position.y < arena.spawnPosition.y-35)transform.position=arena.spawnPosition;
        }
    }
}
