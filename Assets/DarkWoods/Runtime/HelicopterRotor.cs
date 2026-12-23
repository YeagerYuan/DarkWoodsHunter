using UnityEngine;

namespace DarkWoods
{
    [AddComponentMenu("DarkWoods/直升机旋翼控制")]
    public class HelicopterRotor : MonoBehaviour
    {
        [Header("旋翼节点")]
        public Transform 主旋翼;
        public Transform 尾桨;

        [Header("H01 双侧滑门")]
        public Transform 左舱门, 右舱门;
        [Min(0)] public float 关门行程 = 1.571f;
        [Min(.1f)] public float 关门时间 = .92f;
        Vector3 leftOpen, rightOpen;
        float closing;
        bool leave;

        void Awake()
        {
            if (左舱门) leftOpen = 左舱门.localPosition;
            if (右舱门) rightOpen = 右舱门.localPosition;
        }

        public void 乘员就位(bool value) => leave = value;
        public float 舱门闭合度 => closing;

        [Header("运转参数")]
        [Tooltip("勾选后进入运行模式时旋翼自动旋转。停机展示时可取消勾选。")]
        public bool 启动旋翼 = false;
        [Min(0f)] public float 主旋翼转速 = 680f;
        [Min(0f)] public float 尾桨转速 = 1400f;
        [Min(0.1f)] public float 加减速时间 = 1.8f;

        [Header("防撞闪烁灯")]
        public Renderer 顶部防撞灯;
        public float 闪烁频率 = 2.2f;

        float currentFactor;
        MaterialPropertyBlock beaconBlock;

        public void 启动() => 启动旋翼 = true;
        public void 停止() => 启动旋翼 = false;

        void Update()
        {
            if (左舱门 && 右舱门)
            {
                closing = Mathf.MoveTowards(closing, leave ? 1 : 0, Time.deltaTime / Mathf.Max(.1f, 关门时间));
                var slide = Vector3.forward * Mathf.SmoothStep(0, 关门行程, closing);
                左舱门.localPosition = leftOpen + slide;
                右舱门.localPosition = rightOpen + slide;
            }
            float target = 启动旋翼 ? 1f : 0f;
            currentFactor = Mathf.MoveTowards(currentFactor, target, Time.deltaTime / Mathf.Max(0.1f, 加减速时间));

            if (currentFactor > 0.001f)
            {
                if (主旋翼) 主旋翼.Rotate(0f, 主旋翼转速 * currentFactor * Time.deltaTime, 0f, Space.Self);
                if (尾桨) 尾桨.Rotate(尾桨转速 * currentFactor * Time.deltaTime, 0f, 0f, Space.Self);
            }

            if (顶部防撞灯)
            {
                beaconBlock ??= new MaterialPropertyBlock();
                顶部防撞灯.GetPropertyBlock(beaconBlock);
                float pulse = Mathf.Sin(Time.time * 闪烁频率 * Mathf.PI * 2f) > 0.55f ? 3.5f : 0.25f;
                Color c = new Color(1f, 0.12f, 0.05f);
                beaconBlock.SetColor("_BaseColor", c);
                beaconBlock.SetColor("_EmissionColor", c * pulse);
                顶部防撞灯.SetPropertyBlock(beaconBlock);
            }
        }
    }
}
