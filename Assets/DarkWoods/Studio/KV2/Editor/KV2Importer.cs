using System;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using UnityEditor.AssetImporters;
using Object = UnityEngine.Object;

namespace DarkWoods.Studio.Editor
{
    // The adjacent texture .meta files store the +Y tangent normals and linear ORM settings.
    // No project-wide texture postprocessor is needed.
    [ScriptedImporter(1,"dwkv2",300)]
    public sealed class KV2Importer : ScriptedImporter
    {
        internal static string ReadName(BinaryReader r)
        {
            int count=r.ReadInt32();
            if(count<=0 || count>256)throw new InvalidDataException("KV2 name");
            return Encoding.UTF8.GetString(r.ReadBytes(count));
        }
        static Vector3 Vector(BinaryReader r) => new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());

        static GameObject Child(string name,Transform parent=null)
        {
            var go=new GameObject(name){layer=KV2Rig.ViewLayer};
            if(parent)go.transform.SetParent(parent,false);
            return go;
        }

        static T Resource<T>(AssetImportContext ctx,string relative) where T:Object
        {
            string path="Assets/DarkWoods/Studio/KV2/"+relative;
            ctx.DependsOnArtifact(path);
            var asset=AssetDatabase.LoadAssetAtPath<T>(path);
            if(!asset)throw new InvalidDataException("Missing KV2 resource "+path);
            return asset;
        }

        static Material[] Materials(AssetImportContext ctx)
        {
            var names=new[]{"Painted alloy","Collimator","Rounds","Arms 06","Nails","Muzzle flash"};
            var surface=Resource<Shader>(ctx,"KV2Surface.shader");
            var lens=Resource<Shader>(ctx,"KV2Lens.shader");
            var flash=Resource<Shader>(ctx,"KV2Flash.shader");
            var result=new Material[names.Length];
            Texture2D Map(string name)=>Resource<Texture2D>(ctx,"Textures/"+name+".png");
            for(int i=0;i<names.Length;i++)
            {
                var mat=new Material(i==1?lens:i==5?flash:surface){name=names[i]};
                if(i!=5 && i!=1)
                {
                    bool skin=i>=3;
                    mat.SetTexture("_MainTex",Map(skin?"ArmColor":"BaseColor_Blue"));
                    mat.SetTexture("_Normals",Map(skin?"ArmNormal":"NormalGL"));
                    if(!skin)
                    {
                        mat.SetTexture("_ORM",Map("ORM"));
                        mat.SetTexture("_Coat",Map("Coat"));
                        mat.SetTexture("_Emission",Map("Emissive"));
                        if(i==2)mat.SetTexture("_Empty",Map("ReadoutEmpty"));
                    }
                    mat.SetFloat("_Part",i);
                }
                if(i==1)mat.SetTexture("_Reticle",Map("Emissive"));
                result[i]=mat;
                ctx.AddObjectToAsset("material."+i,mat);
            }
            return result;
        }

        static void Geometry(BinaryReader r,AssetImportContext ctx,KV2Rig rig,Transform[] bones,Matrix4x4[] bind,Material[] mats)
        {
            var mesh=new Mesh{name=ReadName(r)};
            int parent=r.ReadInt32(),material=r.ReadInt32(),vertices=r.ReadInt32(),indices=r.ReadInt32();
            if(vertices<3 || vertices>200000 || indices<3 || indices>1000000)throw new InvalidDataException("KV2 geometry");
            bool skin=parent<0;
            if(vertices>=65535)mesh.indexFormat=IndexFormat.UInt32;
            var position=new Vector3[vertices];
            var normal=new Vector3[vertices];
            var uv=new Vector2[vertices];
            var weights=skin?new BoneWeight[vertices]:null;
            for(int i=0;i<vertices;++i)
            {
                position[i]=Vector(r);
                normal[i]=Vector(r);
                uv[i]=new Vector2(r.ReadSingle(),r.ReadSingle());
                if(skin)weights[i]=new BoneWeight
                {
                    boneIndex0=r.ReadByte(),boneIndex1=r.ReadByte(),boneIndex2=r.ReadByte(),boneIndex3=r.ReadByte(),
                    weight0=r.ReadSingle(),weight1=r.ReadSingle(),weight2=r.ReadSingle(),weight3=r.ReadSingle()
                };
            }
            var triangles=new int[indices];
            for(int i=0;i<indices;++i)triangles[i]=r.ReadInt32();
            mesh.vertices=position;
            mesh.normals=normal;
            mesh.uv=uv;
            mesh.triangles=triangles;
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            ctx.AddObjectToAsset("mesh."+mesh.name,mesh);

            var go=Child(mesh.name,skin?rig.transform:rig.nodes[parent]);
            Renderer renderer;
            if(skin)
            {
                mesh.bindposes=bind;
                mesh.boneWeights=weights;
                var arms=go.AddComponent<SkinnedMeshRenderer>();
                arms.sharedMesh=mesh;
                arms.rootBone=rig.transform;
                arms.bones=bones;
                arms.localBounds=new Bounds(new Vector3(0,-.18f,.33f),Vector3.one*2.8f);
                arms.quality=SkinQuality.Bone4;
                arms.updateWhenOffscreen=true;
                renderer=arms;
            }
            else
            {
                go.AddComponent<MeshFilter>().sharedMesh=mesh;
                renderer=go.AddComponent<MeshRenderer>();
            }
            renderer.sharedMaterial=mats[material];
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            renderer.lightProbeUsage=LightProbeUsage.BlendProbes;
            renderer.reflectionProbeUsage=ReflectionProbeUsage.Simple;
            renderer.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
            if(material==2)rig.indicator=renderer;
        }

