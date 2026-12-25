using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkWoods
{
    /// <summary>Travels up the outside of the shaft, then extends inwards above the open furnace.</summary>
    [DefaultExecutionOrder(100)]
    public sealed class P15Hoist : MonoBehaviour
    {
        public Transform Deck { get; private set; }
        static readonly Vector3 Dock = new(10f, .12f, 0);
        static readonly Vector3 High = new(10f, 16f, 0);
        static readonly Vector3 Tip = new(5f, 16f, 0);
        Monster boss;
        CharacterController passenger;
        Material steel, trim, ochre, glow;
        float progress, abandoned;
        bool returning, boarded;
        const float Travel = 5.6f;

        internal static P15Hoist Build(Monster owner, PortFoundry room)
        {
            var g = new GameObject("炉顶检修升降台");
            SceneManager.MoveGameObjectToScene(g, owner.gameObject.scene);
            g.transform.SetParent(room.transform,false);
            g.transform.position = owner.transform.position;
            var lift = g.AddComponent<P15Hoist>();
            lift.boss = owner;
            lift.Assemble();
            return lift;
        }

        // Build in metres so each foundry material samples the same triplanar scale as the boss.
        // One mesh per material per moving assembly, with collision kept independent of the trim.
        sealed class Panels
        {
            readonly List<Vector3> points = new();
            readonly List<int> triangles = new();
            static readonly Vector3[] axis = { Vector3.right, Vector3.up, Vector3.forward };
            void Face(Vector3 normal, Vector3 a, Vector3 b, Vector3 c, Vector3? d = null)
            {
                bool forward = Vector3.Dot(Vector3.Cross(b-a, c-a), normal) >= 0;
                int n = points.Count;
                points.Add(a);
                points.Add(b);
                points.Add(c);
                if (d.HasValue) points.Add(d.Value);
                void Tri(int x, int y)
                {
                    triangles.Add(n);
                    triangles.Add(n+(forward ? x : y));
                    triangles.Add(n+(forward ? y : x));
                }
                Tri(1,2);
                if (d.HasValue) Tri(2,3);
            }
            public void Beveled(Vector3 p, Vector3 dimensions, float angle)
            {
                var rotation = Quaternion.AngleAxis(angle,Vector3.up);
                Vector3 h = dimensions*.5f;
                float cut = Mathf.Min(.038f, Mathf.Min(h.x,Mathf.Min(h.y,h.z))*.32f);
                var b = h-Vector3.one*cut;
                for (int i=0; i<3; i++)
                {
                    int j=(i+1)%3, k=(i+2)%3;
                    var x = rotation*axis[i];
                    var y = rotation*axis[j];
                    var z = rotation*axis[k];
                    for (int s=-1; s<=1; s+=2)
                    {
                        var c = p+x*(h[i]*s);
                        var dy = y*b[j];
                        var dz = z*b[k];
                        Face(x*s,c-dy-dz,c+dy-dz,c+dy+dz,c-dy+dz);
                        for (int t=-1;t<=1;t+=2)
                        {
                            var a = c+dy*t;
                            var d = a+(y*t-x*s)*cut;
                            Face(x*s+y*t,a-dz,d-dz,d+dz,a+dz);
                            if (i!=0) continue;
                            for (int u=-1;u<=1;u+=2)
                                Face(x*s+y*t+z*u,a+dz*u,d+dz*u,a+dz*u+(z*u-x*s)*cut);
                        }
                    }
                }
            }
            public void Rod(Vector3 a, Vector3 b, float radius, int sides)
            {
                var dir = (b-a).normalized;
                Vector3 u = Vector3.Cross(dir, Mathf.Abs(dir.y)>.9f ? Vector3.forward : Vector3.up).normalized * radius;
                Vector3 v = Vector3.Cross(dir,u);
                Vector3 prev = u;
                for (int i=1; i<=sides; i++)
                {
                    float angle=2*Mathf.PI*i/sides;
                    Vector3 next=u*Mathf.Cos(angle)+v*Mathf.Sin(angle);
                    Face(prev+next,a+prev,b+prev,b+next,a+next);
                    Face(dir,b,b+prev,b+next);
                    Face(-dir,a,a+prev,a+next);
                    prev=next;
                }
            }
            public Mesh Build()
            {
                var m = new Mesh { name = "检修台装甲" };
                if(points.Count>=65535)m.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
                m.SetVertices(points);
                m.SetTriangles(triangles,0);
                m.RecalculateNormals();
                m.RecalculateBounds();
                return m;
            }
        }

        readonly Dictionary<(Transform owner, Material skin), Panels> groups = new();
        readonly List<Mesh> meshes = new();
        Panels Group(Transform parent, Material mat)
        {
            if (!groups.TryGetValue((parent,mat),out var p)) groups[(parent,mat)]=p=new Panels();
            return p;
        }
        void Flush()
        {
            foreach (var pair in groups)
            {
                var g = new GameObject("装配 · "+pair.Key.skin.name);
                g.transform.SetParent(pair.Key.owner,false);
                Mesh mesh = pair.Value.Build();
                meshes.Add(mesh);
                g.AddComponent<MeshFilter>().sharedMesh=mesh;
                var mr=g.AddComponent<MeshRenderer>();
                mr.sharedMaterial=pair.Key.skin;
                if(pair.Key.skin==ochre)
                {
                    var props=new MaterialPropertyBlock();
                    props.SetColor("_BaseColor",ochre.GetColor("_BaseColor")*.81f);
                    mr.SetPropertyBlock(props);
                }
            }
            groups.Clear();
        }
        void OnDestroy()
        {
            foreach (var mesh in meshes) if (mesh) Destroy(mesh);
        }
        void Part(Transform parent, string label, Vector3 point, Vector3 size, Material mat, bool solid=false, float yaw=0)
        {
            Group(parent,mat).Beveled(point,size,yaw);
            if (!solid) return;
            var g = new GameObject(label);
            g.transform.SetParent(parent,false);
            g.transform.localPosition=point;
            g.AddComponent<BoxCollider>().size=size;
        }

        void Assemble()
        {
            steel = Resources.Load<Material>("P15/Steel");
            trim = Resources.Load<Material>("P15/Trim");
            ochre = Resources.Load<Material>("P15/Ochre");
            glow = Resources.Load<Material>("P15/Beacon");
            var alloy=Resources.Load<Material>("P15/Alloy");
            var rubber=Resources.Load<Material>("P15/Rubber");
            Deck = new GameObject("检修踏板").transform;
            Deck.SetParent(transform, false);
            Deck.localPosition = Dock;
            void DeckPlate(Vector3 p,Vector3 s,Material skin,float yaw=0) =>
                Part(Deck,"止滑踏板",p,s,skin,false,yaw);
            void Fix(Vector3 p,Vector3 s,Material skin) => Part(transform,"导轨附件",p,s,skin);
            // Leave a clear downward sightline from the docking mark into the crucible.
            Part(Deck, "承重板", new(.41f,-.1f,0), new(2.98f,.2f,3.8f), steel, true);
            DeckPlate(new(.38f,.004f,0),new(2.52f,.012f,3.18f),rubber);
            for (int i=-1;i<=1;i++)
            {
                float z=i*1.05f;
                DeckPlate(new(.38f,.012f,z),new(2.44f,.026f,1.025f), i==0 ? alloy : ochre);
                // Three chevrons point across the sighting mark toward the furnace mouth.
                for (int n=0; n<3; n++)
                for (int s=-1;s<=1;s+=2)
                    DeckPlate(new(.02f+n*.44f,.030f,z+s*.208f),new(.108f,.011f,.413f),
                        i==0 ? ochre : trim, s*32f);
                for (int s=-1;s<=1;s+=2)
                for (int j=-1;j<=1;j++)
                {
                    var v = new Vector3(.38f+s*1.10f,.019f,z+j*.37f);
                    Group(Deck,rubber).Rod(v,v+Vector3.up*.011f,.046f,10);
                    Group(Deck,alloy).Rod(v,v+Vector3.up*.022f,.031f,6);
                }
            }
            for (int side=-1; side<=1; side+=2)
            {
                float z=side*1.66f;
                Part(transform,"导轨",new(12.2f,8.3f,z),new(.31f,16.6f,.32f),steel,true);
                Fix(new(12.03f,8.28f,z),new(.09f,16.55f,.29f),trim);
                Fix(new(11.97f,8.35f,z),new(.05f,16.3f,.063f),glow);
                Group(transform,alloy).Rod(new(12.2f,0,z+side*.265f),new(12.2f,16.6f,z+side*.265f),.087f,12);
                for(int i=0;i<=8;i++)
                {
                    float h=.19f+i*2;
                    Fix(new(12.2f,h,z+side*.117f),new(.43f,.22f,.61f),trim);
                    Fix(new(11.97f,h,z+side*.117f),new(.06f,.093f,.54f),ochre);
                    Fix(new(12.8f,h,z),new(.97f,.21f,.23f),steel);
                }
                Fix(new(8.38f,15.51f,z),new(7.65f,.36f,.23f),trim);
                Fix(new(8.38f,15.68f,z),new(7.65f,.08f,.35f),alloy);
                Fix(new(4.53f,15.51f,z),new(.26f,.41f,.28f),ochre);
                Group(transform,steel).Rod(new(12.2f,11.82f,z),new(8.43f,15.45f,z),.10f,10);
                DeckPlate(new(.41f,-.23f,z),new(2.92f,.27f,.29f),ochre);
                DeckPlate(new(.41f,.007f,z),new(2.87f,.02f,.08f),glow);
                DeckPlate(new(.41f+side*1.38f,.009f,0),new(.076f,.02f,3.18f),glow);
                for(int i=0;i<13;i++)
                    DeckPlate(new(-.84f+i*.21f,.008f,z+side*.137f),new(.1f,.018f,.145f),ochre,31);
                DeckPlate(new(1.77f,.092f,z),new(.34f,.43f,.33f),trim);
                DeckPlate(new(1.74f,1.03f,z),new(.182f,.21f,.18f),rubber);
                DeckPlate(new(1.74f,1.17f,z),new(.143f,.105f,.14f),glow);
            }
            for(int i=-1;i<=1;i++)
            {
                var root=new Vector3(1.74f,0,i*1.66f);
                Group(Deck,steel).Rod(root,root+Vector3.up*1.09f,.06f,10);
                Group(Deck,ochre).Rod(root+Vector3.up*.31f,root+Vector3.up*.47f,.065f,10);
            }
            Group(Deck,ochre).Rod(new(1.74f,1.06f,-1.69f),new(1.74f,1.06f,1.69f),.058f,12);
            Group(Deck,alloy).Rod(new(1.74f,.55f,-1.66f),new(1.74f,.55f,1.66f),.035f,10);
            var guard=Deck.gameObject.AddComponent<BoxCollider>();
            guard.center=new(1.74f,.55f,0);
            guard.size=new(.09f,1.1f,3.4f);
            Flush();
            CombatVfx.Lamp(Deck,new Color(1,.59f,.14f),4,2.75f).transform.localPosition=Vector3.up*1.06f;
        }

        Vector3 TravelPoint(float t)
        {
            if (t < .71f) return Vector3.Lerp(Dock,High,Mathf.SmoothStep(0,1,t/.71f));
            return Vector3.Lerp(High,Tip,Mathf.SmoothStep(0,1,(t-.71f)/.29f));
        }

        void LateUpdate()
        {
            var h = Hunter.Current;
            if (!h || h.Frozen || Time.deltaTime <= 0)return;
            bool descending=!boss || boss.health<=0;
            if(descending)
            {
                if(!transform.parent || progress<=0)return;
                returning=true;
            }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (DevDebugController.FrozenAI) return;
#endif
            if (!passenger || passenger.transform != h.transform) passenger = h.GetComponent<CharacterController>();
            if (!passenger || !passenger.enabled) return;
            Vector3 local = h.transform.position - Deck.position;
            var above = local.x > -1.06f && local.x < 1.88f && Mathf.Abs(local.z) < 1.88f && local.y > -.13f;
            if (!boarded && !returning && h.Grounded && above && local.y < .23f &&
                local.x > -.86f && local.x < 1.55f && Mathf.Abs(local.z) < 1.55f)
            {
                boarded = true;
                h.FieldSound("ScorpionDraw", .8f, .58f);
                if(!boss.Pulsing)boss.cue = "升降台上行 · 转向烟囱，准备红枪";
            }
            if (boarded)
            {
                // Let the player jump, aim and step off without parenting the character to the platform.
                abandoned = above ? 0 : abandoned + Time.deltaTime;
                if (abandoned > 1.3f)
                {
                    boarded = false;
                    returning = true;
                    abandoned = 0;
                    if(boss && !boss.Pulsing)boss.cue = "升降台返回 · 在金色导轨旁等候";
                }
            }
            if (!boarded && !returning) return;
            progress = Mathf.MoveTowards(progress, returning ? 0 : 1, Time.deltaTime / Travel);
            Vector3 next = TravelPoint(progress);
            Vector3 delta = next - Deck.localPosition;
            if (boarded && above && local.y < .25f && delta.sqrMagnitude > 0)
                passenger.Move(delta);
            Deck.localPosition = next;
            if (returning && progress <= 0)
            {
                returning = false;
                if(boss && !boss.Pulsing)boss.cue = "炉心失稳 · 前往金色升降台";
            }
            if (boss && !boss.Pulsing && boarded && progress >= 1)
                boss.cue = "靠近踏板前沿 · 红枪向下瞄准岩浆";
        }
    }
}
