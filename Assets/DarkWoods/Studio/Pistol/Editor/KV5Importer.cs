using System.IO;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace DarkWoods.Studio.Editor
{
    // KV5 carries only sampled poses. All 72 bone names and bind poses are checked
    // against the 06 arms at export. Keep the gun prefab and its atlas authoritative.
    [ScriptedImporter(1,"dwkv5",400)]
    public sealed class KV5Importer : ScriptedImporter
    {
        public override void OnImportAsset(AssetImportContext ctx)
        {
            using var r=new BinaryReader(File.OpenRead(ctx.assetPath));
            var model=StudioGun.Create(r,ctx,"KV5","DWP1","Slide",out var names);
            var root=model.gameObject;
            var (prefab,paint)=StudioGun.Load(ctx,model,"KV5","Emitter/Muzzle");
            // Sights travel with the slide.
            foreach(var mesh in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                int driver=StudioGun.Group(mesh.transform,prefab) switch
                {
                    "Magazine" => KV2Rig.Magazine, "Trigger" => KV2Rig.Trigger,
                    "Slide" => 3, _ => KV2Rig.Gun
                };
                StudioGun.Attach(model.nodes[driver],prefab,mesh.transform,mesh.sharedMesh,paint,"KV5");
            }
            string[] actions={"Base","Steps","Guard"};
            model.clips=new AnimationClip[actions.Length];
            for(int i=0;i<actions.Length;i++)
                model.clips[i]=KV2Importer.ReadClip(r,ctx,names,actions[i],"KV5_");
            model.energy=new float[1+Mathf.RoundToInt(model.clips[2].length*60)];
            for(int i=0;i<model.energy.Length;i++)model.energy[i]=r.ReadSingle();
            if(r.BaseStream.Position!=r.BaseStream.Length)throw new InvalidDataException("KV5 动作长度不符");
            model.clips[0].SampleAnimation(root,0);
            ctx.AddObjectToAsset("KV5_06",root);
            ctx.SetMainObject(root);
        }
    }
}
