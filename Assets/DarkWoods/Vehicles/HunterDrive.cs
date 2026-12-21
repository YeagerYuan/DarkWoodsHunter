using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace DarkWoods
{
    public partial class Hunter
    {
        public TideCar Vehicle {get;private set;}
        public bool Driving=>Vehicle;
        public TideCar CarAtDoor {get;private set;}
        public TideCar MarkedCar {get;private set;}
        internal string DriveStatus {get;private set;}
        internal float StatusEnd {get;private set;}
        internal bool HideVehicleUi
        {
            get{
                #if UNITY_EDITOR || DEVELOPMENT_BUILD
                if(dev && (dev.Popup||dev.Flying||dev.HideHud))return true;
                #endif
                return Frozen||wheel;
            }
        }
        int doorSide=-1;
        GameObject streetBody;
        float originalField,resetHeld,retrySummon;
        bool PendingReload=>reloadEnd>Time.time;
        internal void DriveNotice(string text,float duration=2.2f){DriveStatus=text;StatusEnd=Time.unscaledTime+duration;}
        TideCar ClosestCar()
        {
            float best=float.MaxValue;
            TideCar choice=null;
            foreach(var car in TideCar.Fleet){
                if(!car||car.gameObject.scene!=gameObject.scene||car.Driver)continue;
                if(car.Arriving)return car;
                float d=(car.transform.position-transform.position).sqrMagnitude;
                if(d<best){best=d;choice=car;}
            }
            return choice;
        }
        public bool SummonCar()
        {
            if(Driving||Frozen||wheel||!Grounded||Time.time<retrySummon)return false;
            var target=ClosestCar();
            if(!target)return false;
            retrySummon=Time.time+.8f;
            if(target.Arriving){DriveNotice("车辆正在驶近");return false;}
            if(Vector3.Distance(target.transform.position,transform.position)<4.25f && target.CanBoard){
                DriveNotice("载具就在附近，请靠近侧门");return false;
            }
            if(target.Kph>4.5f){DriveNotice("车辆尚未停稳");return false;}
            if(!VehicleSpace.FindParking(transform.position,transform.forward,target,out var p,out var r,caller:this)){
                DriveNotice("空间不足，请在开阔路面呼叫");return false;
            }
            target.CallTo(this,p,r);
            MarkedCar=target;
            return true;
        }
        public bool TryBoard()
        {
            if((TrafficNexus.Instance && TrafficNexus.Instance.Active)||Driving||Frozen||wheel||Sliding||Dashing||Healing||PendingReload||landing||!motor.enabled)return false;
            var car=VehicleSpace.FindDoor(this,out var side);
            if(!car)return false;
            Vehicle=car;MarkedCar=car;CarAtDoor=null;doorSide=side;
            Scope=0;
            originalField=HarbourFov(BaseFov);
            RestoreFlight();guard=false;guardPose=0;vertical=crouch=slideLean=recoil=0;
            falling=false;peak=transform.position.y;
            resetHeld=0;LocalMoveVelocity=Vector3.zero;
            motor.enabled=false;
            motor.height=1.8f;motor.center=Vector3.up*.9f;
            if(weaponMount)weaponMount.gameObject.SetActive(false);
            streetBody=transform.Find("第三人称角色模型")?.gameObject;
            if(streetBody)streetBody.SetActive(false);
            car.Board(this,doorSide);SyncSeat(car);Lock(true);
            DriveNotice("驾驶中    C  切换视角    右键  回看",1.7f);
            return true;
        }
        internal void SyncSeat(TideCar car)
        {
            if(Vehicle==car)transform.SetPositionAndRotation(car.transform.position,Quaternion.Euler(0,car.transform.eulerAngles.y,0));
        }
        public bool TryLeave()
        {
            if(!Vehicle)return false;
            if(Vehicle.Kph>Vehicle.ExitKph||Vehicle.WheelsOnGround<2||Vehicle.transform.up.y<.74f){
                DriveNotice("请先停车  /  卡住时长按 R 复位");return false;
            }
            if(!VehicleSpace.Exit(Vehicle,doorSide,out var pos,out var actual)){
                DriveNotice("两侧都没有下车空间，请挪动车辆");return false;
            }
            doorSide=actual;
            var heading=Quaternion.Euler(0,Vehicle.transform.eulerAngles.y,0);
            ResumeWalking(pos,heading);DriveNotice("已驻车",1.2f);return true;
        }
        internal void LostVehicle(TideCar car)
        {
            if(Vehicle!=car||!this||!motor||!arena||!gameObject.scene.isLoaded)return;
            ResumeWalking(arena.spawnPosition,arena.EntryRotation);
        }
        internal void ResumeWalking(Vector3 position,Quaternion heading)
        {
            if(!Vehicle)return;
            var ap=Vehicle.GetComponent<TideCarAutopilot>();
            if(ap&&ap.Active)ap.Cancel(null);
            var car=Vehicle;Vehicle=null;
            car.Park(doorSide);resetHeld=0;
            transform.SetPositionAndRotation(position,heading);
            falling=false;peak=position.y;
            pitch=vertical=0;carriedVelocity=Vector3.zero;
            motor.enabled=true;
            if(streetBody)streetBody.SetActive(true);
            if(weaponMount)weaponMount.gameObject.SetActive(!ThirdPersonPreview);
            eye.fieldOfView=originalField;UpdateCameraTransform();
            Lock(true);
        }
        bool DriveTick()
        {
            if(!Vehicle && ((TrafficNexus.Instance && TrafficNexus.Instance.Active)||TideCar.Fleet.Count==0)){CarAtDoor=null;MarkedCar=null;return false;}
            var kb=Keyboard.current;
            if(health<=0){
                if(Vehicle)ResumeWalking(arena.spawnPosition,arena.EntryRotation);
                return false;
            }
            if(!Vehicle){
                #if UNITY_EDITOR || DEVELOPMENT_BUILD
                if(dev&&(dev.Flying||dev.Popup))return false;
                #endif
                if(Frozen||wheel)return false;
                MarkedCar=ClosestCar();
                if(!MarkedCar)return false;
                CarAtDoor=VehicleSpace.FindDoor(this,out _);
                var nearbyDoor = PassageDoor.Nearby(this);
                if(CarAtDoor && A("Inspect").WasPressedThisFrame() && !MemoryTerminal.Nearby(this) && !(nearbyDoor && !nearbyDoor.Locked) && !arena.Nearby(this)){
                    if(!TryBoard())DriveNotice("请先站稳并结束当前动作");
                    return true;
                }
                if(kb!=null && kb.gKey.wasPressedThisFrame)SummonCar();
                return false;
            }
            if(cinematic)return true;
            var autopilot=Vehicle.GetComponent<TideCarAutopilot>();
            if(map){
                if(!autopilot||!autopilot.Active)Vehicle.SetDrive(Vector2.zero,true);
                return true;
            }
            if(A("Restart").WasPressedThisFrame()){
                if(InHarbour && Time.unscaledTime>restartConfirmUntil){
                    restartConfirmUntil=Time.unscaledTime+2.5f;
                    DriveNotice("再按一次 P 重置灰潮港场景",2.5f);
                    return true;
                }
                ResumeWalking(arena.spawnPosition,arena.EntryRotation);
                ReloadCurrentScene();return true;
            }
            if(A("Inspect").WasPressedThisFrame()){TryLeave();return true;}
            if(kb!=null){
                if(kb.cKey.wasPressedThisFrame){Vehicle.SetCockpit(!Vehicle.Inside);DriveNotice(Vehicle.Inside?"驾驶舱视角":"跟车视角",1);}
                if(kb.lKey.wasPressedThisFrame)Vehicle.ToggleLights(!Vehicle.Lights);
                if(kb.hKey.wasPressedThisFrame)Vehicle.Horn();
            }
            if(A("Reload").IsPressed() && Vehicle.Kph<6){
                resetHeld+=Time.deltaTime;
                if(resetHeld>.12f&&resetHeld<1.05f)DriveNotice("复位中  "+Mathf.RoundToInt(resetHeld/1.05f*100)+"%",.2f);
                if(resetHeld>=1.05f&&resetHeld<5){
                    if(autopilot&&autopilot.Active)autopilot.Cancel(null);
                    DriveNotice(Vehicle.Recover()?"车辆已复位":"附近没有安全位置");
                    resetHeld=10;
                }
            }else resetHeld=0;
            Vehicle.RearView=Mouse.current!=null&&Mouse.current.rightButton.isPressed;
            if(!Vehicle.RearView)Vehicle.Look(Look()*(.094f*sensitivity));
            var move=A("Move").ReadValue<Vector2>();
            bool hand=A("Jump").IsPressed();
            if(autopilot&&autopilot.Active){
                if(move.sqrMagnitude>.04f||hand){
                    autopilot.Cancel("已切换回手动驾驶");
                    Vehicle.SetDrive(move,hand);
                }
            }else{
                Vehicle.SetDrive(move,hand);
            }
            return true;
        }
    }
}
