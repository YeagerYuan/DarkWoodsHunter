using UnityEngine;
namespace DarkWoods
{
    public class EnemyBolt : MonoBehaviour
    {
        public Shot kind; public int polarity; public float damage;
        Vector3 direction;float speed,turn,expires; Transform owner;
        public static EnemyBolt Fire(Monster source,Shot type,int color,Vector3 position,Vector3 target,float velocity,float hit,float turnRate=120)
        {
            return FireFrom(source ? source.transform : null, type, color, position, target, velocity, hit, turnRate);
        }
        public static EnemyBolt FireFrom(Transform source,Shot type,int color,Vector3 position,Vector3 target,float velocity,float hit,float turnRate)
        {
            var root=new GameObject(type.ToString());
            if (source && source.gameObject.scene != root.scene)
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root,source.gameObject.scene);root.transform.position=position;
            var b=root.AddComponent<EnemyBolt>();b.owner=source;b.kind=type;b.polarity=type==Shot.空中追踪?-1:color;b.damage=hit;b.speed=velocity;b.turn=turnRate;b.direction=(target-position).normalized;b.expires=Time.time+14;
            Color tint=type==Shot.空中追踪?Color.white:Effects.Polar(color);
            var body=Effects.Shape("弹体",PrimitiveType.Sphere,root.transform,Vector3.zero,type==Shot.机械鼠?new Vector3(.29f,.22f,.48f):Vector3.one*.20f,tint,true);body.GetComponent<Collider>().isTrigger=true;
            if(type==Shot.机械鼠){Effects.Shape("头",PrimitiveType.Sphere,root.transform,new Vector3(0,.02f,.23f),new Vector3(.19f,.16f,.23f),tint);foreach(int side in new[]{-1,1})Effects.Shape("耳",PrimitiveType.Sphere,root.transform,new Vector3(side*.085f,.12f,.18f),Vector3.one*.10f,tint);Effects.Shape("尾",PrimitiveType.Capsule,root.transform,new Vector3(0,0,-.32f),new Vector3(.035f,.17f,.035f),tint).transform.localRotation=Quaternion.Euler(82,0,0);}
            CombatVfx.Bolt(root.transform,body.GetComponent<Renderer>(),tint,type==Shot.机械鼠);return b;
        }
        void Update()
        {
            var h=Hunter.Current;if(!h||Time.time>expires){Destroy(gameObject);return;}
            var p=transform.position;var target=h.transform.position+Vector3.up*(kind==Shot.机械鼠?.12f:.9f);
            if(kind!=Shot.直线){var d=target-p;if(kind==Shot.机械鼠)d.y=0;direction=Vector3.RotateTowards(direction,d.normalized,turn*Mathf.Deg2Rad*Time.deltaTime,1).normalized;}
            if(kind==Shot.机械鼠){direction.y=0;direction.Normalize();if(Physics.Raycast(p+Vector3.up*.6f,Vector3.down,out var ground,2,-1,QueryTriggerInteraction.Ignore))p.y=ground.point.y+.13f;}
            float step=speed*Time.deltaTime;
            if(direction.sqrMagnitude>0){if(Physics.SphereCast(p,.055f,direction,out var hit,step,-1,QueryTriggerInteraction.Ignore) && (!owner || !hit.transform.IsChildOf(owner)))
            {CombatVfx.Burst(hit.point,kind==Shot.空中追踪?Color.white:Effects.Polar(polarity),6);if(hit.collider.GetComponentInParent<Hunter>())h.Hit(damage,polarity,kind,direction);Destroy(gameObject);return;}
            transform.rotation=Quaternion.LookRotation(direction);}
            var next=p+direction*step;var nearest=Vector3.Lerp(p,next,Mathf.Clamp01(Vector3.Dot(target-p,next-p)/Mathf.Max(.000001f,(next-p).sqrMagnitude)));
            if(Vector3.Distance(nearest,target)<.46f){h.Hit(damage,polarity,kind,direction);Destroy(gameObject);return;}transform.position=next;
        }
        public bool Intercept(int color){if(kind!=Shot.机械鼠||color!=polarity)return false;CombatVfx.Burst(transform.position,Effects.Polar(color),16);if(Hunter.Current)Hunter.Current.Sound(color==0?"S_RatRed":"S_RatBlue");Destroy(gameObject);return true;}
    }
}
