using System;
using UnityEngine;

namespace DarkWoods
{
    // Stored on the standalone arena only after the first edit. Geometry stays in the scene.
    [DefaultExecutionOrder(-90), DisallowMultipleComponent, RequireComponent(typeof(Arena)), AddComponentMenu("")]
    public sealed class P15Layout : MonoBehaviour
    {
        public const string ScenePath="Assets/DarkWoods/Game/Scenes/Boss_PillarOfLament.unity";
        public const float OriginalRadius=13.59f;
        public const int MaxCovers=16;

        [Serializable]
        public struct Dimensions
        {
            public float diameter, height, coverRadius, spawnRadius, ringRadius;
            public int count;
            public Vector3 coverSize;
            public float Radius=>diameter*.5f;
            public static Dimensions Original=>new Dimensions
            {
                diameter=OriginalRadius*2, height=6, count=4,
                coverSize=new Vector3(2.55f,3.16f,1.4f),
                coverRadius=9.56f, spawnRadius=10.4f, ringRadius=11.82f
            };
        }

        [HideInInspector] public Dimensions dimensions=Dimensions.Original;

        [Tooltip("第四阶段碎石和钢筋的落点。编辑子物体的位置、朝向和尺寸，实机保留原碰撞面。")]
        public Transform 四阶段飞天障碍物;

        void Awake()=>HidePlatforms();

        internal void HidePlatforms()
        {
            if(四阶段飞天障碍物)四阶段飞天障碍物.gameObject.SetActive(false);
        }

#if UNITY_EDITOR
        [Serializable]
        public struct Cover
        {
            public Transform body, cap, stripe;
        }
        // Keep the original instances and their overrides when reducing the count, including to zero.
        [HideInInspector] public Cover[] covers=Array.Empty<Cover>();
#endif
    }
}
