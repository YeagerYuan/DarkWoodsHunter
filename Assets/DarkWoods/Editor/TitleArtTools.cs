using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using DarkWoods.Opening;

namespace DarkWoods.EditorTools
{
    internal static class TitleArtTools
    {
        const string Menu="工具/开始界面/打开场景与布局";
        [MenuItem(Menu,true)]static bool Ready()=>!EditorApplication.isPlayingOrWillChangePlaymode;
        [MenuItem(Menu)]
        static void FromMenu(){DarkWoodsWorkshop.Open();Open();}
        static void Open()
        {
            if(SceneManager.GetActiveScene().path!=OpeningMenu.Path)
            {
                if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
                EditorSceneManager.OpenScene(OpeningMenu.Path);
            }
            var menu=Object.FindFirstObjectByType<OpeningMenu>();
            if(menu){
                Selection.activeGameObject=menu.gameObject;
                var view=SceneView.lastActiveSceneView;
                if(view){view.in2DMode=true;view.FrameSelected();}
            }
            GUIUtility.ExitGUI();
        }
        static void Place(RectTransform rect,string label)
        {
            if(!rect)return;
            using(new EditorGUILayout.HorizontalScope()){
                EditorGUI.BeginChangeCheck();
                Vector2 p=EditorGUILayout.Vector2Field(label,new Vector2(rect.anchoredPosition.x-rect.rect.width*.5f,-rect.anchoredPosition.y-rect.rect.height*.5f));
                if(EditorGUI.EndChangeCheck()){
                    Undo.RecordObject(rect,"移动"+label);
                    rect.anchoredPosition=new Vector2(p.x+rect.rect.width*.5f,-p.y-rect.rect.height*.5f);
                    EditorSceneManager.MarkSceneDirty(rect.gameObject.scene);
                }
                if(GUILayout.Button("选中",GUILayout.Width(48)))Selection.activeTransform=rect;
            }
        }
        internal static void Panel()
        {
            if(SceneManager.GetActiveScene().path!=OpeningMenu.Path){
                if(GUILayout.Button("开始界面   /   打开场景与布局",GUILayout.Height(27)))Open();
                return;
            }
            var m=Object.FindFirstObjectByType<OpeningMenu>();
            if(!m)return;
            EditorGUILayout.Space();
            using(new EditorGUILayout.VerticalScope(EditorStyles.helpBox)){
                EditorGUILayout.LabelField("终焉之兰    /    开始界面",EditorStyles.boldLabel);
                EditorGUILayout.HelpBox("左上角为原点，向右、向下为正。选中后可在场景视图用矩形工具拖动。在游戏视图检查取景，播放可查看持枪待机与港区录像。",MessageType.Info);
                var so=new SerializedObject(m);so.Update();
                SerializedProperty Prop(string name)=>so.FindProperty(name);
                EditorGUILayout.PropertyField(Prop("editPage"),new GUIContent("预览页面"));
                EditorGUILayout.Slider(Prop("editTime"),0,4.18f,new GUIContent("预览时间（秒）"));
                EditorGUILayout.Space();
                Place(m.logo,"固定标题");Place(m.blossom,"兰花纹章");Place(m.actor,"兰的取景框");
                EditorGUI.BeginChangeCheck();
                var zoom=EditorGUILayout.Slider("人物缩放",m.actor.localScale.x,.45f,1.65f);
                if(EditorGUI.EndChangeCheck()){
                    Undo.RecordObject(m.actor,"调整人物大小");m.actor.localScale=Vector3.one*zoom;
                    EditorSceneManager.MarkSceneDirty(m.gameObject.scene);
                }
                EditorGUILayout.Slider(Prop("tempo"),.5f,1.75f,new GUIContent("呼吸速度"));
                EditorGUILayout.PropertyField(Prop("pistolStyle"),new GUIContent("手枪显示","单独渲染手枪和手套，或将二者与兰合成同一个港景剪影。"));
                Place(m.bird,"Sonny");
                EditorGUILayout.Slider(Prop("birdSize"),.45f,1.4f,new GUIContent("Sonny 缩放"));
                EditorGUILayout.Slider(Prop("petals"),0,1,new GUIContent("飘落花瓣"));
                EditorGUILayout.PropertyField(Prop("reveal"),new GUIContent("悬停显露兰的模型","仅在鼠标处于剪影内时，显示附近一小块真实材质。"));
                if(Prop("reveal").boolValue)EditorGUILayout.Slider(Prop("radius"),48,228,new GUIContent("显露半径"));
                EditorGUILayout.Space();EditorGUILayout.LabelField("当前页面布局",EditorStyles.boldLabel);
                var page=m.pages[Prop("editPage").enumValueIndex];
                Place(page.rect,"整组菜单");
                foreach(var row in page.items)Place(row.rect,"    "+row.action);
                if(so.ApplyModifiedProperties())EditorSceneManager.MarkSceneDirty(m.gameObject.scene);
                EditorGUILayout.HelpBox("每行按钮的位置相对整组菜单保存。标题是固定图形。设置页使用独立页眉。",MessageType.None);
                if(GUILayout.Button("保存开始界面",GUILayout.Height(28)))EditorSceneManager.SaveScene(m.gameObject.scene);
            }
            EditorGUILayout.Space();
        }
    }
}
