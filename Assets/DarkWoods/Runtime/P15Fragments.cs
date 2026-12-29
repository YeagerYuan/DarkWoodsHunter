using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkWoods
{
    // Runtime dressing and motion only. The ProBuilder meshes and walkable surfaces stay authored.
    internal sealed class P15Fragments
    {
        readonly Transform root, anchors, support;
        readonly Dictionary<string,MeshFilter> kit;
        readonly List<Flight> flights=new();
        readonly List<(Transform part,Transform parent)> wreckage=new();
        readonly Transform drum, arches, heap;
        readonly List<(Transform chip,Vector3 velocity)> chips=new();
        readonly System.Random random=new(1843);
        readonly Vector3[] curve=new Vector3[17];
        static readonly int Fracture=Shader.PropertyToID("_Fracture");
        readonly MaterialPropertyBlock rock=new();
        readonly Dictionary<string,Material[]> skins=new();
        float Range(float a,float b)=>Mathf.Lerp(a,b,(float)random.NextDouble());
        static Vector3 Up(float y)=>Vector3.up*y;
        static Vector3 Radial(float degrees)=>Quaternion.Euler(0,degrees,0)*Vector3.forward;
        static Transform Group(Transform parent,string name)
        {
            var g=new GameObject(name).transform;
            g.SetParent(parent,false);
            return g;
        }

        sealed class Flight
        {
            public Transform model;
            public Vector3 from, velocity, target, axis;
            public Quaternion rotation;
            public float delay;
            public LineRenderer thread;
            public MeshRenderer original;
            public MeshRenderer skin;
            public readonly List<Collider> solids=new();
        }

        public P15Fragments(P15Rig rig,Transform anchors)
        {
            this.anchors=anchors;
            root=Group(rig.transform,"失稳 · 炉体残骸");
            kit=Resources.Load<GameObject>("P15/Rupture").GetComponentsInChildren<MeshFilter>()
                .ToDictionary(m=>m.name);
            drum=Group(rig.rotor,"断裂的内筒");
            arches=Group(rig.transform,"折断的支架");
            support=Group(root,"炉顶承重残架");
            BuildSupport(rig);
            support.gameObject.SetActive(false);
            foreach(Transform part in rig.rotor.Cast<Transform>().ToArray())
            {
                if(part==drum || part==rig.lava || part.name is "Refractory" or "Stack" or "Gallery" or "炉口烟羽" or "热辐射")continue;
                Move(part,drum);
            }
            Move(rig.transform.Find("ArchTrusses"),arches);
            Move(rig.transform.Find("Bearing"),arches);
            heap=Group(root,"钢筋废墟");
            // Fallen masonry piles up around the surviving load-bearing core.
            for(int i=0;i<19;i++)
            {
                float angle=137.51f*i;
                int tier=i/8;
                var slab=Model(heap,"Slab"+i%6);
                slab.localPosition=Radial(angle)*(3.52f-1.39f*tier)+Up(1.4f+tier*1.18f+Range(-.42f,.42f));
                slab.localRotation=Quaternion.Euler(Range(-32,29),angle+Range(-24,24),Range(-28,23));
                slab.localScale=new Vector3(Range(.64f,.91f),Range(.91f,1.38f),Range(.55f,.86f));
            }
            for(int i=0;i<5;i++)
            {
                float angle=137.51f*i;
                var rod=Model(heap,"RibBundle");
                rod.localPosition=Radial(angle)*2.15f+Up(3.22f);
                rod.localRotation=Quaternion.Euler(Range(23,42),angle,0);
                rod.localScale=new Vector3(.43f,Range(.58f,.86f),.43f);
            }
            heap.gameObject.SetActive(false);
            if(anchors)PrepareRoute();
        }

        void BuildSupport(P15Rig rig)
        {
            // Seat the furnace's pressure cone against the underside of the gallery.
            var collar=rig.rotor.Find("Gallery").GetComponent<MeshFilter>().sharedMesh.bounds;
            var cone=Object.Instantiate(rig.rotor.Find("Belly"),support,false);
            cone.name="炉底承压锥";
            float rim=collar.min.y;
            cone.localPosition=Up(rim-cone.GetComponent<MeshFilter>().sharedMesh.bounds.max.y+.055f);

            // Broken courses overlap from the concrete raft into the throat of the cone.
            for(int i=0;i<5;i++)
            {
                float angle=i*137.51f;
                var slab=Model(support,"Slab"+(i+2)%6);
                slab.localPosition=Radial(angle)*.24f+Up(1.83f+1.23f*i);
                slab.localRotation=Quaternion.Euler(i%2==0?12:-14,angle,8-i*4);
                slab.localScale=new Vector3(1.05f-.078f*i,1.17f,.99f-.073f*i);
            }
            // Each brace spans both bearing surfaces even while the outer shell is falling.
            for(int i=0;i<4;i++)
            {
                float angle=19+90*i;
                var foot=Radial(angle+(i%2==0?23:-29))*3.35f+Up(1.08f);
                var head=Radial(angle)*2.35f+Up(rim+.065f);
                var rod=Model(support,"RibBundle");
                rod.localPosition=(head+foot)*.5f;
                rod.localRotation=Quaternion.FromToRotation(Vector3.up,head-foot);
                float length=rod.GetComponent<MeshFilter>().sharedMesh.bounds.size.y;
                rod.localScale=new Vector3(.56f,(head-foot).magnitude/length,.56f);
                var solid=rod.gameObject.AddComponent<CapsuleCollider>();
                solid.height=length;
                solid.radius=.46f;
            }
        }

        void Move(Transform part,Transform parent)
        {
            wreckage.Add((part,part.parent));
            part.SetParent(parent,false);
        }

        Transform Model(Transform parent,string key)
        {
            var source=kit[key];
            var t=Group(parent,key);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=source.sharedMesh;
            var mr=t.gameObject.AddComponent<MeshRenderer>();
            if(!skins.TryGetValue(key,out var materials))
            {
                materials=source.GetComponent<MeshRenderer>().sharedMaterials
                    .Select(m=>Resources.Load<Material>("P15/"+m.name)).ToArray();
                skins.Add(key,materials);
            }
            mr.sharedMaterials=materials;
            rock.SetFloat(Fracture,1);
            mr.SetPropertyBlock(rock);
            return t;
        }

        void PrepareRoute()
        {
            anchors.gameObject.SetActive(true);
            int slab=0;
            foreach(var mf in anchors.GetComponentsInChildren<MeshFilter>().OrderBy(m=>m.transform.position.y))
            {
                if(!mf.sharedMesh || !mf.TryGetComponent<MeshRenderer>(out var original) || !original.enabled)continue;
                var shape=mf.sharedMesh.bounds;
                bool rod=shape.size.y>2*Mathf.Max(shape.size.x,shape.size.z);
                var model=Model(mf.transform,rod ? "RibBundle" : "Slab"+slab++%6);
                var src=model.GetComponent<MeshFilter>().sharedMesh.bounds;
                // Match the broken slab's supporting plane. The torn rods protrude past its edges.
                model.localScale=new Vector3(shape.size.x/(rod?src.size.x:3.96f),
                    shape.size.y/src.size.y,shape.size.z/(rod?src.size.z:3.82f));
                model.localPosition=shape.center-Vector3.Scale(src.center,model.localScale);
                original.enabled=false;
                var target=model.position;
                Vector3 radial=Vector3.ProjectOnPlane(target-root.position,Vector3.up).normalized;
                var f=new Flight {
                    model=model, original=original, skin=model.GetComponent<MeshRenderer>(), target=target, rotation=model.rotation,
                    delay=Range(.11f,.42f), axis=Vector3.Cross(radial,Vector3.up),
                    from=root.position+radial*1.62f+Up(Range(4.9f,7.11f)),
                    velocity=Quaternion.Euler(0,Range(-22,22),0)*radial*Range(6.6f,9.6f)+
                        Up(Range(4,7)+Mathf.Max(0,target.y-root.position.y-5)*.58f)
                };
                foreach(var c in mf.GetComponents<Collider>())
                    if(c.enabled){f.solids.Add(c);c.enabled=false;}
                f.thread=Group(root,"红色牵引弧").gameObject.AddComponent<LineRenderer>();
                f.thread.useWorldSpace=true;
                f.thread.positionCount=curve.Length;
                f.thread.numCornerVertices=2;
                CombatVfx.Emission(f.thread,new Color(1,.014f,.006f),3.6f);
                f.thread.enabled=false;
                model.gameObject.SetActive(false);
                flights.Add(f);
            }
        }

        public void Burst(bool final)
        {
            chips.Clear();
            for(int i=0;i<42;i++)
            {
                var dir=Radial(137.51f*i);
                var chip=Model(root,"Spall");
                chip.localScale=Vector3.one*Range(.09f,.55f);
                chip.localPosition=Up(final?12:6)+dir*1.5f;
                chip.GetComponent<Renderer>().shadowCastingMode=ShadowCastingMode.Off;
                chips.Add((chip,dir*Range(3.1f,10.4f)+Up(Range(1.2f,9.4f))));
            }
        }

        public void Scatter(float seconds,bool final)
        {
            for(int i=0;i<chips.Count;i++)
            {
                var (chip,v)=chips[i];
                var p=Up(final?12:6)+Radial(137.51f*i)*1.5f+v*seconds-Up(4.905f*seconds*seconds);
                if(p.y<.06f || seconds>2.4f){Object.Destroy(chip.gameObject);chips.RemoveAt(i--);continue;}
                chip.localPosition=p;
                chip.localRotation=Quaternion.Euler(152f*seconds,i*20,240f*seconds);
            }
        }

        public void Fall(float t)
        {
            if(!support.gameObject.activeSelf)support.gameObject.SetActive(true);
            Scatter(t,false);
            float crash=Mathf.Clamp01((t-.06f)/1.18f);
            float fall=crash*crash;
            arches.localPosition=Up(-7.1f*fall);
            arches.localRotation=Quaternion.Euler(-9*fall,29*fall,4*fall);
            drum.localPosition=Up(-9.6f*fall)+Vector3.right*(fall*.65f);
            drum.localRotation=Quaternion.Euler(6*fall,-31*crash,-10*fall);
            heap.gameObject.SetActive(t>.26f);
            float piled=Mathf.SmoothStep(0,1,(t-.26f)/.92f);
            heap.localPosition=Up(-6.9f*(1-piled));
            foreach(var f in flights)Throw(f,t-f.delay);
        }

        void Throw(Flight f,float t)
        {
            if(t<0)return;
            f.model.gameObject.SetActive(true);
            // Ballistic launch, magnetic braking, then a staggered pull to the exact authored pose.
            const float free=.77f;
            float brake=Mathf.Max(0,t-free);
            float s=Mathf.Min(free,t)+.34f*(1-Mathf.Exp(-brake/.34f));
            float pull=Mathf.Clamp01(brake/(1.62f+f.delay*1.46f));
            float lockIn=Mathf.SmoothStep(0,1,pull);
            var p=Vector3.Lerp(f.from+f.velocity*s-Up(4.905f*s*s),f.target,lockIn);
            float bounce=Mathf.Sin(pull*3*Mathf.PI)*Mathf.Sin(pull*Mathf.PI);
            p+=Up(bounce*.53f);
            var q=Quaternion.AngleAxis((s-1.38f)*203*(1-lockIn)+14*bounce,f.axis)*f.rotation;
            f.model.SetPositionAndRotation(p,q);
            float power=Mathf.SmoothStep(0,1,(t-.6f)/.3f)*(1-Mathf.SmoothStep(0,1,(t-3.15f)/.48f));
            f.thread.enabled=power>0;
            rock.SetFloat(Fracture,1+power*(.22f+.23f*Mathf.Abs(bounce)));
            f.skin.SetPropertyBlock(rock);
            if(power<=0)return;
            var start=root.position+Up(9.3f);
            for(int i=0;i<curve.Length;i++)
            {
                float u=i/(curve.Length-1f);
                curve[i]=Vector3.Lerp(start,p,u)+(f.axis*(.74f+.14f*Mathf.Sin(14*u-t*13))+Up(.84f))*Mathf.Sin(u*Mathf.PI);
            }
            float surge=power*(1+.82f*Mathf.Exp(-Mathf.Pow((pull-.44f)*6,2)));
            f.thread.startWidth=.079f*surge;
            f.thread.endWidth=.048f*surge;
            f.thread.SetPositions(curve);
        }

        public void Lock()
        {
            drum.gameObject.SetActive(false);
            arches.gameObject.SetActive(false);
            foreach(var f in flights)
            {
                f.model.SetPositionAndRotation(f.target,f.rotation);
                foreach(var c in f.solids)c.enabled=true;
                f.thread.enabled=false;
            }
            foreach(var block in heap.GetComponentsInChildren<MeshFilter>())
                if(block.name!="RibBundle")block.gameObject.AddComponent<MeshCollider>().sharedMesh=block.sharedMesh;
            foreach(var block in support.GetComponentsInChildren<MeshFilter>())
                if(!block.TryGetComponent<Collider>(out _))block.gameObject.AddComponent<MeshCollider>().sharedMesh=block.sharedMesh;
        }

        // 塌落时角色不能移动。只处理此时新增并侵入角色的碎石和钢筋，保留其他站位。
        internal bool Traps(Hunter hunter)
        {
            if(!hunter || !hunter.TryGetComponent<CharacterController>(out var body) || !body.enabled)
                return false;
            Physics.SyncTransforms();
            var center=body.transform.TransformPoint(body.center);
            var half=Vector3.up*Mathf.Max(0,body.height*.5f-body.radius);
            var radius=Mathf.Max(.01f,body.radius-body.skinWidth);
            foreach(var hit in Physics.OverlapCapsule(center-half,center+half,radius,-1,QueryTriggerInteraction.Ignore))
            {
                if(hit.transform.IsChildOf(root) || (anchors && hit.transform.IsChildOf(anchors)))
                    return true;
            }
            return false;
        }

        public IEnumerable<MeshRenderer> Platforms=>flights.Select(f=>f.skin);

        public void Reset()
        {
            foreach(var (part,parent) in wreckage)if(part)part.SetParent(parent,false);
            Object.Destroy(drum.gameObject);
            Object.Destroy(arches.gameObject);
            Object.Destroy(root.gameObject);
            if(anchors)anchors.gameObject.SetActive(false);
            foreach(var f in flights)
            {
                if(f.original)f.original.enabled=true;
                foreach(var c in f.solids)if(c)c.enabled=true;
                if(f.model)Object.Destroy(f.model.gameObject);
            }
        }
    }
}