        static readonly string[] Channels={"m_LocalPosition.x","m_LocalPosition.y","m_LocalPosition.z",
            "m_LocalRotation.x","m_LocalRotation.y","m_LocalRotation.z","m_LocalRotation.w",
            "m_LocalScale.x","m_LocalScale.y","m_LocalScale.z"};

        internal static AnimationClip ReadClip(BinaryReader r,AssetImportContext ctx,string[] nodes,string name,string prefix="KV2_",float fps=60)
        {
            int count=r.ReadInt32(), n=nodes.Length*10;
            if(count<2 || count>4096)throw new InvalidDataException("KV2 clip length");
            var clip=new AnimationClip{name=prefix+name,frameRate=fps,wrapMode=WrapMode.ClampForever};
            var rows=new float[count*n];
            for(int i=0;i<rows.Length;++i)rows[i]=r.ReadSingle();
            var bindings=new EditorCurveBinding[n];
            var curves=new AnimationCurve[n];
            for(int c=0;c<n;c++)
            {
                string path=c<10?"Gun":"Gun/"+nodes[c/10];
                bindings[c]=EditorCurveBinding.FloatCurve(path,typeof(Transform),Channels[c%10]);
                // Keep both endpoint keys even when a track is constant so
                // switching clips always overwrites the previous sample.
                bool constant=true;
                for(int i=1;i<count && constant;i++)constant=Mathf.Abs(rows[i*n+c]-rows[c])<.0000005f;
                Keyframe[] keys;
                if(constant)
                    keys=new[]{new Keyframe(0,rows[c]),new Keyframe((count-1)/fps,rows[c])};
                else
                {
                    keys=new Keyframe[count];
                    for(int i=0;i<count;i++)
                    {
                        int k=i*n+c;
                        float left=i==0?0:(rows[k]-rows[k-n])*fps;
                        float right=i==count-1?0:(rows[k+n]-rows[k])*fps;
                        keys[i]=new Keyframe(i/fps,rows[k],left,right);
                    }
                }
                curves[c]=new AnimationCurve(keys);
            }
            AnimationUtility.SetEditorCurves(clip,bindings,curves);
            clip.EnsureQuaternionContinuity();
            ctx.AddObjectToAsset("take."+name,clip);
            return clip;
        }

