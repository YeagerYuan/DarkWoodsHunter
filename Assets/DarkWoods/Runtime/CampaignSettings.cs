using UnityEngine;

namespace DarkWoods
{
    [CreateAssetMenu(menuName = "黑暗森林/剧情难度与入港插画")]
    public sealed class CampaignSettings : ScriptableObject
    {
        [Header("新游戏 · 生命上限（已有存档沿用开始时的数值）")]
        [Min(1)] public int 大师模式 = 200;
        [Min(1)] public int 普通模式 = 500;
        [Min(1)] public int 剧情模式 = 2000;

        [Header("修普诺斯港 · 加载界面")]
        [Tooltip("建议使用不含文字和进度条的横版插画，留空使用港区取景。")]
        public Texture2D 入港插画;

        internal enum Difficulty { 旧存档, 大师模式, 普通模式, 剧情模式 }

        internal static int Health(Difficulty mode)
        {
            var settings = Resources.Load<CampaignSettings>(nameof(CampaignSettings));
            return Mathf.Max(1, mode switch
            {
                Difficulty.大师模式 => settings ? settings.大师模式 : 200,
                Difficulty.普通模式 => settings ? settings.普通模式 : 500,
                Difficulty.剧情模式 => settings ? settings.剧情模式 : 2000,
                _ => throw new System.ArgumentOutOfRangeException(nameof(mode))
            });
        }
    }
}
