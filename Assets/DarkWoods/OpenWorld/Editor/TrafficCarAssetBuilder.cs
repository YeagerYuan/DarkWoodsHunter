using System.IO;
using UnityEditor;
using UnityEngine;

namespace DarkWoods.EditorTools
{
    // 生成红/蓝汽车怪物默认配置（Resources/TrafficCarConfig.asset）并绑定潮汐 09 与现有物资预制体。
    public static class TrafficCarAssetBuilder
    {
        public const string ConfigPath = "Assets/DarkWoods/OpenWorld/Resources/TrafficCarConfig.asset";

        [MenuItem("工具/灰潮港/生成红蓝汽车怪物默认配置")]
        public static string BuildConfig()
        {
            EnsureFolder("Assets/DarkWoods/OpenWorld/Resources");
            var cfg = AssetDatabase.LoadAssetAtPath<TrafficCarConfig>(ConfigPath);
            if (!cfg)
            {
                cfg = ScriptableObject.CreateInstance<TrafficCarConfig>();
                AssetDatabase.CreateAsset(cfg, ConfigPath);
            }

            cfg.基础车预制体 = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/DarkWoods/Game/Prefabs/潮汐09.prefab");
            cfg.红色车数量 = 8;
            cfg.蓝色车数量 = 8;
            cfg.基础生命 = 120f;
            cfg.巡航速度 = 34f;
            cfg.逃窜速度 = 62f;
            cfg.逃窜持续秒 = 8f;
            cfg.补刷间隔秒 = 12f;

            cfg.急救包预制体 = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/DarkWoods/Game/Prefabs/PolarityMedkit.prefab");
            cfg.红枪预制体 = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/DarkWoods/Game/Prefabs/关卡物资/赤焰手枪.prefab");
            cfg.蓝枪预制体 = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/DarkWoods/Game/Prefabs/关卡物资/蓝弧手枪.prefab");
            cfg.沙漠之蝎红预制体 = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/DarkWoods/Game/Prefabs/关卡物资/沙漠之蝎（红）.prefab");
            cfg.沙漠之蝎蓝预制体 = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/DarkWoods/Game/Prefabs/关卡物资/沙漠之蝎（蓝）.prefab");
            cfg.壹之反转预制体 = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/DarkWoods/Game/Prefabs/关卡物资/壹之反转.prefab");
            cfg.零之顺转预制体 = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/DarkWoods/Game/Prefabs/关卡物资/零之顺转.prefab");

            EditorUtility.SetDirty(cfg);
            AssetDatabase.SaveAssets();
            string msg = $"[交通车怪物] 已生成配置：{ConfigPath}（红 {cfg.红色车数量} + 蓝 {cfg.蓝色车数量}，血量 {cfg.基础生命}，默认掉落表已就绪）";
            Debug.Log(msg);
            return msg;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
