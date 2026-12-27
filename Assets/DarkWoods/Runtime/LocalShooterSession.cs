using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
namespace DarkWoods
{
    // The original shooter sample allows one to four local players; its default is one.
    public class LocalShooterSession : MonoBehaviour
    {
        readonly List<Guest> guests=new List<Guest>();
        Arena arena; Hunter host;
        class Guest
        {
            public int device,team,rounds=12;public float health=100,pitch,fall,nextShot,revive;
            public GameObject root;public Camera camera;public CharacterController motor;public Vector3 start;
            public string readout;
            public float displayedHealth;
            public int displayedRounds;
        }
        public int[] scores=new int[2];
        public void Configure(Arena world,Hunter main,int count){
            arena=world;host=main;foreach(var p in guests)if(p.root)Destroy(p.root);guests.Clear();
            count=Mathf.Clamp(count,1,4);main.eye.rect=Viewport(0,count);
            var starts=System.Array.FindAll(world.objects,o=>o.类型==Role.出生点);
            for(int n=1;n<count;n++){
                var start=starts[n%starts.Length].transform;var p=new Guest{device=n-1,team=n%2,start=start.position};
                p.root=new GameObject("本地玩家 "+(n+1));p.root.transform.SetPositionAndRotation(start.position,start.rotation);
                p.motor=p.root.AddComponent<CharacterController>();p.motor.height=1.8f;p.motor.center=Vector3.up*.9f;p.motor.radius=.34f;p.motor.minMoveDistance=0;
                var cam=new GameObject("分屏相机 "+(n+1));cam.transform.SetParent(p.root.transform,false);cam.transform.localPosition=Vector3.up*1.63f;p.camera=cam.AddComponent<Camera>();p.camera.CopyFrom(main.eye);p.camera.rect=Viewport(n,count);p.camera.depth=main.eye.depth+n;
                if(arena.library.示例武器!=null&&arena.library.示例武器.Length>1){var v=Instantiate(arena.library.示例武器[1],cam.transform);v.transform.localPosition=new Vector3(.14f,-.18f,.36f);foreach(var c in v.GetComponentsInChildren<Collider>())c.enabled=false;}
                var body=Effects.Shape("队伍",PrimitiveType.Capsule,p.root.transform,Vector3.up*.9f,new Vector3(.6f,.8f,.6f),Effects.Polar(p.team));
                body.GetComponent<Renderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.On;guests.Add(p);
            }
        }
        static Rect Viewport(int n,int count){
            if(count==1)return new Rect(0,0,1,1);if(count==2)return new Rect(0,n==0?.5f:0,1,.5f);
            return new Rect((n%2)*.5f,n<2?.5f:0,.5f,.5f);
        }
        public bool DamageGuest(Collider collider,int team,float amount){
            var p=guests.Find(g=>collider.transform.IsChildOf(g.root.transform));if(p==null)return false;
            if(p.team!=team&&p.health>0){p.health-=amount;if(p.health<=0){scores[team]++;p.revive=Time.time+3;}}return true;
        }
        void Update(){
            if(Time.timeScale<=0)return;
            foreach(var p in guests){
                if(p.health<=0){if(Time.time>=p.revive){p.motor.enabled=false;p.root.transform.position=p.start;p.motor.enabled=true;p.health=100;p.rounds=12;}continue;}
                var pad=p.device<Gamepad.all.Count?Gamepad.all[p.device]:null;Vector2 axis=pad!=null?pad.leftStick.ReadValue():Vector2.zero;
                if(pad!=null){var look=pad.rightStick.ReadValue()*150*Time.deltaTime;p.root.transform.Rotate(0,look.x,0);p.pitch=Mathf.Clamp(p.pitch-look.y,-85,85);p.camera.transform.localRotation=Quaternion.Euler(p.pitch,0,0);
                    if(pad.buttonSouth.wasPressedThisFrame&&p.motor.isGrounded)p.fall=6.4f;
                    if(pad.buttonWest.wasPressedThisFrame)p.rounds=12;
                    if(pad.rightTrigger.wasPressedThisFrame&&p.rounds>0&&Time.time>=p.nextShot){p.nextShot=Time.time+.23f;p.rounds--;
                        if(Physics.Raycast(p.camera.transform.position,p.camera.transform.forward,out var hit,140,-1,QueryTriggerInteraction.Ignore)){
                            if(hit.collider.GetComponentInParent<Hunter>()&&p.team!=0){float hp=host.health;host.Hit(25,p.team,Shot.直线,p.camera.transform.forward);if(hp>0&&host.health<=0)scores[p.team]++;}
                            else if(!DamageGuest(hit.collider,p.team,25)){var m=hit.collider.GetComponentInParent<Monster>();if(m)m.Hit(hit.collider,p.team,25,2);}
                        }}
                }
                if(p.motor.isGrounded&&p.fall<0)p.fall=-1;p.fall-=18*Time.deltaTime;float speed=pad!=null&&pad.leftStickButton.isPressed?6.5f:3.3f;
                p.motor.Move((p.root.transform.TransformDirection(new Vector3(axis.x,0,axis.y))*speed+Vector3.up*p.fall)*Time.deltaTime);
            }
        }
        GUIStyle guestLabel;
        static void Fill(Rect rect,Color color) =>
            GUI.DrawTexture(rect,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,color,0,0);

        void OnGUI()
        {
            if(guests.Count==0 || Event.current.type!=EventType.Repaint)return;
            guestLabel ??= new GUIStyle
            {
                font=HunterHUD.UiFont,fontSize=15,alignment=TextAnchor.MiddleCenter,
                clipping=TextClipping.Clip,normal={textColor=EndflowerUI.Ivory}
            };
            foreach(var p in guests)
            {
                var view=p.camera.pixelRect;
                var strip=new Rect(view.x+12,Screen.height-view.yMax+8,Mathf.Min(206,view.width-24),32);
                if(strip.width<=0)continue;
                if(p.readout==null || p.displayedHealth!=p.health || p.displayedRounds!=p.rounds)
                {
                    p.displayedHealth=p.health;p.displayedRounds=p.rounds;
                    p.readout=$"玩家 {p.device+2}    /    HP {Mathf.Max(0,p.health):0}    /    {p.rounds:00} / 12";
                }
                Fill(strip,EndflowerUI.ObsidianSoft);
                Fill(new Rect(strip.x,strip.y,3,strip.height),EndflowerUI.PolarityAccent(p.team));
                GUI.Label(strip,p.readout,guestLabel);
                var life=new Rect(strip.x,strip.yMax,strip.width,2);
                Fill(life,EndflowerUI.Hairline);
                life.width*=Mathf.Clamp01(p.health/100);
                if(life.width>0)Fill(life,EndflowerUI.Ivory);

                float x=Mathf.Round(view.center.x),y=Mathf.Round(Screen.height-view.center.y);
                Fill(new Rect(x-7,y-2,14,4),EndflowerUI.ObsidianSoft);
                Fill(new Rect(x-2,y-7,4,14),EndflowerUI.ObsidianSoft);
                Fill(new Rect(x-6,y-1,12,2),EndflowerUI.Ivory);
                Fill(new Rect(x-1,y-6,2,12),EndflowerUI.Ivory);
            }
        }
    }
}
