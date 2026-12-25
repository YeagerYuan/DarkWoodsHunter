using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace DarkWoods.EditorTools
{
    [InitializeOnLoad]
    public static class FoundryRoomSync
    {
        const string AssetPath="Assets/DarkWoods/Game/Resources/P15/SharedPit.prefab";

        static FoundryRoomSync()=>EditorSceneManager.sceneSaved+=OnSaved;

        static void OnSaved(Scene scene)
        {
            if(scene.path==P15Layout.ScenePath && !EditorApplication.isPlayingOrWillChangePlaymode)
                Export(scene);
        }

        public static void BakeBatch()
        {
            if(!Application.isBatchMode)throw new InvalidOperationException("仅供隔离工程使用");
            Export(EditorSceneManager.OpenScene(P15Layout.ScenePath));
        }

        static void Export(Scene scene)
        {
            var roots=scene.GetRootGameObjects();
            var layout=roots.Select(r=>r.GetComponent<P15Layout>()).FirstOrDefault(l=>l);
            var spawn=roots.Select(r=>r.GetComponent<ArenaObject>()).FirstOrDefault(o=>o && o.类型==Role.出生点);
            var boss=BabbageEditor.FindFurnace(scene);
            if(!layout || !spawn || !boss || !roots.Any(r=>r.name=="井壁 03") || !roots.Any(r=>r.name=="铸造井底板"))
                throw new InvalidOperationException("铸造场缺少布局、出生点、炉体、底板或入口井壁，已保留上次港区场地。");

            var preview=EditorSceneManager.NewPreviewScene();
            try
            {
                var root=new GameObject("SharedPit");
                SceneManager.MoveGameObjectToScene(root,preview);
                var template=root.AddComponent<P15RoomTemplate>();
                template.dimensions=layout.dimensions;
                template.entry=spawn.transform.position;
                template.facing=spawn.transform.rotation;
                template.bossPosition=boss.transform.position;
                template.bossRotation=boss.transform.rotation;
                foreach(var original in roots)
                {
                    // Omit scene controllers, lighting and the original actor. Keep authored geometry,
                    // collision, disabled covers, supply objects and the entire phase-four route.
                    if(original==layout.gameObject || original==spawn.gameObject || original==boss.transform.root.gameObject ||
                        original.GetComponent<Light>() || original.GetComponent<Camera>() ||
                        original.name is "径向刻度" or "地面环带" or "井壁安全线" or "掩体识别带")continue;
                    if(original.transform!=layout.四阶段飞天障碍物 && !original.GetComponentInChildren<Renderer>(true)
                        && !original.GetComponentInChildren<Collider>(true))continue;
                    var copy=Object.Instantiate(original,root.transform,false);
                    copy.name=original.name;
                    if(original.transform==layout.四阶段飞天障碍物)
                    {
                        copy.SetActive(false);
                        template.platforms=copy.transform;
                    }
                }
                if(layout.四阶段飞天障碍物 && !template.platforms)
                    throw new InvalidOperationException("四阶段飞天障碍物应为独立根物体，已保留上次港区场地。");
                PrefabUtility.SaveAsPrefabAsset(root,AssetPath,out bool saved);
                if(!saved)throw new InvalidOperationException("港区巴贝奇场地同步失败");
                Debug.Log($"铸造场已同步到港区，直径 {layout.dimensions.diameter} 米，场地根物体 {root.transform.childCount} 个");
            }
            finally {EditorSceneManager.ClosePreviewScene(preview);}
        }
    }
}
