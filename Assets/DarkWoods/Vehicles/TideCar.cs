using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace DarkWoods
{
    [RequireComponent(typeof(Rigidbody))]
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(230)]
    public sealed class TideCar : MonoBehaviour
    {
        public static readonly List<TideCar> Fleet = new();
        public string 车型 = "潮汐 09";
        [Header("驾驶参数")]
        [Range(32,165)] public float 前进限速 = 107;
        [Range(8,46)] public float 倒车限速 = 28;
        [Range(250,2600)] public float 单轮扭矩 = 1260;
        [Range(700,6500)] public float 制动扭矩 = 3300;
        [Range(18,48)] public float 低速转角 = 35;
        [Range(4,20)] public float 高速转角 = 10;
        [Range(1,8)] public float 转向响应 = 3.6f;
        [Range(0,1)] public float 音量 = .53f;
        [Tooltip("低于该世界高度时返回初始车位。复制到有地下楼层的关卡时，请设在最低道路以下。")]
        public float 坠落复位高度 = -7.05f;
        [Header("相机")]
        [Range(3,9)] public float 跟车距离 = 5.85f;
        [Range(53,93)] public float 座舱视角 = 74;
        [Header("模型引用，左前、右前、左后、右后")]
        public WheelCollider[] 车轮;
        public Transform[] 轮毂;
        public Transform 方向盘,左门,右门,驾驶视点;
        public GameObject 车窗,红色制动灯,白色倒车灯,前照灯;
        public Light[] 近光;
        public Transform[] 仪表格;
        public Mesh[] 数码字形;
        public MeshFilter[] 车速表;
        public MeshRenderer 后视屏;
        public NavMeshObstacle 障碍;
        public Hunter Driver {get;private set;}
        public Rigidbody Body {get;private set;}
        public float Kph => Body ? Body.linearVelocity.magnitude*3.6f : 0;
        public float Longitudinal => Vector3.Dot(Body.linearVelocity,transform.forward);
        public int WheelsOnGround {get;private set;}
        public bool Reverse {get;private set;}
        public bool Braking {get;private set;}
        public bool Handbrake {get;private set;}
        public bool Lights {get;private set;}
        public bool Inside {get;private set;}
        public bool RearView {get;internal set;}
        public float Turn {get;private set;}
        public float Demand {get;private set;}
        public float Steering {get;private set;}
        public bool Arriving {get;private set;}
        public bool CanBoard => !Driver && !Arriving && Kph<3.5f && WheelsOnGround>=2 && transform.up.y>.74f;
        public float ExitKph => 4.5f;
        float turnInput,driveInput,drive,parkedAt;
        float doorAt=-10,orbit,elevation,manualUntil,shake;
        int displayed=-1;
        float reverseHold,steeringYaw;
        int doorSide=-1;
        bool lastBack;
        Quaternion wheelRest;
        Vector3 home;
        Quaternion homeRot;
        Vector3 goal;
        Hunter caller;
        float calledAt;
        bool stopping;
        VehicleSound sounds;
        Camera mirrorEye;
        RenderTexture mirrorFrame;
        float nextMirror;
        readonly RaycastHit[] cameraHits=new RaycastHit[24];

        void OnEnable(){if(!Fleet.Contains(this))Fleet.Add(this);}
        void Awake()
        {
            Body=GetComponent<Rigidbody>();
            Body.centerOfMass=new Vector3(0,.425f,.035f);
            Body.maxAngularVelocity=4.2f;
            Body.maxDepenetrationVelocity=4;
            Body.solverIterations=10;Body.solverVelocityIterations=4;
            home=transform.position;homeRot=transform.rotation;
            wheelRest=方向盘.localRotation;
            车轮[0].ConfigureVehicleSubsteps(8f,5,3);
            sounds=new VehicleSound(gameObject);
            ToggleLights(false);
            SetCockpit(false);
            foreach(var w in 车轮) w.brakeTorque=制动扭矩;
        }
        void OnDisable()
        {
            Fleet.Remove(this);
            Arriving=false;caller=null;
            if(Driver)Driver.LostVehicle(this);
            sounds?.Silence();
            if(mirrorEye)mirrorEye.enabled=false;
            if(后视屏)后视屏.enabled=false;
        }
        void OnDestroy()
        {
            if(mirrorEye)mirrorEye.targetTexture=null;
            if(mirrorFrame){mirrorFrame.Release();Destroy(mirrorFrame);}
        }
        void StreamMirror(bool live)
        {
            if(!后视屏)return;
            if(!live){
                if(mirrorEye)mirrorEye.enabled=false;
                后视屏.enabled=false;
                return;
            }
            if(!mirrorEye){
                var g=new GameObject("车尾摄像头");
                g.transform.SetParent(transform,false);
                g.transform.localPosition=new Vector3(0,1.32f,-2.26f);
                g.transform.localRotation=Quaternion.Euler(4,180,0);
                mirrorEye=g.AddComponent<Camera>();
                mirrorEye.depth=-15;mirrorEye.fieldOfView=26;
                mirrorEye.nearClipPlane=.06f;mirrorEye.farClipPlane=132;
                mirrorEye.allowHDR=false;mirrorEye.allowMSAA=false;
                mirrorEye.clearFlags=CameraClearFlags.Skybox;
                var data=g.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
                data.renderPostProcessing=false;data.renderShadows=false;
                mirrorFrame=new RenderTexture(384,100,16,RenderTextureFormat.ARGB32){name="潮汐 09 后视影像"};
                mirrorEye.targetTexture=mirrorFrame;
                var properties=new MaterialPropertyBlock();
                properties.SetTexture("_BaseMap",mirrorFrame);后视屏.SetPropertyBlock(properties);
            }
            // The camera must be disabled between captures, including the first frame back outside.
            bool due=!后视屏.enabled || Time.unscaledTime>=nextMirror;
            后视屏.enabled=true;mirrorEye.enabled=due;
            if(due)nextMirror=Time.unscaledTime+.067f;
        }
        internal void Board(Hunter player,int side)
        {
            Driver=player;doorAt=Time.time;doorSide=side;
            Body.WakeUp();
            if(障碍)障碍.enabled=false;
            SetCockpit(false);
            ResetCamera();
            SetDrive(Vector2.zero,false);
            if(isActiveAndEnabled)sounds.Door(音量);
            parkedAt=Time.time;
        }
        internal void Park(int side)
        {
            Driver=null;doorSide=side;doorAt=Time.time;
            SetDrive(Vector2.zero,false); drive=0;
            Reverse=false;reverseHold=0;Turn=0;
            if(Body){ Body.linearVelocity=Vector3.zero; Body.angularVelocity=Vector3.zero; }
            foreach(var w in 车轮){ w.motorTorque=0;w.brakeTorque=制动扭矩;w.steerAngle=0; }
            SetCockpit(false);
            ToggleLights(false);
            if(障碍)障碍.enabled=true;
            if(isActiveAndEnabled)sounds.Door(音量);
            parkedAt=Time.time;
        }
        public void ToggleLights(bool value)
        {
            Lights=value;前照灯.SetActive(value);
            foreach(var lamp in 近光) lamp.enabled=value;
        }
        public void Horn()=>sounds.Horn(音量);
        public void SetCockpit(bool value)
        {
            Inside=value;车窗.SetActive(!value);
            RearView=false;orbit=0;elevation=0;manualUntil=0;
        }
        void ResetCamera()
        {
            RearView=false;orbit=0;elevation=0;steeringYaw=transform.eulerAngles.y;
            manualUntil=0;shake=0;
        }
        public void Look(Vector2 delta)
        {
            if(delta.sqrMagnitude<.0001f)return;
            manualUntil=Time.time+1.38f;
            orbit+=delta.x;
            orbit=Inside?Mathf.Clamp(orbit,-112,112):Mathf.DeltaAngle(0,orbit);
            elevation=Mathf.Clamp(elevation-delta.y,Inside?-35:-23,Inside?35:45);
        }
        public void SetDrive(Vector2 input,bool hand)
        {
            turnInput=Mathf.Clamp(input.x,-1,1);
            driveInput=Mathf.Clamp(input.y,-1,1);
            Handbrake=hand;
        }
        public void Relocate(Vector3 position,Quaternion rotation)
        {
            var ap=GetComponent<TideCarAutopilot>();
            if(ap&&ap.Active)ap.Cancel(Driver?"车辆已复位，自动导航已取消":null);
            Arriving=false;caller=null;stopping=false;
            if(!Driver)ToggleLights(false);
            Body.linearVelocity=Vector3.zero;Body.angularVelocity=Vector3.zero;
            Body.position=position; Body.rotation=rotation;
            transform.SetPositionAndRotation(position,rotation);
            Body.WakeUp();Reverse=false;reverseHold=0;
            drive=Turn=0;SetDrive(Vector2.zero,false);ResetCamera();
            foreach(var w in 车轮){w.motorTorque=0;w.brakeTorque=制动扭矩;w.steerAngle=0;}
            Physics.SyncTransforms();
        }
        internal void CallTo(Hunter player,Vector3 bay,Quaternion rotation)
        {
            bool roll=VehicleSpace.Arrival(bay,rotation,this,out var start,out var heading);
            Relocate(start,heading);
            if(!roll){
                Horn();player.DriveNotice("车辆已停好    /    靠近侧门按 F 上车");
                return;
            }
            caller=player;goal=bay;calledAt=Time.time;Arriving=true;
            ToggleLights(true);
            player.DriveNotice("车辆正在驶近，请留出停车空间",2.8f);
        }
        float AutomaticInput(float speed)
        {
            float remaining=Vector3.Dot(goal-Body.position,transform.forward);
            float brakingDistance=.32f+speed*speed/20f;
            if(!caller||caller.Driving||Time.time-calledAt>4.8f||remaining<=brakingDistance||
                !VehicleSpace.ClearLane(Body.position,Body.rotation,this,brakingDistance+.65f))stopping=true;
            if(!stopping)return Time.time-calledAt<.22f?0:Mathf.Clamp01((4.25f-speed)*.77f)*.72f;
            if(Kph<1.3f||Time.time-calledAt>6){
                Arriving=false;parkedAt=Time.time;
                ToggleLights(false);Horn();
                if(caller&&!caller.Driving)caller.DriveNotice(remaining>1.2f?"前方受阻，已提前驻车":"车辆已到达    /    靠近侧门按 F 上车");
                caller=null;
            }
            return 0;
        }
        public bool Recover(bool homeOnly=false)
        {
            if(!homeOnly && VehicleSpace.FindParking(transform.position,transform.forward,this,out var p,out var q,true)){
                Relocate(p,q);return true;
            }
            if(VehicleSpace.ClearBay(home,homeRot,this)){
                Relocate(home,homeRot);return true;
            }
            if(homeOnly && VehicleSpace.FindParking(home,homeRot*Vector3.forward,this,out var safe,out var orientation)){
                Relocate(safe,orientation);return true;
            }
            return false;
        }
        void FixedUpdate()
        {
            if(Body.position.y < Mathf.Min(home.y-1.5f,坠落复位高度)){
                if(!Recover(true)&&Driver) Driver.LostVehicle(this);
                return;
            }
            if(!Driver&&!Arriving&&Body.IsSleeping()&&WheelsOnGround>=2)return;
            float dt=Time.fixedDeltaTime;
            float v=Longitudinal, speed=Mathf.Abs(v),kph=speed*3.6f;
            float input=Arriving?AutomaticInput(speed):Driver?driveInput:0;
            bool parked=!Driver&&(!Arriving||stopping);
            bool wantsReverse=input<-.06f;
            if(wantsReverse && !Reverse && speed<.55f)reverseHold+=dt;
            else reverseHold=0;
            if(reverseHold>.18f)Reverse=true;
            if(input>.06f && v>-.5f)Reverse=false;
            bool brake=(wantsReverse&&!Reverse)||(input>.06f&&Reverse) || (input*v<-.4f);
            float limit=Reverse?倒车限速:前进限速;
            Braking=parked || brake || Handbrake;
            float demand=Braking?0:input;
            drive=Mathf.MoveTowards(drive,demand,(Mathf.Abs(demand)<.01f?9:3.5f)*dt);
            if(Braking)drive=0;
            Demand=drive;
            Turn=Mathf.MoveTowards(Turn,Driver?turnInput:0,dt*转向响应*(turnInput==0?1.65f:1));
            float transition=Mathf.SmoothStep(0,1,Mathf.InverseLerp(6,77,kph));
            Steering=Turn*Mathf.Lerp(低速转角,高速转角,transition);
            float power=单轮扭矩*drive*(Reverse?.67f:1)*Mathf.Clamp01((limit-kph)/13);
            float pressure=(parked||brake)?制动扭矩:Mathf.Abs(input)<.025f?(speed<.53f?1800:126):0;
            if(kph>limit+1)pressure=Mathf.Max(pressure,Mathf.Min((kph-limit)*104,制动扭矩));
            int contacts=0;
            for(int j=0;j<4;j++){
                WheelCollider w=车轮[j];
                if(w.isGrounded)contacts++;
                w.steerAngle=j<2?Steering:0;
                w.motorTorque=power;
                w.brakeTorque=Handbrake&&j>=2?制动扭矩*1.45f:pressure;
                if(j>=2&&lastBack!=Handbrake){
                    var friction=w.sidewaysFriction;friction.stiffness=Handbrake?.46f:1.46f;w.sidewaysFriction=friction;
                }
            }
            lastBack=Handbrake;WheelsOnGround=contacts;
            if(contacts>=2){
                Body.AddForce(-transform.up*(speed*speed*.0067f),ForceMode.Acceleration);
                Vector3 lateral=Vector3.Project(Body.linearVelocity,transform.right);
                Body.AddForce(-lateral*(Handbrake?.38f:2.1f),ForceMode.Acceleration);
                if(Driver && speed>1.2f){
                    float turnRate=Mathf.Clamp(Mathf.Tan(Steering*Mathf.Deg2Rad)*v/2.91f,-1.57f,1.57f);
                    float yaw=Vector3.Dot(Body.angularVelocity,transform.up);
                    Body.AddTorque(transform.up*((turnRate-yaw)*(Handbrake?1.08f:2.2f)),ForceMode.Acceleration);
                }
            }
            if(!Driver && !Arriving && contacts>=3 && Time.time-parkedAt>1.1f && Body.linearVelocity.sqrMagnitude<.003f && Body.angularVelocity.sqrMagnitude<.003f)
                Body.Sleep();
        }

        void OnCollisionEnter(Collision hit)
        {
            float impulse=hit.relativeVelocity.magnitude;
            if(impulse<2.9f || !Driver)return;
            shake=Mathf.Min(.105f,impulse*.005f);sounds.Impact(impulse,音量);
        }
        void LateUpdate()
        {
            if(!Driver && !Arriving && Body.IsSleeping() && Time.time-doorAt>1.35f)return;
            for(int i=0;i<4;i++){
                车轮[i].GetWorldPose(out var center,out var spin);
                轮毂[i].SetPositionAndRotation(center,spin);
            }
            方向盘.localRotation=wheelRest*Quaternion.Euler(0,0,-Turn*114);
            float doorTime=Mathf.Clamp01((Time.time-doorAt)/.91f);
            float arc=Mathf.Pow(Mathf.Sin(doorTime*Mathf.PI),2);
            左门.localRotation=Quaternion.Euler(0,doorSide<0?arc*38:0,0);
            右门.localRotation=Quaternion.Euler(0,doorSide>0?-arc*38:0,0);
            红色制动灯.SetActive((Driver||Arriving) && (Braking||Kph<1));
            白色倒车灯.SetActive(Driver&&Reverse);
            float fraction=Kph/前进限速;
            bool dash=Driver && Inside && !RearView;
            StreamMirror(dash);
            for(int i=0;i<仪表格.Length;i++)仪表格[i].gameObject.SetActive(dash && i<=fraction*仪表格.Length);
            int readout=dash?Mathf.Clamp(Mathf.RoundToInt(Kph),0,999):-1;
            if(readout!=displayed && 车速表?.Length==3 && 数码字形?.Length==10){
                displayed=readout;
                for(int i=2;i>=0;i--){
                    var digit=车速表[i];
                    digit.gameObject.SetActive(dash);
                    if(dash){digit.sharedMesh=数码字形[readout%10];readout/=10;}
                }
            }
            sounds.Run(Driver||Arriving,Mathf.Abs(drive),Kph,Handbrake&&WheelsOnGround>=2,音量);
            if(!Driver)return;
            Driver.SyncSeat(this);
            MoveCamera(Driver.eye);
        }
        void MoveCamera(Camera cam)
        {
            float dt=Time.deltaTime;
            if(Time.time>manualUntil && Kph>3){
                orbit=Mathf.LerpAngle(orbit,0,1-Mathf.Exp(-dt*3.8f));
                elevation=Mathf.Lerp(elevation,0,1-Mathf.Exp(-dt*3.8f));
            }
            float boost=Mathf.Clamp01(Kph/110);
            shake=Mathf.MoveTowards(shake,0,dt*.45f);
            Vector3 jitter=new Vector3(Mathf.Cos(Time.time*68),Mathf.Sin(Time.time*81),0)*shake;
            if(RearView){
                // Look from the rear lip. Shorten the arm if the bumper is up against a wall.
                var view=transform.TransformPoint(0,1.22f,-2.08f);
                int hits=Physics.SphereCastNonAlloc(view,.085f,-transform.forward,cameraHits,.43f,~0,QueryTriggerInteraction.Ignore);
                float arm=.43f;
                for(int j=0;j<hits;j++){
                    var hit=cameraHits[j];
                    if(hit.rigidbody!=Body)arm=Mathf.Min(arm,Mathf.Max(0,hit.distance-.03f));
                }
                cam.fieldOfView=72;
                cam.transform.SetPositionAndRotation(view-transform.forward*arm,transform.rotation*Quaternion.Euler(10,180,0));
                return;
            }
            cam.fieldOfView=(Inside?座舱视角:60)+boost*6;
            if(Inside){
                cam.transform.SetPositionAndRotation(驾驶视点.position+jitter*.37f,
                    transform.rotation*Quaternion.Euler(2+elevation,orbit,0));
                return;
            }
            steeringYaw=Mathf.LerpAngle(steeringYaw,transform.eulerAngles.y,1-Mathf.Exp(-dt*10));
            var rotation=Quaternion.Euler(12+elevation,steeringYaw+orbit,0);
            var pivot=transform.TransformPoint(0,1.24f,.38f);
            Vector3 direction=rotation*Vector3.back;
            float dist=跟车距离+.63f*boost;
            int n=Physics.SphereCastNonAlloc(pivot,.24f,direction,cameraHits,dist,~0,QueryTriggerInteraction.Ignore);
            for(int j=0;j<n;j++){
                var hit=cameraHits[j];
                if(hit.rigidbody==Body || hit.collider.transform.IsChildOf(Driver.transform))continue;
                dist=Mathf.Min(dist,Mathf.Max(.12f,hit.distance-.12f));
            }
            if(dist<3.04f){
                cam.transform.SetPositionAndRotation(驾驶视点.position,transform.rotation*Quaternion.Euler(2,0,0));
                cam.fieldOfView=座舱视角;
                车窗.SetActive(false);
            }else{
                车窗.SetActive(true);
                cam.transform.SetPositionAndRotation(pivot+direction*dist+jitter,rotation);
            }
        }
    }
}
