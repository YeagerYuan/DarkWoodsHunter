using UnityEngine;
namespace DarkWoods
{
    public class SampleGrenade : MonoBehaviour
    {
        Hunter source;
        public static void Throw(Vector3 origin,Vector3 dir,Hunter owner=null)
        {
            var g=Effects.Shape("榴弹",PrimitiveType.Sphere,null,origin,Vector3.one*.15f,new Color(.8f,.55f,.13f),true);
            g.AddComponent<SampleGrenade>().source=owner;
            var b=g.AddComponent<Rigidbody>();
            b.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
            b.linearVelocity=dir*22+Vector3.up*2;
        }
        void Start(){Invoke(nameof(Detonate),2.5f);}
        void OnCollisionEnter(Collision c){if(!c.collider.GetComponentInParent<Hunter>())Detonate();}
        void Detonate()
        {
            if(!enabled)return;
            enabled=false;
            var seen=new System.Collections.Generic.HashSet<Monster>();
            var obstacles=new System.Collections.Generic.HashSet<BreakableBarrier>();
            foreach(var c in Physics.OverlapSphere(transform.position,4))
            {
                var barrier=c.GetComponentInParent<BreakableBarrier>();
                if(barrier && obstacles.Add(barrier))barrier.Strike(null);
                var m=c.GetComponentInParent<Monster>();
                if(m && seen.Add(m))
                {
                    if(source)source.HitSample(m,c,c.bounds.ClosestPoint(transform.position),90,1);
                    else m.Hit(c,0,90,1);
                }
                var t=c.GetComponentInParent<ArenaObject>();
                if(t)t.TargetHit(90,source,c.bounds.ClosestPoint(transform.position));
            }
            var flash=Effects.Shape("爆炸",PrimitiveType.Sphere,null,transform.position,Vector3.one*2,new Color(1,.5f,.09f));
            Destroy(flash,.12f);
            Destroy(gameObject);
        }
    }
}
