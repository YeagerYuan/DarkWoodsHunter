using System;
using System.Collections.Generic;
using UnityEngine;

namespace DarkWoods
{
    // 底座和下出舱口保持原朝向，眼罩、镜头和命中点共用同一个转台。
    [DisallowMultipleComponent, AddComponentMenu("黑暗森林/加工型动力机")]
    public sealed class PowerMillRig : MonoBehaviour
    {
        [Serializable]
        public sealed class Optic
        {
            public MeshRenderer 镜头;
            public Transform 正向滑盖, 反向滑盖;
            [NonSerialized] public MeshCollider hit;
            [NonSerialized] public Light light;
            [NonSerialized] public Material[] slots;
        }

        public Transform 转台, 下舱门;
        public MeshRenderer 预警带;
        public Optic[] 镜组;
        public Mesh 镜面碰撞网格;
        static readonly int Glow = Shader.PropertyToID("_Glow");
        static readonly int Tint = Shader.PropertyToID("_BaseColor");
        static readonly int Scale = Shader.PropertyToID("_Scale");
        static readonly int OpticMode = Shader.PropertyToID("_Optic");
        MaterialPropertyBlock block;
        readonly MeshRenderer[] arrows = new MeshRenderer[5];
        Transform vent;
        Vector3 hatchRest;
        float hatch, aperture, ventTime, turnProgress;
        bool warning, exposed;

        internal void Bind(Vector3[] points, List<GameObject> targets)
        {
            // P15 使用米制三向贴图。只调整这台小炉的纹理密度，不修改巴贝奇的材质。
            block = new MaterialPropertyBlock();
            block.SetFloat(Scale, 1.15f);
            foreach (var part in GetComponentsInChildren<MeshRenderer>(true))
            {
                if (part == 预警带) continue;
                // 小型炉体低于 P15 高处受光区域，留出钢板、铜件和暗槽的明度差。
                var materials = part.sharedMaterials;
                for (int slot = 0; slot < materials.Length; ++slot)
                {
                    var ambient = materials[slot].name switch
                    {
                        "Alloy" => new Vector4(.044f, .05f, .054f, 0),
                        "Concrete" => new Vector4(.055f, .049f, .039f, 0),
                        "Steel" => new Vector4(.022f, .028f, .035f, 0),
                        "Rust" => new Vector4(.036f, .017f, .008f, 0),
                        _ => new Vector4(.006f, .008f, .01f, 0)
                    };
                    block.SetVector(Glow, ambient);
                    part.SetPropertyBlock(block, slot);
                }
            }
            for (int i = 0; i < 镜组.Length; i++)
            {
                var lens = 镜组[i];
                var core = new GameObject("核心 " + (i + 1));
                core.transform.SetParent(转台, false);
                core.transform.localPosition = points != null && i < points.Length
                    ? points[i] : lens.镜头.localBounds.center;
                // 单位圆柱横置成与镜片相同直径和厚度的圆盘，防止从侧面命中镜片前方的空气。
                var size = lens.镜头.localBounds.size;
                core.transform.localRotation = Quaternion.Euler(90, 0, 0);
                core.transform.localScale = new Vector3(size.x, size.z, size.y);
                lens.hit = core.AddComponent<MeshCollider>();
                lens.hit.convex = true;
                lens.hit.sharedMesh = 镜面碰撞网格;
                lens.light = CombatVfx.Lamp(转台, Color.white, 1.18f, .52f);
                lens.light.transform.localPosition = core.transform.localPosition + Vector3.forward * (i == 0 ? .23f : -.23f);
                lens.slots = lens.镜头.sharedMaterials;
                targets.Add(core);
            }
            SetEyes(-1, Color.black);

            hatchRest = 下舱门.localPosition;
            预警带.enabled = false;
            for (int i = 0; i < arrows.Length; ++i)
            {
                arrows[i] = DeckPaint.Stamp(transform, DeckPaint.Pattern.Chevron,
                    new Vector3(0, .014f, .91f + i * .19f), .26f, .13f, Color.white, 0, i);
                arrows[i].enabled = false;
            }
            vent = new GameObject("下舱排气").transform;
            vent.SetParent(transform, false);
            vent.localPosition = new Vector3(0, .17f, .82f);
            CombatVfx.Exhaust(vent);
            vent.gameObject.SetActive(false);
        }

