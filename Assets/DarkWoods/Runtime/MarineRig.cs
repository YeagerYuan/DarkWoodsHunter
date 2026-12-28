using System.Collections.Generic;
using System.IO;
using System.Collections;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkWoods
{
    // Blender rigid parts, in Unity metres. Poses are local to the preceding parent.
    // All hatchlings share their geometry and animation data.
    internal sealed class MarineRig : MonoBehaviour
    {
        sealed class Part
        {
            public int parent;
            public string name;
            public Mesh mesh;
            public Pose[] keys;
        }
        static readonly Dictionary<string,Part[]> library=new();
        static Material steel, hullSteel;
        sealed class Geometry
        {
            public Part part;
            public Vector3[] vertices, normals;
            public Color32[] colors;
            public int[] indices;
            public Part Upload()
            {
                if(vertices.Length>0)
                {
                    var m=new Mesh{name=part.name,indexFormat=vertices.Length>65535?IndexFormat.UInt32:IndexFormat.UInt16};
                    m.vertices=vertices;m.normals=normals;m.colors32=colors;m.triangles=indices;
                    m.UploadMeshData(true);
                    part.mesh=m;
                }
                else part.mesh=new Mesh{name=part.name};
                return part;
            }
        }
        Part[] parts;
        Transform[] nodes;
        public Transform Lens { get; private set; }
        Monster manta;
        Transform target;
        float offset;
        Color last;
        MaterialPropertyBlock properties;
        // Decode managed arrays off-thread. Unity objects and uploads stay on the main thread.
        static Geometry[] Decode(string key,byte[] bytes)
        {
            using var r=new BinaryReader(new MemoryStream(bytes,false));
            if(r.ReadInt32()!=0x52494731)throw new InvalidDataException(key);
            var items=new Geometry[r.ReadInt32()];
            int frames=r.ReadInt32();
            Vector3 XYZ()=>new(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
            for(int i=0;i<items.Length;i++)
            {
                var part=new Part{parent=r.ReadInt32(),name=r.ReadString(),keys=new Pose[frames]};
                for(int k=0;k<frames;k++)
                    part.keys[k]=new Pose(XYZ(),new Quaternion(r.ReadSingle(),r.ReadSingle(),r.ReadSingle(),r.ReadSingle()));
                int n=r.ReadInt32(),count=r.ReadInt32();
                var positions=new Vector3[n];var normals=new Vector3[n];var colors=new Color32[n];
                for(int j=0;j<n;j++)
                {
                    positions[j]=XYZ();normals[j]=XYZ();
                    colors[j]=new Color32(r.ReadByte(),r.ReadByte(),r.ReadByte(),r.ReadByte());
                }
                var indices=new int[count];
                for(int j=0;j<count;j++)indices[j]=r.ReadInt32();
                items[i]=new Geometry{part=part,vertices=positions,normals=normals,colors=colors,indices=indices};
            }
            return items;
        }
        internal static bool Ready(string key)=>library.TryGetValue(key,out var items) && items[0].mesh;
        internal static IEnumerator Prepare(string key)
        {
            if(Ready(key))yield break;
            var request=Resources.LoadAsync<TextAsset>(key);
            yield return request;
            if(request.asset is not TextAsset asset || Ready(key))yield break;
            var bytes=asset.bytes;
            var task=Task.Run(()=>Decode(key,bytes));
            while(!task.IsCompleted)yield return null;
            var data=task.GetAwaiter().GetResult();
            var parts=new Part[data.Length];
            try
            {
                for(int i=0;i<parts.Length;i++)
                {
                    if(Ready(key))yield break;
                    parts[i]=data[i].Upload();
                    data[i]=null;
                    if(i+1<parts.Length)yield return null;
                }
                library[key]=parts;
            }
            finally
            {
                if(!library.TryGetValue(key,out var cached) || cached!=parts)
                    foreach(var part in parts)if(part!=null && part.mesh)Destroy(part.mesh);
            }
        }
        static Part[] Load(string key)
        {
            if(Ready(key))return library[key];
            var source=Resources.Load<TextAsset>(key);
            if(!source)return null;
            var data=Decode(key,source.bytes);
            var parts=new Part[data.Length];
            for(int i=0;i<parts.Length;i++)parts[i]=data[i].Upload();
            return library[key]=parts;
        }
        public static MarineRig Create(Transform parent,string key)
        {
            var data=Load(key);
            if(data==null)return null;
            bool leviathan=key=="LV01";
            if(leviathan && !hullSteel)hullSteel=new Material(Resources.Load<Shader>("LeviathanHull")){name="利维坦 · 深海钢板"};
            if(!leviathan && !steel)steel=new Material(Resources.Load<Shader>("AbyssSteel")){name="深海合金"};
            var rig=new GameObject(key+" · 分节装甲").AddComponent<MarineRig>();
            rig.transform.SetParent(parent,false);
            rig.parts=data;
            rig.nodes=new Transform[data.Length];
            for(int i=0;i<data.Length;i++)
            {
                var p=data[i];
                var o=new GameObject(p.name);
                rig.nodes[i]=o.transform;
                o.transform.SetParent(p.parent<0?rig.transform:rig.nodes[p.parent],false);
                if(p.name=="02L")rig.Lens=o.transform;
                o.AddComponent<MeshFilter>().sharedMesh=p.mesh;
                var mr=o.AddComponent<MeshRenderer>();
                mr.sharedMaterial=leviathan?hullSteel:steel;mr.shadowCastingMode=ShadowCastingMode.Off;
            }
            rig.Sample(0);
            return rig;
        }
        public void Sample(float t)
        {
            float f=Mathf.Clamp01(t)*(parts[0].keys.Length-1);
            int a=Mathf.FloorToInt(f),b=Mathf.Min(a+1,parts[0].keys.Length-1);
            for(int i=0;i<nodes.Length;i++)
            {
                var x=parts[i].keys[a];var y=parts[i].keys[b];
                nodes[i].SetLocalPositionAndRotation(Vector3.Lerp(x.position,y.position,f-a),Quaternion.Slerp(x.rotation,y.rotation,f-a));
            }
        }
        public void Glide(Monster owner,Transform core)
        {
            properties=new MaterialPropertyBlock();
            manta=owner;target=core;
            offset=Mathf.Repeat(GetInstanceID()*.01279f,1);
            transform.localScale=Vector3.one*.85f;
            LateUpdate();
        }
        void LateUpdate()
        {
            if(!manta || !target)return;
            Sample(Mathf.Repeat(Time.time/2.4f+offset,1));
            // The socket, hit shape and shot origin belong to the original monster.
            transform.position+=target.position-nodes[0].TransformPoint(0,-.0411f,1.1233f);
            if(last==manta.PolarLight)return;
            last=manta.PolarLight;
            properties.SetColor("_Core",last);
            nodes[0].GetComponent<Renderer>().SetPropertyBlock(properties);
        }
    }
}
