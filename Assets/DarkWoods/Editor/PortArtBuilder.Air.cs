using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Object = UnityEngine.Object;

namespace DarkWoods.EditorTools
{
    public static partial class PortArtBuilder
    {
        const string AircraftPrefab = "Assets/DarkWoods/prefab/直升机.prefab";
        const string PatrolPrefab = "Assets/DarkWoods/Game/Prefabs/PolarityDrone.prefab";

        static Material SignalGlass(bool plume)
        {
            string key=plume?"Air_Plasma":"Air_Optic";
            var path=Art+"Finish/"+key+".mat";
            var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!mat)
            {
                var shader=Shader.Find("DarkWoods/Air Signal");
                if(!shader || ShaderUtil.ShaderHasError(shader))throw new InvalidOperationException("灯塔镜组着色器错误");
                mat=new Material(shader){name=key};
                AssetDatabase.CreateAsset(mat,path);
            }
            mat.SetFloat("_Jet",plume?1:0);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void SetupFlightParts(string code, GameObject root, Dictionary<string,Transform> table)
        {
            Renderer Get(string name) => table[name].GetComponent<Renderer>();
            if(code=="R01")
            {
                var rig=root.AddComponent<PatrolOptics>();
                rig.镜组=Get("Iris");
                rig.左滑盖=table["Lid_L"];
                rig.右滑盖=table["Lid_R"];
                rig.推进台=table["Thrusters"];
                rig.镜组.shadowCastingMode=ShadowCastingMode.Off;
                rig.镜组.sharedMaterial=SignalGlass(false);
                Get("Flare").sharedMaterial=SignalGlass(true);
            }
            else
            {
                var fixture=new GameObject("舱顶阅读灯").transform;
                fixture.SetParent(root.transform,false);
                fixture.localPosition=new Vector3(0,1.923f,-.08f);
                var lamp=fixture.gameObject.AddComponent<Light>();
                lamp.type=LightType.Point;
                lamp.shadows=LightShadows.None;
                lamp.range=1.79f;
                lamp.color=new Color(1,.79f,.56f);
                lamp.intensity=1.49f;
                var flightDeck = new GameObject("仪表背光").transform;
                flightDeck.SetParent(root.transform,false);
                flightDeck.localPosition=new Vector3(0,1.72f,1.73f);
                var deck=flightDeck.gameObject.AddComponent<Light>();
                deck.type=LightType.Point;
                deck.shadows=LightShadows.None;
                deck.range=1.42f;
                deck.color=new Color(.66f,.86f,1);
                deck.intensity=.68f;
            }
            var renderers=root.GetComponentsInChildren<Renderer>();
            bool Far(Renderer r) => r.name.StartsWith("Far_");
            var lod=root.AddComponent<LODGroup>();
            var near=renderers.Where(r=>!Far(r)).ToArray();
            var far=renderers.Where(r=>Far(r) || (code=="R01" ?
                 r.name is "Iris" or "AttackBeacon" or "Lid_L" or "Lid_R" :
                 r.name is not ("Trim" or "Interior"))).ToArray();
            lod.SetLODs(new[]{new LOD(code=="H01"?.15f:.054f,near),new LOD(0f,far)});
            lod.RecalculateBounds();
        }

        // Keep root fileIDs, collider nodes and the enemy's existing invulnerability effect.
        static void Fit(string path,string code)
        {
            var outer = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var stage=outer.transform;
                var model=AssetDatabase.LoadAssetAtPath<GameObject>(Library+code+".prefab");
                var prior=stage.Find(code);
                if(!prior)
                {
                    foreach(Transform child in stage.Cast<Transform>().ToArray())
                    {
                        bool legacy = code=="R01"
                            ? child.name is "PolarArmor" or "WarningStripe" or "Keel" or "Frame" or "ChargeCore" or "LeftWing" or "RightWing" or "Barrel"
                            : child.name is "机身主体" or "滑橇起落架" or "MainRotor" or "TailRotor";
                        if(!legacy)continue;
                        if(child.GetComponentInChildren<Collider>(true))
                        {
                            foreach(var renderer in child.GetComponentsInChildren<MeshRenderer>(true))
                            {
                                var filter=renderer.GetComponent<MeshFilter>();
                                Object.DestroyImmediate(renderer);
                                if(filter) Object.DestroyImmediate(filter);
                            }
                        }
                        else Object.DestroyImmediate(child.gameObject);
                    }
                    prior=((GameObject)PrefabUtility.InstantiatePrefab(model,stage)).transform;
                    prior.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
                }
                if(code=="H01")
                {
                    var rotor=outer.GetComponent<HelicopterRotor>();
                    rotor.主旋翼=prior.Find("MainRotor");rotor.尾桨=prior.Find("TailRotor");
                    rotor.顶部防撞灯=prior.Find("Beacon").GetComponent<Renderer>();
                    if(Mathf.Approximately(rotor.关门行程,1.49f))rotor.关门行程=1.571f;
                    rotor.左舱门=prior.Find("Slide_L");rotor.右舱门=prior.Find("Slide_R");
                    if(!rotor.主旋翼||!rotor.尾桨||!rotor.左舱门||!rotor.右舱门)throw new InvalidDataException("H01 转轴缺失");
                }
                else if(!prior.GetComponent<PatrolOptics>() || !stage.Find("ImmuneField"))
                    throw new InvalidDataException("R01 镜组或力场缺失");
                if(!PrefabUtility.SaveAsPrefabAsset(outer,path))throw new IOException(path);
            }
            finally { PrefabUtility.UnloadPrefabContents(outer); }
        }

        [MenuItem("黑暗森林/美术/重新装配 H01 接驳机与 R01 巡逻机器人")]
        public static void Air()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("请退出播放再装配");
            AssetDatabase.Refresh();
            foreach(var tex in new[]{"SaltPaint","SaltDent"})
            {
                var imp=AssetImporter.GetAtPath(Art+tex+".png") as TextureImporter;
                if(!imp)throw new FileNotFoundException(tex);
                imp.textureType=tex=="SaltDent"?TextureImporterType.NormalMap:TextureImporterType.Default;
                imp.sRGBTexture=tex!="SaltDent";imp.mipmapEnabled=true;imp.anisoLevel=4;
                imp.filterMode=FilterMode.Trilinear;imp.textureCompression=TextureImporterCompression.CompressedHQ;
                imp.SaveAndReimport();
            }
            Build("H01");Build("R01");
            Fit(AircraftPrefab,"H01");Fit(PatrolPrefab,"R01");
            AssetDatabase.SaveAssets();
            Debug.Log("AIR H01 + R01 complete");
        }
    }
}