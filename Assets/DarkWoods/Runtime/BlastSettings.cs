using UnityEngine;

namespace DarkWoods
{
    public sealed class BlastSettings : ScriptableObject
    {
        public enum Style { 破片短爆, 重装殉爆, 熔芯喷发, 电弧闪爆, 钢壳崩解, 深海脉冲, 燃气爆燃, 余烬翻卷, 等离子火球, 反应堆过载 }
        public Style 普通怪 = Style.破片短爆;
        public Style 孵化仓 = Style.深海脉冲;
        [Range(0, 1)] public float 音量 = .67f;
        [Range(.5f, 1.8f)] public float 尺寸 = 1;
        [HideInInspector] public AudioClip[] sounds;
        [HideInInspector] public Texture2D[] sheets;
        [HideInInspector] public Shader shader;

        public static BlastSettings Load() => Resources.Load<BlastSettings>("DeathBlast");
    }
}
