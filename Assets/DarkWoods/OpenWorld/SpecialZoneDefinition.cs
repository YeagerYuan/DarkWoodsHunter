using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace DarkWoods
{
    // 特殊区域：大世界里的一栋入口建筑，绑定一个原有战斗关卡。
    [CreateAssetMenu(fileName = "特殊区域", menuName = "DarkWoods/特殊区域定义")]
    public sealed class SpecialZoneDefinition : ScriptableObject
    {
        public string 名称 = "叹息之柱";
        [Tooltip("战斗关卡场景路径，例如 Assets/DarkWoods/Game/Scenes/Boss_PillarOfLament.unity")]
        public string 战斗关卡场景;
        public GameObject 外观预制体;
        public string 过场标题 = "叹息之柱";
        public string 过场副标题 = "PILLAR OF LAMENT";
        public string 任务标题 = "首领 · 叹息之柱";
        [TextArea(2, 5)] public string 任务描述 = "进入入口后切入首领战。击败首领后返回灰潮港。";
        [Range(3, 12)] public float 过场时长 = 6;
        public string Id => "特殊区域/" + name;
    }
}
