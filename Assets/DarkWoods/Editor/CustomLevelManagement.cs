using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkWoods.EditorTools
{
    public partial class DarkWoodsWorkshop
    {
        string renaming, levelName;
        static readonly string[] ReservedLevels=
        {
            "新手教程关","新手教程关_巨构版","修普诺斯港","修普诺斯港（原版）","修普诺斯港_雨后遗城","零号摄影棚",
            "灰潮港","交通中心","交通中枢","Boss_PillarOfLament","开始界面","MainMenu","GameScene","Persistents",
            "GameResourcesSubScene","SpawnPointsSubScene"
        };

        static bool Reserved(GameLibrary library,string name) =>
            ReservedLevels.Contains(name,StringComparer.OrdinalIgnoreCase) ||
            library.关卡.Contains(name,StringComparer.OrdinalIgnoreCase);

        // Avoid scanning the asset database on every repaint of every custom level.
        static SpecialZoneDefinition[] zones;
        [InitializeOnLoadMethod]
        static void WatchSceneReferences()=>EditorApplication.projectChanged+=()=>zones=null;

        internal static bool CanManage(GameLibrary library,string path)
        {
            if(!library || string.IsNullOrEmpty(path) || !path.StartsWith("Assets/",StringComparison.Ordinal) ||
               !path.EndsWith(".unity",StringComparison.OrdinalIgnoreCase) || path.Contains("/../") ||
               !library.自建关卡路径.Contains(path) || Reserved(library,Path.GetFileNameWithoutExtension(path)) ||
               path.StartsWith(Root+"/Scenes/灰潮港/",StringComparison.OrdinalIgnoreCase) ||
               !AssetDatabase.LoadAssetAtPath<SceneAsset>(path))return false;
            if(EditorSceneManager.playModeStartScene && AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene)==path)
                return false;
            zones??=AssetDatabase.FindAssets("t:SpecialZoneDefinition")
                .Select(id=>AssetDatabase.LoadAssetAtPath<SpecialZoneDefinition>(AssetDatabase.GUIDToAssetPath(id))).ToArray();
            foreach(var zone in zones)
            {
                if(!zone || string.IsNullOrWhiteSpace(zone.战斗关卡场景))continue;
                var target=zone.战斗关卡场景.Replace('\\','/');
                if(string.Equals(target,path,StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(target,Path.GetFileNameWithoutExtension(path),StringComparison.OrdinalIgnoreCase))return false;
            }
            return true;
        }

        void CustomLevelRow(string label,string path)
        {
            if(!CanManage(db,path)){SceneButton(label,path);return;}
            using(new EditorGUILayout.HorizontalScope())
            {
                if(renaming==path)
                {
                    levelName=EditorGUILayout.TextField(levelName);
                    if(GUILayout.Button("确定",GUILayout.Width(52)))ChangeLevel(path,levelName.Trim());
                    if(GUILayout.Button("取消",GUILayout.Width(52)))renaming=null;
                    return;
                }
                SceneButton(label,path);
                if(GUILayout.Button("重命名",GUILayout.Width(66))){renaming=path;levelName=label;}
                if(GUILayout.Button("删除",GUILayout.Width(52)) &&
                   EditorUtility.DisplayDialog("删除自建关卡","将以下场景移入回收站，同时从选关列表和构建设置移除。\n\n"+path,
                       "移入回收站","取消"))ChangeLevel(path,null);
            }
        }

        void ChangeLevel(string path,string name)
        {
            var error=ChangeCustomLevel(db,path,name);
            if(error!=null)EditorUtility.DisplayDialog("未能修改关卡",error,"知道了");
            else renaming=null;
            GUIUtility.ExitGUI();
        }

        // A null name requests removal. Capture old paths before Unity remaps GUIDs on rename.
        internal static string ChangeCustomLevel(GameLibrary library,string path,string name)
        {
            zones=null;
            if(EditorApplication.isPlayingOrWillChangePlaymode || !CanManage(library,path))
                return "内置、剧情、启动场景及特殊区域依赖的关卡受保护。";
            string dest=null;
            if(name!=null)
            {
                if(string.IsNullOrWhiteSpace(name) || name!=name.Trim() || name.EndsWith(".") ||
                   name.IndexOfAny(Path.GetInvalidFileNameChars())>=0 || name.Contains('/') || name.Contains('\\') ||
                   name.EndsWith(".unity",StringComparison.OrdinalIgnoreCase))
                    return "请输入有效的关卡名，无需输入 .unity 后缀。";
                dest=path.Substring(0,path.LastIndexOf('/')+1)+name+".unity";
                if(dest==path)return null;
                if(Reserved(library,name) || File.Exists(dest) || library.自建关卡路径.Contains(dest,StringComparer.OrdinalIgnoreCase))
                    return "名称已存在或受保护，请换一个名称。";
                string issue=AssetDatabase.ValidateMoveAsset(path,dest);
                if(!string.IsNullOrEmpty(issue))return issue;
            }
            var build=EditorBuildSettings.scenes;
            var paths=build.Select(s=>s.path).ToArray();
            var scene=SceneManager.GetSceneByPath(path);
            bool reopen=scene.isLoaded;
            bool active=scene==SceneManager.GetActiveScene();
            Scene blank=default;
            if(reopen)
            {
                if(scene.isDirty && (!EditorSceneManager.SaveModifiedScenesIfUserWantsTo(new[]{scene}) || scene.isDirty))
                    return "请先保存关卡的未保存修改。";
                if(SceneManager.sceneCount==1)blank=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
                if(!EditorSceneManager.CloseScene(scene,true))return "无法关闭关卡。";
            }
            string error=dest==null
                ? (AssetDatabase.MoveAssetToTrash(path) ? null : "无法移入回收站，场景和列表均保留。")
                : AssetDatabase.MoveAsset(path,dest);
            bool success=string.IsNullOrEmpty(error);
            if(success)
            {
                library.自建关卡路径=library.自建关卡路径.Select(p=>p==path?dest:p).Where(p=>p!=null).ToArray();
                EditorUtility.SetDirty(library);
                AssetDatabase.SaveAssetIfDirty(library);
                for(int i=0;i<build.Length;i++)
                    if(paths[i]==path && dest!=null)build[i]=new EditorBuildSettingsScene(dest,build[i].enabled);
                EditorBuildSettings.scenes=build.Where((_,i)=>dest!=null || paths[i]!=path).ToArray();
            }
            if(reopen && (!success || dest!=null))
            {
                var opened=EditorSceneManager.OpenScene(success?dest:path,OpenSceneMode.Additive);
                if(active)SceneManager.SetActiveScene(opened);
                if(blank.isLoaded)EditorSceneManager.CloseScene(blank,true);
            }
            return success?null:error;
        }
    }
}
