using System.Collections.Generic;
using UnityEngine;

namespace DarkWoods
{
    public sealed partial class Leviathan
    {
        readonly WaterLayout waterLayout = new();
        float WaterRadius => waterLayout.Radius;
        BoxCollider waterDeck, waterStern;

        Rect WaterFootprint(BoxCollider box)
        {
            Vector3 half = box.size * .5f;
            Vector3 Corner(Vector3 offset) =>
                transform.InverseTransformPoint(box.transform.TransformPoint(box.center + offset));
            Vector3 a = Corner(-half), b = Corner(half);
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.z, b.z), Mathf.Max(a.x, b.x), Mathf.Max(a.z, b.z));
        }

        Rect WaterBounds()
        {
            if (!waterDeck)
            {
                foreach (var hit in Physics.RaycastAll(transform.position + Vector3.up * 7, Vector3.down, 8,
                             ~0, QueryTriggerInteraction.Ignore))
                {
                    if (hit.collider is not BoxCollider box || box.name != "主甲板") continue;
                    waterDeck = box;
                    waterStern = null;
                    var hull = box.transform.parent;
                    if (!hull) break;
                    Rect deck = WaterFootprint(box);
                    foreach (var wall in hull.GetComponentsInChildren<BoxCollider>())
                    {
                        if (wall.name != "楼体碰撞" || !wall.enabled) continue;
                        if (WaterLayout.OpenDeck(deck, WaterFootprint(wall)).yMin <= deck.yMin) continue;
                        waterStern = wall;
                        break;
                    }
                    break;
                }
            }
            // 未取得碰撞体时使用 P2 露天甲板的本地坐标。
            if (!waterDeck) return new Rect(-15.8f, -26.6f, 31.6f, 60.7f);
            Rect floor = WaterFootprint(waterDeck);
            return waterStern && waterStern.enabled && waterStern.gameObject.activeInHierarchy
                ? WaterLayout.OpenDeck(floor, WaterFootprint(waterStern)) : floor;
        }

        List<Vector3> WaterSites(float percent)
        {
            Vector3? first = C.首圈锁定玩家 && Player ? transform.InverseTransformPoint(Player.transform.position) : null;
            return waterLayout.Build(WaterBounds(), percent, C.水柱半径, first);
        }

        // 俯视投影。预警和伤害都读取本轮实际半径，计算过程不改动配置资产。
        public sealed class WaterLayout
        {
            // 船尾楼体两边各余 0.2 米，玩家不能通行。船首有同名碰撞体，不能按名字取第一个。
            public static Rect OpenDeck(Rect deck, Rect wall)
            {
                if (wall.yMin > deck.yMin || wall.yMax <= deck.yMin || wall.yMax >= deck.yMax ||
                    wall.xMin > deck.xMin + .5f || wall.xMax < deck.xMax - .5f) return deck;
                return Rect.MinMaxRect(deck.xMin, wall.yMax, deck.xMax, deck.yMax);
            }

            // P2 每格约 10 厘米。只扫描圆内的行段，剪掉越界范围，已标记的格子不再计入。
            const int Columns = 320, Rows = 608, Cells = Columns * Rows;
            readonly bool[] mask = new bool[Cells];
            readonly List<Vector3> points = new(256);
            readonly Dictionary<int, int> shuffled = new(256);
            float x0, z0, dx, dz;
            public float Radius { get; private set; }

            int Mark(Vector3 point, float radius)
            {
                int gain = 0;
                int near = Mathf.Max(0, Mathf.CeilToInt((point.z - radius - z0) / dz));
                int far = Mathf.Min(Rows - 1, Mathf.FloorToInt((point.z + radius - z0) / dz));
                for (int row = near; row <= far; row++)
                {
                    float z = z0 + row * dz - point.z;
                    float span = Mathf.Sqrt(Mathf.Max(0, radius * radius - z * z));
                    int first = Mathf.Max(0, Mathf.CeilToInt((point.x - span - x0) / dx));
                    int last = Mathf.Min(Columns - 1, Mathf.FloorToInt((point.x + span - x0) / dx));
                    int start = row * Columns;
                    for (int i = start + first, end = start + last; i <= end; i++)
                    {
                        if (mask[i]) continue;
                        mask[i] = true;
                        gain++;
                    }
                }
                return gain;
            }

            // 只为实际抽到的格子存交换记录，极小半径下也无需生成整张候选表。
            int Draw(int remaining)
            {
                int pick = Random.Range(0, remaining);
                int result = shuffled.TryGetValue(pick, out int v) ? v : pick;
                shuffled[pick] = shuffled.TryGetValue(remaining - 1, out v) ? v : remaining - 1;
                return result;
            }

            // 返回的列表由下一波复用。first 是相对于甲板原点的玩家坐标。
            public List<Vector3> Build(Rect deck, float percent, float requestedRadius, Vector3? first)
            {
                points.Clear();
                shuffled.Clear();
                Radius = 0;
                if (!(percent > 0) || deck.width <= 0 || deck.height <= 0) return points;
                float fraction = Mathf.Min(1, percent / 100f);
                int goal = Mathf.Max(1, Mathf.RoundToInt(fraction * Cells));
                float tolerance = Mathf.Min(Cells * .0035f, goal * .06f);
                dx = deck.width / Columns;
                dz = deck.height / Rows;
                x0 = deck.xMin + dx * .5f;
                z0 = deck.yMin + dz * .5f;
                System.Array.Clear(mask, 0, Cells);

                // 若半径很小，高覆盖会生成数万条独立水流。按目标面积扩径，
                // 令目标可由约 230 个半径为半对角线的方格覆盖，再按船宽与船长分格。
                float minimum = Mathf.Sqrt(deck.width * deck.height * fraction / (2 * 230));
                Radius = Mathf.Clamp(requestedRadius, Mathf.Max(.1f, minimum), deck.size.magnitude);
                int covered = 0;
                if (first.HasValue)
                {
                    Vector3 p = first.Value;
                    p.x = Mathf.Clamp(p.x, deck.xMin, deck.xMax);
                    p.z = Mathf.Clamp(p.z, deck.yMin, deck.yMax);
                    p.y = 0;
                    points.Add(p);
                    covered = Mark(p, Radius);
                }

                // 高覆盖时限制抖动，让每个圆能盖住自己的格子四角。低覆盖时放宽抖动，
                // 打散行列感。无放回抽取，即使最后只剩极小空隙也不会无限重试。
                float side = Radius * Mathf.Sqrt(2);
                int nx = Mathf.Max(1, Mathf.CeilToInt(deck.width / side));
                int nz = Mathf.Max(1, Mathf.CeilToInt(deck.height / side));
                float width = deck.width / nx, length = deck.height / nz;
                float Jitter(float size) => Mathf.Min(.45f * size,
                    Mathf.Max(0, Mathf.Max(.5f * (side - size), (.4f - .5f * fraction) * size)));
                float jx = Jitter(width), jz = Jitter(length);
                for (int n = nx * nz; n > 0 && covered < goal; n--)
                {
                    int id = Draw(n);
                    var p = new Vector3(deck.xMin + (id % nx + .5f) * width + Random.Range(-jx, jx), 0,
                        deck.yMin + (id / nx + .5f) * length + Random.Range(-jz, jz));
                    int gain = Mark(p, Radius);
                    if (gain == 0) continue;
                    int excess = covered + gain - goal;
                    if (goal - covered <= tolerance && excess > goal - covered) break;
                    points.Add(p);
                    covered += gain;
                }

                // 小目标或大半径时，一根水柱就可能大幅超标。固定落点，二分搜索统一半径；
                // 常规半径按最接近的整圈数取舍，绝对偏差目标在 0.35 个百分点内。
                if (covered - goal > tolerance)
                {
                    float low = 0, high = Radius;
                    for (int i = 0; i < 12; i++)
                    {
                        float r = (low + high) * .5f;
                        System.Array.Clear(mask, 0, Cells);
                        int area = 0;
                        foreach (var p in points) area += Mark(p, r);
                        if (area < goal) low = r;
                        else high = r;
                    }
                    Radius = high;
                }
                return points;
            }
        }
    }
}