        internal void Warn(bool on, Color color)
        {
            warning = on;
            预警带.enabled = on;
            if (on)
            {
                block.Clear();
                block.SetVector(Glow, color.linear * 4f);
                block.SetColor(Tint, color);
                预警带.SetPropertyBlock(block);
                vent.gameObject.SetActive(true);
                for (int i = 0; i < arrows.Length; i++)
                {
                    DeckPaint.Set(arrows[i], DeckPaint.Pattern.Chevron, color, i);
                    arrows[i].enabled = true;
                }
            }
            else ventTime = .55f;
        }

        internal void Tick(float dt)
        {
            if (!warning && ventTime > 0)
            {
                ventTime -= dt;
                if (ventTime <= 0)
                {
                    vent.gameObject.SetActive(false);
                    foreach (var arrow in arrows) arrow.enabled = false;
                }
            }
            float next = Mathf.MoveTowards(hatch, warning || ventTime > 0 ? 1 : 0, dt * 5);
            if (hatch != next)
            {
                hatch = next;
                下舱门.localPosition = hatchRest + Vector3.up * (.24f * Mathf.SmoothStep(0, 1, hatch));
            }
            if (!exposed && aperture > 0) Slide(Mathf.Max(0, aperture - dt * 4));
        }

        internal void Aim(Vector3 target, int real, float t)
        {
            Vector3 heading = transform.InverseTransformPoint(target);
            heading.y = 0;
            if (heading.sqrMagnitude > .0001f)
            {
                var end = Quaternion.LookRotation(real == 0 ? heading : -heading);
                // 每帧从当前位置向目标转动，玩家跨过正后方时不会反向跳转。
                float progress = Mathf.SmoothStep(0, 1, t);
                float step = Mathf.InverseLerp(turnProgress, 1, progress);
                转台.localRotation = t >= 1 ? end : Quaternion.Slerp(转台.localRotation, end, step);
                turnProgress = progress;
            }
            exposed = true;
            Slide(Mathf.InverseLerp(.62f, 1f, t));
        }

        void Slide(float t)
        {
            aperture = t;
            float angle = Mathf.SmoothStep(0, 36, t);
            foreach (var lens in 镜组)
            {
                lens.正向滑盖.localRotation = Quaternion.Euler(0, angle, 0);
                lens.反向滑盖.localRotation = Quaternion.Euler(0, -angle, 0);
            }
        }

        // 镜组开启后才允许命中。假眼也有独立判定，不能穿过假眼打到后方真眼。
        internal void SetEyes(int real, Color color)
        {
            exposed = real >= 0;
            turnProgress = 0;
            for (int i = 0; i < 镜组.Length; i++)
            {
                var lens = 镜组[i];
                lens.hit.enabled = exposed;
                lens.light.enabled = i == real;
                lens.light.color = color;
                Color tint = i == real ? color.linear : exposed ? new Color(.11f, .19f, .025f) : Color.black;
                for (int slot = 0; slot < lens.slots.Length; slot++)
                {
                    string part = lens.slots[slot].name;
                    // 保留暗玻璃、辐射叶片和白热瞳孔的层次。
                    Color emitted = i != real ? tint * .34f :
                        part == "Alloy" ? tint * 3.4f + new Color(1.75f, 1.58f, 1.45f) :
                        part == "Iris" ? tint * 1.85f + new Color(.105f, .09f, .074f) : tint * .095f;
                    block.Clear();
                    block.SetFloat(OpticMode, 0);
                    block.SetFloat(Scale, 1.15f);
                    block.SetColor(Tint, tint * .48f);
                    block.SetVector(Glow, emitted);
                    lens.镜头.SetPropertyBlock(block, slot);
                }
            }
        }
    }
}
