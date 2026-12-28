using UnityEditor;
using UnityEngine;

namespace DarkWoods.EditorTools
{
    [CustomEditor(typeof(BossSpeech))]
    public sealed class BossSpeechEditor : Editor
    {
        [MenuItem("工具/Sonny/首领与复活台词")]
        static void Open()
        {
            Selection.activeObject=BossSpeech.Load();
            EditorGUIUtility.PingObject(Selection.activeObject);
        }

        static void Field(SerializedProperty line,string label)
        {
            EditorGUILayout.LabelField(label,EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(line.FindPropertyRelative("台词"),GUIContent.none);
            EditorGUILayout.PropertyField(line.FindPropertyRelative("录音"),new GUIContent("可选录音"));
        }
        public override void OnInspectorGUI()
        {
            if(GUILayout.Button("编辑全部台词与录音（含入港）"))SonnyDialogueWindow.Open();
            serializedObject.Update();
            EditorGUILayout.HelpBox("进入阶段时说一次。留空即静音。可挂对应录音，未指定时沿用匹配原文的录音或当前 Sonny 音色。修改后保存项目。",MessageType.Info);
            foreach(string title in System.Enum.GetNames(typeof(BossSpeaker)))
            {
                var script=serializedObject.FindProperty(title);
                if(!(script.isExpanded=EditorGUILayout.Foldout(script.isExpanded,title,true)))continue;
                var arr=script.FindPropertyRelative("各阶段");
                bool whale=title==nameof(BossSpeaker.利维坦);
                if(whale)EditorGUILayout.HelpBox("各阶段和击败台词由独立关与修普诺斯港共用。",MessageType.Info);
                int count=whale ? Mathf.Max(1,LeviathanEditor.Shared?.Count??arr.arraySize) :
                    Mathf.Max(1,EditorGUILayout.DelayedIntField("台词阶段数",arr.arraySize));
                int before=arr.arraySize;
                if(!whale || before<count)arr.arraySize=count;
                for(int i=0;i<count;i++)
                {
                    var line=arr.GetArrayElementAtIndex(i);
                    if(i>=before)
                    {
                        line.FindPropertyRelative("台词").stringValue="";
                        line.FindPropertyRelative("录音").objectReferenceValue=null;
                    }
                    Field(line,$"第 {i+1} 阶段");
                }
                if(title=="巴贝奇")Field(serializedObject.FindProperty("逻辑强力场"),"首次释放逻辑强力场");
                Field(script.FindPropertyRelative("击败"),"击败"+title);
            }
            Field(serializedObject.FindProperty("出舱"),"玩家复活 · 打印机开门后");
            serializedObject.ApplyModifiedProperties();
        }
    }
}
