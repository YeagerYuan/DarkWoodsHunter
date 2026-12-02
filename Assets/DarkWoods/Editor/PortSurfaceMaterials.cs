using System.IO;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
namespace DarkWoods.EditorTools
{
    public static partial class PortBuilder
    {
        static Texture2D TextureAt(string key,bool normal=false){
            if(string.IsNullOrEmpty(key))return null;
            string path=Root+"/Media"+key+".tga";
            if(normal && AssetImporter.GetAtPath(path) is TextureImporter importer &&
                (importer.textureType!=TextureImporterType.NormalMap||!importer.flipGreenChannel)){
                importer.textureType=TextureImporterType.NormalMap;importer.flipGreenChannel=true;importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
        static void SourceSurface(Material mat,string key,JObject row){
            if(key.Contains("PrototypeGrid")){
                mat.shader=Shader.Find("DarkWoods/Prototype Grid");
                string[] source={"SurfaceColor","TopSurfaceColor","GridColor","SubGridColor","TopGridColor","TopSubGridGridColor"};
                string[] targets={"_Side","_Top","_Major","_Minor","_TopMajor","_TopMinor"};
                for(int i=0;i<source.Length;i++)if(row?[source[i]] is JArray v)
                    mat.SetColor(targets[i],new Color((float)v[0],(float)v[1],(float)v[2],1));
                if(row?["Line Dimensions"] is JArray dim)mat.SetVector("_Lines",new Vector4((float)dim[0],(float)dim[1],(float)dim[2],0));
                return;
            }
            string basePath=(string)(row?["Albedo"]??row?["Base Texture"]);
            string normal=(string)(row?["Normal"]??row?["BNormal"]);
            if(key.EndsWith("/Rifle/Materials/M_Rifle")){basePath="/Game/Weapons/Rifle/Textures/T_Rifle_BC";normal="/Game/Weapons/Rifle/Textures/T_Rifle_N";}
            if(string.IsNullOrEmpty(basePath))return;
            var albedo=TextureAt(basePath);if(!albedo)return;
            mat.SetTexture("_BaseMap",albedo);mat.SetColor("_BaseColor",Color.white);
            var bump=TextureAt(normal,true);if(bump){mat.SetTexture("_BumpMap",bump);mat.EnableKeyword("_NORMALMAP");}
            var packed=(string)(row?["AORM"]??row?["MRA"]);if(string.IsNullOrEmpty(packed))return;
            string maskPath=Generated+"/Materials/SurfaceMasks/"+Path.GetFileName(packed)+".png";
            var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(maskPath);
            if(tex){var importer=(TextureImporter)AssetImporter.GetAtPath(maskPath);if(importer.sRGBTexture){importer.sRGBTexture=false;importer.SaveAndReimport();tex=AssetDatabase.LoadAssetAtPath<Texture2D>(maskPath);}
                mat.SetTexture("_MetallicGlossMap",tex);mat.SetTexture("_OcclusionMap",tex);mat.SetFloat("_Smoothness",1);mat.SetFloat("_Metallic",1);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");mat.EnableKeyword("_OCCLUSIONMAP");}
        }
        public static string RestorePresentationMaterials(){
            var source=JObject.Parse(File.ReadAllText(Raw+"/data.json"));int count=0;
            foreach(var entry in source.Properties()){
                if(!(entry.Value is JObject row))continue;string key=entry.Name;
                if(!key.Contains("PrototypeGrid")&&row["Albedo"]==null&&row["Base Texture"]==null&&!key.EndsWith("/Rifle/Materials/M_Rifle"))continue;
                var mat=AssetDatabase.LoadAssetAtPath<Material>(Generated+"/Materials"+key+".mat");
                if(!mat)continue;SourceSurface(mat,key,row);EditorUtility.SetDirty(mat);AssetDatabase.SaveAssetIfDirty(mat);count++;
            }
            int bound=BindImportedMaterials();
            return $"已恢复 {count} 个源材质，更新了 {bound} 个模型的材质槽";
        }
        static int BindImportedMaterials(){
            var all=new Dictionary<string,Material>();
            foreach(string id in AssetDatabase.FindAssets("t:Material",new[]{Generated+"/Materials/Game"})){
                var asset=AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(id));
                if(!asset)continue;
                if(all.ContainsKey(asset.name))all[asset.name]=null;else all.Add(asset.name,asset);
            }
            int changed=0;
            foreach(string id in AssetDatabase.FindAssets("t:Model",new[]{Root+"/Media/Game"})){
                string path=AssetDatabase.GUIDToAssetPath(id);
                if(path.Contains("/Animations/")||!(AssetImporter.GetAtPath(path) is ModelImporter importer))continue;
                var model=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(!model)continue;
                bool dirty=false;
                foreach(var renderer in model.GetComponentsInChildren<Renderer>(true))
                    foreach(var imported in renderer.sharedMaterials){
                        if(!imported||AssetDatabase.GetAssetPath(imported)!=path)continue;
                        if(!all.TryGetValue(imported.name,out var native)||!native)continue;
                        importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material),imported.name),native);dirty=true;
                    }
                if(dirty){importer.SaveAndReimport();changed++;}
            }
            return changed;
        }
    }
}

