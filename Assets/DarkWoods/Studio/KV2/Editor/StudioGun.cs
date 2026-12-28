using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace DarkWoods.Studio.Editor
{
    // A weapon supplies gun-local mechanical deltas and 72 animated transforms.
    // Reuse the authored prefab, the 06 skin and the studio surface response.
    internal static class StudioGun
    {
        // 批量导入时 Unity 可能先处理脚本资源，再生成同批预制体。
        // 登记产物依赖后，预制体就绪时 Unity 会重新导入动作。
        internal static bool WaitingForPrefab(AssetImportContext ctx,string id)
        {
            string path=$"Assets/DarkWoods/Studio/{id}/{id}.prefab";
            ctx.DependsOnArtifact(path);
            return File.Exists(path) && !AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        internal static T Read<T>(AssetImportContext ctx,string path) where T:Object
        {
            path="Assets/DarkWoods/Studio/"+path;
            ctx.DependsOnArtifact(path);
            var asset=AssetDatabase.LoadAssetAtPath<T>(path);
            if(!asset)throw new InvalidDataException("摄影棚缺少资源 "+path);
            return asset;
        }

        internal static GameObject Child(string name,Transform parent=null)
        {
            var obj=new GameObject(name){layer=KV2Rig.ViewLayer};
            if(parent)obj.transform.SetParent(parent,false);
            return obj;
        }

        internal static void Finish(Renderer renderer,Material mat)
        {
            renderer.sharedMaterial=mat;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            renderer.lightProbeUsage=LightProbeUsage.BlendProbes;
            renderer.reflectionProbeUsage=ReflectionProbeUsage.Simple;
            renderer.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
        }

        internal static void Arms(Transform root,Transform[] bones,KV2Rig source)
        {
            foreach(var mesh in source.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var skin=Child(mesh.name,root).AddComponent<SkinnedMeshRenderer>();
                skin.sharedMesh=mesh.sharedMesh;
                skin.bones=bones;
                skin.rootBone=root;
                skin.localBounds=mesh.localBounds;
                skin.quality=SkinQuality.Bone4;
                skin.updateWhenOffscreen=true;
                Finish(skin,mesh.sharedMaterial);
            }
        }

        internal static KV2Rig Create(BinaryReader r,AssetImportContext ctx,string id,string header,
            string mechanism,out string[] names)
        {
            var source=Read<GameObject>(ctx,"KV2/Resources/StudioKV2.dwkv2").GetComponent<KV2Rig>();
            if(Encoding.ASCII.GetString(r.ReadBytes(4))!=header || r.ReadInt32()!=source.nodes.Length)
                throw new InvalidDataException(id+" 动作文件格式或骨架不匹配");
            var root=Child(id+"_06");
            var animator=root.AddComponent<Animator>();
            animator.applyRootMotion=false;
            animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            var model=root.AddComponent<KV2Rig>();
            names=new string[source.nodes.Length];
            model.nodes=new Transform[names.Length];
            for(int i=0;i<names.Length;i++)
            {
                string expected=i==3?mechanism:source.nodes[i].name;
                names[i]=KV2Importer.ReadName(r);
                if(names[i]!=expected)throw new InvalidDataException(id+" 缺少节点 "+expected);
                model.nodes[i]=Child(names[i],i==0?root.transform:model.nodes[0]).transform;
            }
            var bones=new Transform[model.nodes.Length-KV2Rig.FirstBone];
            Array.Copy(model.nodes,KV2Rig.FirstBone,bones,0,bones.Length);
            Arms(root.transform,bones,source);
            model.plates=source.plates;
            model.plateMaterials=source.plateMaterials;
            model.emitter=source.emitter;
            model.fieldMaterial=source.fieldMaterial;
            model.flashMaterial=source.flashMaterial;
            return model;
        }

        internal static (Transform prefab,Material paint) Load(AssetImportContext ctx,KV2Rig rig,string id,string muzzlePath)
        {
            var prefab=Read<GameObject>(ctx,$"{id}/{id}.prefab").transform;
            var paint=new Material(Read<Shader>(ctx,"KV2/KV2Surface.shader")){name=id+" · 摄影棚"};
            Texture2D Map(string n)=>Read<Texture2D>(ctx,$"{id}/{id}_"+n+".png");
            paint.SetTexture("_MainTex",Map("BaseColor"));
            paint.SetTexture("_Normals",Map("Normal"));
            paint.SetTexture("_ORM",Map("Mask"));
            paint.SetTexture("_Emission",Map("Emission"));
            paint.SetFloat("_Part",-1);
            ctx.AddObjectToAsset(id+".paint",paint);

            var muzzle=prefab.Find(muzzlePath);
            if(!muzzle)throw new InvalidDataException(id+" 缺少枪口定位点");
            rig.muzzleLocal=prefab.InverseTransformPoint(muzzle.position);
            return (prefab,paint);
        }

        internal static string Group(Transform part,Transform prefab)
        {
            var top=part;
            while(top.parent && top.parent!=prefab)top=top.parent;
            if(top.parent!=prefab)throw new InvalidDataException(prefab.name+" 网格层级不符");
            return top.name;
        }

        internal static void Attach(Transform parent,Transform prefab,Transform part,Mesh mesh,Material paint,string id)
        {
            var go=Child(id+"_"+part.name,parent);
            go.transform.SetLocalPositionAndRotation(prefab.InverseTransformPoint(part.position),
                Quaternion.Inverse(prefab.rotation)*part.rotation);
            go.transform.localScale=part.lossyScale;
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            Finish(go.AddComponent<MeshRenderer>(),paint);
        }
    }
}
