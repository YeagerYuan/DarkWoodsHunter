using UnityEngine;

namespace DarkWoods
{
    public sealed partial class TrafficNexus
    {
        Material signalGlass;
        // A small local reflection on the housing remains visible from oblique crossings.
        // The four lights follow the existing traffic states. No extra targets or colliders.
        readonly Light[] signalBounce=new Light[4];
        MaterialPropertyBlock lensState;
        Bounds? stockCarBox;
        static readonly int LensColor=Shader.PropertyToID("_Signal");
        static readonly int LensCenter=Shader.PropertyToID("_CenterRadius");
        static readonly int LensNormal=Shader.PropertyToID("_LensNormal");

        // Swap the twelve renderers as a unit. The original lamp colliders and their layer,
        // transforms and red-light gating remain the authority for all hitscan and blast tests.
        bool InstallSignalModel()
        {
            if(!街区战 && gameObject.scene.path!=Arena.NexusScene)return false;
            var old=机体.GetComponentsInChildren<Renderer>(true);
            var art=PortArt.Instantiate("T20",机体);
            if(!art)return false;
            foreach(var c in art.GetComponentsInChildren<Collider>(true))c.enabled=false;
            var nodes=art.GetComponentsInChildren<Transform>(true);
            var lamps=new MeshRenderer[12];
            Transform rotor=null;
            foreach(var node in nodes)
            {
                if(node.name=="Rotor")rotor=node;
                var id=node.name;
                if(id.Length!=8 || !id.StartsWith("Lamp_",System.StringComparison.Ordinal) || id[6]!='_')continue;
                int i=id[5]-'0', k="RYG".IndexOf(id[7]);
                if(i>=0 && i<4 && k>=0)lamps[i*3+k]=node.GetComponentInChildren<MeshRenderer>(true);
            }
            for(int j=0;j<lamps.Length;j++)
            {
                if(lamps[j] && lamps[j].TryGetComponent<MeshFilter>(out var mesh) && mesh.sharedMesh)continue;
                Debug.LogWarning($"T20 缺失灯镜 {j/3} / {"RYG"[j%3]}，保留原四向灯组。",this);
                art.gameObject.SetActive(false);
                Destroy(art.gameObject);
                return false;
            }
            foreach(var r in old)r.enabled=false;
            if(rotor)转子=rotor;
            for(int i=0;i<4;i++)
                for(int k=0;k<3;k++)灯面[i].灯[k]=lamps[i*3+k];

            var shader=Resources.Load<Shader>("DarkWoodsVFX/NexusLens");
            if(shader && shader.isSupported)
            {
                signalGlass=new Material(shader){name="T20 / 信号透镜"};
                lensState=new MaterialPropertyBlock();
                foreach(var lamp in lamps)lamp.sharedMaterial=signalGlass;
                for(int i=0;i<signalBounce.Length;i++)
                {
                    var relay=new GameObject($"灯罩反射 {i+1}");
                    relay.transform.SetParent(art,false);
                    var spill=relay.AddComponent<Light>();
                    spill.type=LightType.Point;
                    spill.shadows=LightShadows.None;
                    spill.range=3.5f;
                    spill.intensity=3.25f;
                    spill.enabled=false;
                    signalBounce[i]=spill;
                }
            }
            return true;
        }

        void SetLens(MeshRenderer lens,int face,int channel,bool lit)
        {
            var paint=channel==0?红:channel==1?黄:绿;
            var color=paint.GetColor("_BaseColor");
            color.a=lit?1:0;
            var center=lens.localBounds.center;
            var normal=机体.TransformDirection(Quaternion.AngleAxis(face*90,Vector3.up)*Vector3.forward);
            lensState.SetColor(LensColor,color);
            lensState.SetVector(LensCenter,new Vector4(center.x,center.y,center.z,Mathf.Max(.01f,lens.bounds.extents.y)));
            lensState.SetVector(LensNormal,normal);
            lens.SetPropertyBlock(lensState);
            var spill=signalBounce[face];
            if(lit && spill)
            {
                spill.transform.position=lens.bounds.center+normal*.94f;
                spill.color=Color.Lerp(new Color(color.r,color.g,color.b),Color.white,.11f);
                spill.enabled=lens.enabled;
            }
        }

        static bool CarPart(MeshFilter part,out MeshRenderer renderer)
        {
            renderer=part.GetComponent<MeshRenderer>();
            return part.sharedMesh && renderer && !part.name.StartsWith("动力") && !part.name.StartsWith("时速屏")
                && !part.name.StartsWith("舱内") && !part.name.Contains("后视镜") && !part.name.Contains("方向盘");
        }

        // Reproduce the original static-mesh carriage AABB without creating an invisible copy
        // of the player's driving prefab. The doors, wheels and lights never enlarge the hitbox.
        void CopyStockCarBox(BoxCollider box)
        {
            if(!stockCarBox.HasValue)
            {
                Bounds bounds=default;
                bool found=false;
                if(defaultCar)foreach(var part in defaultCar.GetComponentsInChildren<MeshFilter>(true))
                {
                    if(!CarPart(part,out _))continue;
                    var local=defaultCar.transform.worldToLocalMatrix*part.transform.localToWorldMatrix;
                    var matrix=Matrix4x4.TRS(local.GetColumn(3),local.rotation,local.lossyScale);
                    var mesh=part.sharedMesh.bounds;
                    for(int i=0;i<8;i++)
                    {
                        var sign=new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1);
                        var p=matrix.MultiplyPoint3x4(mesh.center+Vector3.Scale(mesh.extents,sign));
                        if(found)bounds.Encapsulate(p);
                        else {bounds=new Bounds(p,Vector3.zero);found=true;}
                    }
                }
                stockCarBox=found?bounds:new Bounds(Vector3.up*.74f,new Vector3(1.8f,1.3f,4));
            }
            box.center=stockCarBox.Value.center;
            box.size=stockCarBox.Value.size;
        }
    }
}
