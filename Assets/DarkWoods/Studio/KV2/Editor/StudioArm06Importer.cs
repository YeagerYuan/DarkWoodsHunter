using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using UnityEditor.AssetImporters;

namespace DarkWoods.Studio.Editor
{
    [ScriptedImporter(3,"dwarm06")]
    public sealed class StudioArm06Importer : ScriptedImporter
    {
        static Vector3 XYZ(BinaryReader r)=>new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
        static Vector3 Short3(BinaryReader r,float factor)=>new Vector3(r.ReadInt16()*factor,r.ReadInt16()*factor,r.ReadInt16()*factor);

        public override void OnImportAsset(AssetImportContext ctx)
        {
            using var file=File.OpenRead(ctx.assetPath);
            using var stream=new GZipStream(file,CompressionMode.Decompress);
            using var r=new BinaryReader(stream);
            if(Encoding.ASCII.GetString(r.ReadBytes(4))!="LX62")throw new InvalidDataException("06 穿戴件格式");
            int count=r.ReadInt32();
            if(count<20 || count>72)throw new InvalidDataException("06 穿戴件骨骼数量");
            var data=ScriptableObject.CreateInstance<StudioArm06>();
            data.name="StudioArm06";
            data.boneNames=new string[count];
            var bind=new Matrix4x4[count];
            for(int i=0;i<count;i++)
            {
                data.boneNames[i]=Encoding.UTF8.GetString(r.ReadBytes(r.ReadByte()));
                if(!data.boneNames[i].EndsWith("_l",System.StringComparison.Ordinal) &&
                    !data.boneNames[i].EndsWith("_r",System.StringComparison.Ordinal))
                    throw new InvalidDataException("穿戴件只支持 06 手臂骨骼");
                for(int a=0;a<4;a++)for(int b=0;b<4;b++)bind[i][a,b]=r.ReadSingle();
            }
            int poses=r.ReadInt32();
            if(poses<1 || poses>24)throw new InvalidDataException("06 左手握姿");
            data.fits=new StudioArm06.Clearance[poses];
            for(int i=0;i<poses;i++)
            {
                var fit=new StudioArm06.Clearance{weapon=r.ReadInt32(),radius=r.ReadSingle(),palm=XYZ(r)};
                int n=r.ReadInt32();
                if(n!=19 || !(fit.radius>0))throw new InvalidDataException("06 指节数量");
                fit.fingers=new StudioArm06.Finger[n];
                for(int j=0;j<n;j++)
                {
                    var f=new StudioArm06.Finger{child=r.ReadByte(),parent=r.ReadByte(),offset=XYZ(r),
                        turn=new Quaternion(r.ReadSingle(),r.ReadSingle(),r.ReadSingle(),r.ReadSingle()),marker=XYZ(r)};
                    // Grip clearance affects the support hand only. The firing glove uses the authored pose.
                    if(f.child>=count || f.parent>=count ||
                        !data.boneNames[f.child].EndsWith("_l",System.StringComparison.Ordinal) ||
                        !data.boneNames[f.parent].EndsWith("_l",System.StringComparison.Ordinal))
                        throw new InvalidDataException("06 左手指节名称");
                    fit.fingers[j]=f;
                }
                data.fits[i]=fit;
            }

            int nv=r.ReadInt32(),ni=r.ReadInt32();
            if(nv<3 || nv>250000 || ni<3 || ni>1200000 || ni%3!=0)
                throw new InvalidDataException("06 穿戴件网格大小");
            var p=new Vector3[nv];
            var normals=new Vector3[nv];
            var color=new Color32[nv];
            var surface=new Vector4[nv];
            var weights=new BoneWeight[nv];
            var travel=new Vector3[nv];
            const float w=1f/65535;
            for(int i=0;i<nv;i++)
            {
                p[i]=XYZ(r);
                normals[i]=Short3(r,1f/32767).normalized;
                color[i]=new Color32(r.ReadByte(),r.ReadByte(),r.ReadByte(),r.ReadByte());
                surface[i]=new Vector4(r.ReadByte()/255f,r.ReadByte()/255f,r.ReadByte(),r.ReadByte());
                weights[i]=new BoneWeight
                {
                    boneIndex0=r.ReadByte(),boneIndex1=r.ReadByte(),boneIndex2=r.ReadByte(),boneIndex3=r.ReadByte(),
                    weight0=r.ReadUInt16()*w,weight1=r.ReadUInt16()*w,weight2=r.ReadUInt16()*w,weight3=r.ReadUInt16()*w
                };
                travel[i]=Short3(r,.00001f);
            }
            int[] ids=new int[ni];
            for(int i=0;i<ni;i++)ids[i]=r.ReadInt32();
            if(stream.ReadByte()!=-1)throw new InvalidDataException("06 穿戴件数据长度");
            var mesh=data.mesh=new Mesh{name="06 · 左臂外骨骼与右手半指手套",
                indexFormat=nv>65534?IndexFormat.UInt32:IndexFormat.UInt16,
                vertices=p,normals=normals,colors32=color,bindposes=bind,boneWeights=weights,triangles=ids};
            mesh.SetUVs(0,surface);
            mesh.SetUVs(1,p);
            mesh.AddBlendShapeFrame("ElbowTravel",100,travel,null,null);
            mesh.RecalculateBounds();
            var shader="Assets/DarkWoods/Studio/KV2/StudioArm06.shader";
            ctx.DependsOnArtifact(shader);
            var s=AssetDatabase.LoadAssetAtPath<Shader>(shader);
            if(!s)throw new InvalidDataException("缺少 06 穿戴件着色器");
            data.surface=new Material(s){name="06 · 双手穿戴件表面"};
            ctx.AddObjectToAsset("geometry",mesh);
            ctx.AddObjectToAsset("material",data.surface);
            ctx.AddObjectToAsset("outfit",data);
            ctx.SetMainObject(data);
        }
    }
}
