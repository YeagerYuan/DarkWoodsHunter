using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace DarkWoods.EditorTools
{
    internal sealed class BossTestWindow : EditorWindow
    {
        static readonly string[] Names={"巴贝奇","利维坦","交通中枢"};
        static readonly int[] Stages={4,1,3};
        static readonly Item[][] Options=Enumerable.Range(0,2).Select(slot=>
            new[]{(Item)(-1)}.Concat(Enum.GetValues(typeof(Item)).Cast<Item>().Where(gun=>gun.Slot()==slot)).ToArray()).ToArray();
        static readonly string[][] Titles=Options.Select(row=>row.Select(gun=>(int)gun<0?"空":gun.Label()).ToArray()).ToArray();
        int boss;
        BossTestLoadout profile;
        PlayerBalance balance;
        Vector2 scroll;
        string Key=>"DarkWoods.BossTest."+Application.dataPath+"."+boss;

        [MenuItem("工具/玩家测试模式")]
        static void Open()=>GetWindow<BossTestWindow>("玩家测试模式");
        void OnEnable()
        {
            minSize=new Vector2(380,415);
            balance=AssetDatabase.LoadAssetAtPath<GameLibrary>("Assets/DarkWoods/Game/游戏资源.asset")?.玩家;
            Read();
        }
        void Read()=>profile=JsonUtility.FromJson<BossTestLoadout>(EditorPrefs.GetString(Key,JsonUtility.ToJson(new BossTestLoadout())));
        void OnGUI()
        {
            if(!balance){EditorGUILayout.HelpBox("缺少玩家数值配置",MessageType.Error);return;}
            EditorGUILayout.Space(8);
            int next=GUILayout.Toolbar(boss,Names);
            if(next!=boss){boss=next;GUI.FocusControl(null);Read();}
            scroll=EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.HelpBox("在战前记忆体旁出生，走入战区开始挑战。每个首领的配置单独保存在本机。",MessageType.Info);
            EditorGUI.BeginChangeCheck();
            profile.health=EditorGUILayout.IntSlider("初始生命",profile.health,1,BossTestLoadout.MaxInitialHealth);
            if(profile.health>balance.生命上限)
                EditorGUILayout.HelpBox($"本次试战生命上限临时提高到 {profile.health}，记忆体回血和复活均按此值恢复。",MessageType.Info);
            int stages=boss==1 ? Mathf.Max(1,LeviathanEditor.Shared?.Count??1) : Stages[boss];
            profile.phase=stages>1 ? EditorGUILayout.IntSlider("起始阶段",profile.phase,1,stages) : 1;
            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("枪械槽位    /    近战刀始终保留",EditorStyles.boldLabel);
            for(int i=0;i<6;i+=2)
            {
                using(new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label((i/2+1).ToString(),GUILayout.Width(18));
                    for(int slot=0;slot<2;slot++)
                    {
                        int at=i+slot;
                        int selected=Math.Max(0,Array.IndexOf(Options[slot],profile.guns[at]));
                        profile.guns[at]=Options[slot][EditorGUILayout.Popup(selected,Titles[slot])];
                    }
                }
            }
            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("装备区",EditorStyles.boldLabel);
            profile.unlimited=EditorGUILayout.Toggle("无限弹药装置",profile.unlimited);
            profile.jump=EditorGUILayout.Toggle("跳跃型装置",profile.jump);
            profile.red=Mathf.Max(0,EditorGUILayout.IntField("红色备弹",profile.red));
            profile.blue=Mathf.Max(0,EditorGUILayout.IntField("蓝色备弹",profile.blue));
            profile.kits=Mathf.Max(0,EditorGUILayout.IntField("急救包",profile.kits));
            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("普通背包",EditorStyles.boldLabel);
            for(int i=0;i<profile.cargo.Length;i++)
            {
                using(new EditorGUILayout.HorizontalScope())
                {
                    profile.cargo[i]=(Item)EditorGUILayout.EnumPopup(profile.cargo[i]);
                    if(GUILayout.Button("移除",GUILayout.Width(58)))
                        profile.cargo=profile.cargo.Where((_,j)=>j!=i).ToArray();
                }
            }
            if(GUILayout.Button("添加道具"))profile.cargo=profile.cargo.Append(Item.急救包).ToArray();
            if(GUILayout.Button("恢复本页默认值"))profile=new BossTestLoadout();
            bool changed=EditorGUI.EndChangeCheck();
            if(changed || Event.current.type==EventType.Used)
            {
                string json=JsonUtility.ToJson(profile);
                if(EditorPrefs.GetString(Key)!=json)EditorPrefs.SetString(Key,json);
            }
            bool fits=profile.Build(balance)!=null;
            if(!fits)EditorGUILayout.HelpBox("装备区或背包装不下，请减少数量。",MessageType.Warning);
            EditorGUILayout.EndScrollView();
            using(new EditorGUI.DisabledScope(!fits || EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode))
                if(GUILayout.Button("从记忆体出发    ·    "+Names[boss],GUILayout.Height(34)))GateDebugLaunch.TestBoss(boss,profile);
        }
    }
}
