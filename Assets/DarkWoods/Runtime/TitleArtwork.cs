using UnityEngine;

namespace DarkWoods
{
    [CreateAssetMenu(menuName="极性/开始界面")]
    public sealed class TitleArtwork : ScriptableObject
    {
        public string 中文标题="黑暗森林猎手";
        public string 英文标题="DARK WOODS HUNTER";
        [Tooltip("留空使用正式修普诺斯港的渲染取景。")]
        public Texture2D 港区取景;
        [Range(.35f,1.5f)] public float 步速=.82f;
        [Range(.5f,1.5f)] public float 飞行幅度=1;
    }
}
