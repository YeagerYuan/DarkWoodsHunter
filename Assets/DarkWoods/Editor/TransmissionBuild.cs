using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEditor.SceneManagement;
using UnityEngine.ProBuilder;
using Object=UnityEngine.Object;

namespace DarkWoods.EditorTools
{
    public static partial class TransmissionBuild
    {
        const string Root="Assets/DarkWoods/Game/";
        const string Loose=Root+"Prefabs/关卡物资/";
        const string Bundle=Root+"Resources/";
        [MenuItem("DarkWoods/教学/补建缺失的档案和远望预制体")]
        public static void Install()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException();
            if(!AssetDatabase.LoadAssetAtPath<SonnyChapter>(Bundle+"Sonny.asset"))
            {
                var d=ScriptableObject.CreateInstance<SonnyChapter>();
                d.对话=AssetDatabase.LoadAssetAtPath<TextAsset>(Bundle+"Sonny01.txt");
                d.首台终端=AssetDatabase.LoadAssetAtPath<GameObject>(Loose+"记忆体电脑.prefab");
                if(!d.对话 || !d.首台终端)throw new InvalidOperationException("缺少教学资产");
                AssetDatabase.CreateAsset(d,Bundle+"Sonny.asset");
            }
            var scene=EditorSceneManager.NewPreviewScene();
            try
            {
                for(int i=0;i<2;i++)
                {
                    Item kind=i==0?Item.红狙:Item.蓝狙;
                    var path=Loose+kind.Label()+".prefab";
                    if(AssetDatabase.LoadAssetAtPath<GameObject>(path))continue;
                    var obj=new GameObject(kind.Label());
                    SceneManager.MoveGameObjectToScene(obj,scene);
                    var prop=obj.AddComponent<ArenaObject>();prop.类型=Role.散落物资;prop.散落类型=kind;prop.散落数量=1;
                    var gun=Hunter.BuildMarksman(obj.transform,i);
                    gun.transform.localRotation=Quaternion.Euler(0,90,90);
                    gun.transform.localPosition=new(-.2f,.065f,0);
                    foreach(var renderer in gun.GetComponentsInChildren<Renderer>())
                    {
                        var block=new MaterialPropertyBlock();renderer.GetPropertyBlock(block);
                        renderer.sharedMaterial=Paint(block.GetColor("_BaseColor"));renderer.SetPropertyBlock(null);
                    }
                    var collider=obj.AddComponent<BoxCollider>();collider.center=new(0,.08f,0);collider.size=new(1.11f,.15f,.32f);collider.isTrigger=true;
                    if(!PrefabUtility.SaveAsPrefabAsset(obj,path))throw new InvalidOperationException(path);
                }
            }
            finally{EditorSceneManager.ClosePreviewScene(scene);}
            Debug.Log("SONNY / 安装完成");
        }
        static Material Paint(Color color)
        {
            string path=Root+"Data/HYP_"+ColorUtility.ToHtmlStringRGB(color)+".mat";
            var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(mat)return mat;
            mat=new Material(Shader.Find("Universal Render Pipeline/Lit")){color=color};
            mat.SetFloat("_Smoothness",.35f);mat.SetFloat("_Metallic",.44f);
            AssetDatabase.CreateAsset(mat,path);return mat;
        }
    }
}