using UnityEditor;
using UnityEngine;

namespace DarkWoods.EditorTools
{
    public sealed class FieldGearEditor : EditorWindow
    {
        PlayerBalance player;
        [MenuItem("工具/道具数值编辑器")]
        public static void Open()=>GetWindow<FieldGearEditor>("道具数值编辑器");
        void OnEnable()
        {
            minSize=new Vector2(425,520);
            player=AssetDatabase.LoadAssetAtPath<PlayerBalance>("Assets/DarkWoods/Game/Data/玩家全局数值.asset");
        }
        void OnGUI()
        {
            var gear=FieldGear.Current;
            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("战术道具与背包",EditorStyles.boldLabel);
            player=(PlayerBalance)EditorGUILayout.ObjectField("治疗参数来源",player,typeof(PlayerBalance),false);
            if(!player||!gear){EditorGUILayout.HelpBox("请检查玩家数值或 FieldGear 资源。",MessageType.Warning);return;}
            using(new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                var dimensions=new SerializedObject(gear);
                var stats=new SerializedObject(player);
                EditorGUILayout.PropertyField(dimensions.FindProperty("急救包占格"),new GUIContent("占格（宽、高）"));
                foreach(var key in new[]{"治疗量","治疗时间","打断伤害"})
                    EditorGUILayout.PropertyField(stats.FindProperty(key));
                EditorGUILayout.PropertyField(dimensions.FindProperty("跳跃装置占格"),new GUIContent("占格（宽、高）"));
                EditorGUILayout.PropertyField(dimensions.FindProperty("跳高倍率"));
                EditorGUILayout.HelpBox("战术区内被动生效，放回仓储区即失效。携带多个不叠加，不会消耗。占格也适用于地面拾取和搜索容器。",MessageType.Info);
                if(dimensions.ApplyModifiedProperties())EditorUtility.SetDirty(gear);
                if(stats.ApplyModifiedProperties())
                {
                    player.治疗时间=Mathf.Max(.1f,player.治疗时间);
                    player.治疗量=Mathf.Max(0,player.治疗量);
                    player.打断伤害=Mathf.Max(0,player.打断伤害);
                    EditorUtility.SetDirty(player);
                }
                foreach(var size in new[]{gear.急救包占格,gear.跳跃装置占格})
                {
                    var grid=player.战术区;
                    if((size.x>grid.x||size.y>grid.y)&&(size.x>grid.y||size.y>grid.x))
                        EditorGUILayout.HelpBox("当前尺寸无法装进战术区，请缩小占格。",MessageType.Warning);
                }
                if(GUILayout.Button("保存道具和治疗数值",GUILayout.Height(30)))
                {
                    AssetDatabase.SaveAssetIfDirty(gear);AssetDatabase.SaveAssetIfDirty(player);
                    ShowNotification(new GUIContent("已保存"));
                }
                EditorGUILayout.Space(12);
                EditorGUILayout.LabelField("放置在 Scene 视野中心",EditorStyles.boldLabel);
                foreach(var item in new[]{Item.无限弹药装置,Item.跳跃型装置,Item.急救包,Item.红色步枪,Item.蓝色步枪})
                    if(GUILayout.Button(item.Label()))Place(item);
                EditorGUILayout.LabelField("直接摆放信物 · 首领掉落点在关卡编辑器调整");
                using(new EditorGUILayout.HorizontalScope())
                    foreach(var token in new[]{Item.巴贝奇的工业核心,Item.利维坦的守卫核心,Item.赫尔墨斯的通讯核心})
                        if(GUILayout.Button(TokenAccess.Kind(token).ToString()))Place(token);
            }
        }
        static void Place(Item kind)
        {
            var path="Assets/DarkWoods/Game/Prefabs/"+(kind==Item.急救包?"PolarityMedkit":"关卡物资/"+kind.Label())+".prefab";
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if(asset)LevelKitEditor.PlaceAtSceneCenter((GameObject)PrefabUtility.InstantiatePrefab(asset));
            else Debug.LogError("缺少物资预制体 "+path);
        }
    }
}
