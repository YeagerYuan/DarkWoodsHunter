using UnityEngine;

namespace DarkWoods
{
    // All queries use the actual level colliders. Roads on top of a basement must not steal an exit.
    public static class VehicleSpace
    {
        static readonly RaycastHit[] hits=new RaycastHit[40];
        static readonly Collider[] nearby=new Collider[48];
        static readonly float[] doors={.1f,-.69f,.86f,-1.32f,1.36f};
        static readonly float[] angles={0,36,-36,75,-75,115,-115,180};
        static bool Own(Collider c,TideCar car)=>car && c.attachedRigidbody==car.Body;
        static bool Floor(Vector3 p,TideCar car,out RaycastHit support,float above=1.26f,float below=1.33f)
        {
            support=default;float min=float.MaxValue;
            int count=Physics.RaycastNonAlloc(p+Vector3.up*above,Vector3.down,hits,above+below,~0,QueryTriggerInteraction.Ignore);
            for(int j=0;j<count;j++){
                var hit=hits[j];
                if(Own(hit.collider,car)||hit.distance>=min)continue;
                support=hit;min=hit.distance;
            }
            return min<float.MaxValue && !support.rigidbody && support.normal.y>.865f;
        }
        static bool ClearSegment(Vector3 from,Vector3 to,TideCar car,Hunter person)
        {
            var delta=to-from;
            int count=Physics.SphereCastNonAlloc(from,.16f,delta.normalized,hits,delta.magnitude,~0,QueryTriggerInteraction.Ignore);
            if(count==hits.Length)return false;
            for(int j=0;j<count;j++){
                var c=hits[j].collider;
                if(Own(c,car) || (person && c.transform.IsChildOf(person.transform)))continue;
                return false;
            }
            return true;
        }
        public static TideCar FindDoor(Hunter h,out int side)
        {
            side=0;
            if(!h.Grounded)return null;
            float best=2.52f*2.52f;
            var player=h.transform.position;
            TideCar choice=null;
            foreach(var car in TideCar.Fleet){
                if(!car || car.gameObject.scene!=h.gameObject.scene || !car.CanBoard)continue;
                var local=car.transform.InverseTransformPoint(player);
                if(Mathf.Abs(local.y)>.99f || Mathf.Abs(local.z)>2.04f || Mathf.Abs(local.x)<.87f)continue;
                int s=local.x>0?1:-1;
                var edge=car.transform.TransformPoint(s*1.065f,1,.06f);
                var mid=player+Vector3.up;
                float distance=(mid-edge).sqrMagnitude;
                if(distance>best||!ClearSegment(mid,edge,car,h))continue;
                choice=car;best=distance;side=s;
            }
            return choice;
        }
        static bool ExitSlot(TideCar car,int side,float z,out Vector3 result)
        {
            result=default;
            var door=car.transform.TransformPoint(side*.86f,1,.1f);
            var p=car.transform.TransformPoint(side*1.89f,0,z);
            if(!Floor(p,car,out var ground)||Mathf.Abs(ground.point.y-p.y)>.59f)return false;
            p=ground.point+Vector3.up*.065f;
            if(!ClearSegment(door,p+Vector3.up*.96f,car,null) || !ClearSegment(door-Vector3.up*.49f,p+Vector3.up*.47f,car,null))return false;
            if(Physics.CheckCapsule(p+Vector3.up*.36f,p+Vector3.up*1.46f,.356f,~0,QueryTriggerInteraction.Ignore))return false;
            result=p;return true;
        }
        public static bool Exit(TideCar car,int preferred,out Vector3 at,out int side)
        {
            for(int j=0;j<2;j++){
                side=j==0?preferred:-preferred;
                foreach(float z in doors)if(ExitSlot(car,side,z,out at))return true;
            }
            at=default;side=0;return false;
        }
        public static bool ClearBay(Vector3 origin,Quaternion q,TideCar car)
        {
            int n=Physics.OverlapBoxNonAlloc(origin+q*Vector3.up*1.04f,new Vector3(1.19f,.856f,2.63f),nearby,q,~0,QueryTriggerInteraction.Ignore);
            if(n==nearby.Length)return false;
            for(int j=0;j<n;j++)if(!Own(nearby[j],car))return false;
            return true;
        }
        // Test a swept body volume, including low kerbs, before committing to a short arrival.
        // Keep the caller in this test: the car may not roll through the player.
        internal static bool ClearLane(Vector3 p,Quaternion q,TideCar car,float ahead)
        {
            int count=Physics.BoxCastNonAlloc(p+q*Vector3.up*1.04f,
                new Vector3(1.15f,.78f,2.49f),q*Vector3.forward,hits,q,ahead,~0,QueryTriggerInteraction.Ignore);
            if(count==hits.Length)return false;
            for(int j=0;j<count;j++)if(!Own(hits[j].collider,car))return false;
            return true;
        }
        internal static bool Arrival(Vector3 bay,Quaternion heading,TideCar car,out Vector3 start,out Quaternion direction)
        {
            start=bay;direction=heading;
            if((heading*Vector3.up).y<.998f)return false;
            for(int side=0;side<2;side++){
                var q=side==0?heading:heading*Quaternion.Euler(0,180,0);
                var f=q*Vector3.forward;
                var origin=bay-f*8;
                if(!ClearLane(origin,q,car,8.45f))continue;
                bool ok=true;
                for(int step=0;step<4;step++){
                    var test=origin+f*(step*2);
                    if(!TryPlace(test,f,car,out var spot,out var tangent)||
                        Mathf.Abs(spot.y-test.y)>.11f||Quaternion.Angle(q,tangent)>3){ok=false;break;}
                }
                if(!ok)continue;
                start=origin;direction=q;return true;
            }
            return false;
        }
        static bool TryPlace(Vector3 test,Vector3 forward,TideCar car,out Vector3 position,out Quaternion heading)
        {
            position=default;heading=Quaternion.identity;
            if(!Floor(test,car,out var ground,1.4f,2.1f))return false;
            heading=Quaternion.LookRotation(Vector3.ProjectOnPlane(forward,ground.normal),ground.normal);
            var p=ground.point+ground.normal*.062f;
            if(!ClearBay(p,heading,car))return false;
            for(int a=-1;a<=1;a+=2)for(int b=-1;b<=1;b+=2){
                var t=p+heading*new Vector3(a*.926f,0,b*1.56f);
                if(!Floor(t,car,out var h)||Mathf.Abs(t.y-h.point.y)>.202f)return false;
            }
            // Leave both side margins clear so the called vehicle can actually be entered.
            for(int a=-1;a<=1;a+=2){
                var t=p+heading*new Vector3(a*1.94f,0,0);
                if(!Floor(t,car,out var h)||Mathf.Abs(t.y-h.point.y)>.38f)return false;
                if(Physics.CheckCapsule(t+Vector3.up*.52f,t+Vector3.up*1.65f,.38f,~0,QueryTriggerInteraction.Ignore))return false;
            }
            position=p;
            return true;
        }
        public static bool FindParking(Vector3 src,Vector3 front,TideCar car,out Vector3 pos,out Quaternion rot,bool reset=false,Hunter caller=null)
        {
            front.y=0;front=front.sqrMagnitude<.01f?Vector3.forward:front.normalized;
            var axis=Mathf.Abs(front.x)>Mathf.Abs(front.z)?Vector3.right*Mathf.Sign(front.x):Vector3.forward*Mathf.Sign(front.z);
            if(reset&&TryPlace(src,axis,car,out pos,out rot))return true;
            for(int k=0;k<3;k++){
                foreach(float angle in angles){
                    var p=src+Quaternion.Euler(0,angle,0)*front*(5.7f+3.1f*k);
                    // A sphere sweep that starts inside the caller's capsule reports a hit at distance zero.
                    // Exclude that one character only. Final bay checks must still include their capsule.
                    if(!ClearSegment(src+Vector3.up*1.03f,p+Vector3.up*1.03f,car,caller))continue;
                    if(TryPlace(p,axis,car,out pos,out rot)||TryPlace(p,Vector3.Cross(Vector3.up,axis),car,out pos,out rot))return true;
                }
            }
            pos=default;rot=Quaternion.identity;return false;
        }
    }
}
