using System;
using System.Collections.Generic;
using UnityEngine;

namespace DarkWoods
{
    [Serializable]
    public sealed class LootDropRule
    {
        public Item 物品 = Item.红弹;
        [Min(1)] public int 最小数量 = 30;
        [Min(1)] public int 最大数量 = 30;
        [Range(0f, 1f)] public float 掉落概率 = 1f;
        [Tooltip("可选：留空则自动按物品类型匹配内置物资预制体或补给箱")]
        public GameObject 自定义预制体;
    }

    // 灰潮港红/蓝汽车怪物全局配置：可在 Inspector 中自由增删掉落物品、数量、概率与车流密度。
    [CreateAssetMenu(fileName = "TrafficCarConfig", menuName = "DarkWoods/交通车怪物配置")]
    public sealed class TrafficCarConfig : ScriptableObject
    {
        [Header("基础外观与数量")]
        public GameObject 基础车预制体;
        [Range(0, 24)] public int 红色车数量 = 8;
        [Range(0, 24)] public int 蓝色车数量 = 8;

        [Header("战斗与驾驶参数")]
        [Min(20)] public float 基础生命 = 120f;
        [Range(15, 65)] public float 巡航速度 = 34f;
        [Range(30, 95)] public float 逃窜速度 = 62f;
        [Range(2, 20)] public float 逃窜持续秒 = 8f;
        [Range(3, 60)] public float 补刷间隔秒 = 12f;

        [Header("红色汽车怪物 · 打爆掉落配置")]
        public List<LootDropRule> 红色掉落表 = new()
        {
            new LootDropRule { 物品 = Item.红弹, 最小数量 = 30, 最大数量 = 30, 掉落概率 = 1f },
            new LootDropRule { 物品 = Item.急救包, 最小数量 = 1, 最大数量 = 1, 掉落概率 = .55f },
            new LootDropRule { 物品 = Item.沙漠之蝎红, 最小数量 = 1, 最大数量 = 1, 掉落概率 = .12f },
            new LootDropRule { 物品 = Item.壹之反转, 最小数量 = 1, 最大数量 = 1, 掉落概率 = .08f }
        };

        [Header("蓝色汽车怪物 · 打爆掉落配置")]
        public List<LootDropRule> 蓝色掉落表 = new()
        {
            new LootDropRule { 物品 = Item.蓝弹, 最小数量 = 30, 最大数量 = 30, 掉落概率 = 1f },
            new LootDropRule { 物品 = Item.急救包, 最小数量 = 1, 最大数量 = 1, 掉落概率 = .55f },
            new LootDropRule { 物品 = Item.沙漠之蝎蓝, 最小数量 = 1, 最大数量 = 1, 掉落概率 = .12f },
            new LootDropRule { 物品 = Item.零之顺转, 最小数量 = 1, 最大数量 = 1, 掉落概率 = .08f }
        };

        [Header("内置物资预制体映射（供掉落生成）")]
        public GameObject 急救包预制体;
        public GameObject 红枪预制体;
        public GameObject 蓝枪预制体;
        public GameObject 沙漠之蝎红预制体;
        public GameObject 沙漠之蝎蓝预制体;
        public GameObject 壹之反转预制体;
        public GameObject 零之顺转预制体;

        public GameObject PrefabFor(Item kind) => kind switch
        {
            Item.急救包 => 急救包预制体,
            Item.红枪 => 红枪预制体,
            Item.蓝枪 => 蓝枪预制体,
            Item.沙漠之蝎红 => 沙漠之蝎红预制体,
            Item.沙漠之蝎蓝 => 沙漠之蝎蓝预制体,
            Item.壹之反转 => 壹之反转预制体,
            Item.零之顺转 => 零之顺转预制体,
            _ => null
        };
    }
}