        static Vector4 Param(BinaryReader r)=>new Vector4(r.ReadSingle(),r.ReadSingle(),r.ReadSingle(),1);
        static void ImportCuff(BinaryReader r,AssetImportContext ctx,KV2Rig rig)
        {
            rig.energy=new float[1+Mathf.RoundToInt(rig.clips[(int)KV2Rig.Take.Guard].length*60f)];
            for(int i=0;i<rig.energy.Length;i++)rig.energy[i]=r.ReadSingle();
            rig.emitter=Vector(r);
            int count=r.ReadInt32();
            if(count<1 || count>64)throw new InvalidDataException("Emitter materials");
            rig.plates=new Mesh[count];
            var shader=Resource<Shader>(ctx,"KV2Surface.shader");
            rig.plateMaterials=new Material[count];
            for(int i=0;i<count;i++)
            {
                var mat=new Material(shader){name="臂带 "+i};
                mat.SetFloat("_Part",5);
                mat.SetVector("_Tint",Param(r));
                mat.SetVector("_Finish",Param(r));
                rig.plateMaterials[i]=mat;
                ctx.AddObjectToAsset("plateMat."+i,mat);
                int vc=r.ReadInt32(),tc=r.ReadInt32();
                if(vc<3 || tc<1 || vc>500000 || tc>500000)throw new InvalidDataException("Emitter mesh");
                var pos=new Vector3[vc];
                var ns=new Vector3[vc];
                var uv=new Vector2[vc];
                for(int j=0;j<vc;j++){pos[j]=Vector(r);ns[j]=Vector(r);uv[j]=new Vector2(r.ReadSingle(),r.ReadSingle());}
                var indices=new int[tc*3];
                for(int j=0;j<indices.Length;j++)indices[j]=r.ReadInt32();
                var mesh=new Mesh{name="KV2_Cuff_"+i,indexFormat=vc>65535?IndexFormat.UInt32:IndexFormat.UInt16,
                    vertices=pos,normals=ns,uv=uv,triangles=indices};
                mesh.RecalculateBounds();
                rig.plates[i]=mesh;
                ctx.AddObjectToAsset("plate."+i,mesh);
            }
        }

        public override void OnImportAsset(AssetImportContext ctx)
        {
            using var r=new BinaryReader(File.OpenRead(ctx.assetPath));
            if(Encoding.ASCII.GetString(r.ReadBytes(4))!="DWK1")throw new InvalidDataException("Format");
            var mats=Materials(ctx);
            var root=Child("KV2_06");
            // In a Player (unlike the editor), non-legacy SampleAnimation
            // requires a root Animator. Its clock is driven entirely by code.
            var animator=root.AddComponent<Animator>();
            animator.applyRootMotion=false;
            animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            var rig=root.AddComponent<KV2Rig>();
            var bones=new Transform[r.ReadInt32()];
            if(bones.Length!=72)throw new InvalidDataException("06 skeleton");
            var bind=new Matrix4x4[bones.Length];
            rig.nodes=new Transform[bones.Length+KV2Rig.FirstBone];
            var gun=rig.nodes[0]=Child("Gun",root.transform).transform;
            rig.nodes[1]=Child("Magazine",gun).transform;
            rig.nodes[2]=Child("Trigger",gun).transform;
            rig.nodes[3]=Child("Sight",gun).transform;
            for(int b=0;b<bones.Length;b++)
            {
                bones[b]=rig.nodes[b+KV2Rig.FirstBone]=Child(ReadName(r),gun).transform;
                for(int i=0;i<4;i++)for(int j=0;j<4;j++)bind[b][i,j]=r.ReadSingle();
            }
            rig.muzzleLocal=Vector(r);
            Vector(r); // Reserved optic marker.
            rig.flashMaterial=mats[5];
            rig.fieldMaterial=new Material(Resource<Shader>(ctx,"GuardField.shader")){name="蜂窝盾"};
            ctx.AddObjectToAsset("field",rig.fieldMaterial);
            int meshes=r.ReadInt32();
            for(int i=0;i<meshes;i++)Geometry(r,ctx,rig,bones,bind,mats);
            var names=Array.ConvertAll(rig.nodes,b=>b.name);
            var takes=Enum.GetNames(typeof(KV2Rig.Take));
            rig.clips=new AnimationClip[takes.Length];
            for(int i=0;i<takes.Length;++i)rig.clips[i]=ReadClip(r,ctx,names,takes[i]);
            if(r.ReadInt32()!=31)throw new InvalidDataException("KV2 trigger path");
            rig.fingerPositions=new Vector3[31*4];
            rig.fingerRotations=new Quaternion[31*4];
            for(int i=0;i<rig.fingerPositions.Length;i++)
            {
                rig.fingerPositions[i]=Vector(r);
                rig.fingerRotations[i]=new Quaternion(r.ReadSingle(),r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
            }
            ImportCuff(r,ctx,rig);
            if(r.BaseStream.Position!=r.BaseStream.Length)throw new InvalidDataException("Unexpected trailing data");
            rig.Sample(KV2Rig.Take.Poses,1);
            ctx.AddObjectToAsset("KV2_06",root);
            ctx.SetMainObject(root);
        }
    }
}
