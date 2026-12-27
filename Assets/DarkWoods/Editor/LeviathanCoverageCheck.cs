using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace DarkWoods.EditorTools
{
    public static class LeviathanCoverageCheck
    {
        static readonly Rect Deck = new(-15.8f, -26.6f, 31.6f, 60.7f);

        // 独立算法验算。密集横切矩形，求每行圆弦的区间并集，和游戏的网格掩码交叉验证。
        static double Measure(List<Vector3> points, float radius)
        {
            const int slices = 1214;
            var spans = new List<(double start, double end)>(points.Count);
            double total = 0;
            for (int i = 0; i < slices; i++)
            {
                double y = Deck.yMin + Deck.height * ((i + .5) / slices);
                spans.Clear();
                foreach (var p in points)
                {
                    double z = y - p.z;
                    if (Math.Abs(z) >= radius) continue;
                    double half = Math.Sqrt((double)radius * radius - z * z);
                    spans.Add((Math.Max(Deck.xMin, p.x - half), Math.Min(Deck.xMax, p.x + half)));
                }
                spans.Sort();
                double right = Deck.xMin;
                foreach (var span in spans)
                {
                    total += Math.Max(0, span.end - Math.Max(right, span.start));
                    right = Math.Max(right, span.end);
                }
            }
            return total * 100 / (Deck.width * slices);
        }

        public static void Run()
        {
            var state = Random.state;
            try
            {
                Random.InitState(122606);
                var layout = new Leviathan.WaterLayout();
                int cases = 0, peak = 0;
                double error = 0;
                void Check(bool result, string message)
                {
                    if (!result) throw new Exception("COVERAGE FAIL " + message);
                }
                var floor = new Rect(-15.8f, -42, 31.6f, 76.1f);
                var stern = new Rect(-15.6f, -34.7f - 8.1f, 31.2f, 16.2f);
                var open = Leviathan.WaterLayout.OpenDeck(floor, stern);
                Check(Math.Abs(open.yMin - Deck.yMin) < .001f && Math.Abs(open.yMax - Deck.yMax) < .001f &&
                    Math.Abs(open.width * open.height - 1918.12f) < .01f, "stern boundary");
                Check(Leviathan.WaterLayout.OpenDeck(floor, new Rect(-16, 34, 32, 3)).yMin == floor.yMin,
                    "bow mistaken for stern");
                void Sample(float percent, float requested, Vector3? first)
                {
                    var points = layout.Build(Deck, percent, requested, first);
                    float radius = layout.Radius;
                    double actual = Measure(points, radius);
                    double diff = Math.Abs(actual - Mathf.Clamp(percent, 0, 100));
                    string label = $"target={percent}% requested={requested} actual={actual:F3}% r={radius:F3} sites={points.Count}";
                    Check(diff <= .45 && (percent <= 0 || percent > 1 || diff <= .08) && points.Count <= 320, label);
                    Check((percent <= 0) == (points.Count == 0), label);
                    foreach (var p in points)
                        Check(p.x >= Deck.xMin && p.x <= Deck.xMax && p.z >= Deck.yMin && p.z <= Deck.yMax, "out of deck " + label);
                    if (percent > 0 && first.HasValue)
                    {
                        var p = first.Value;
                        Check(points[0].x == Mathf.Clamp(p.x, Deck.xMin, Deck.xMax) &&
                            points[0].z == Mathf.Clamp(p.z, Deck.yMin, Deck.yMax), "lost first mark " + label);
                    }
                    if (percent >= 100)
                    {
                        Check(actual > 99.99, label);
                        Check(points.Count * Math.PI * radius * radius > Deck.width * Deck.height * 1.25, "expected overlap " + label);
                    }
                    peak = Math.Max(peak, points.Count);
                    error = Math.Max(error, diff);
                    cases++;
                }
                foreach (float radius in new[] { .1f, 1.5f, 2.3f, 3.8f, 10f, 95f })
                foreach (float percent in new[] { -1, 0, .1f, 1, 7, 20, 26, 29, 50, 75, 95, 99, 100, 150 })
                {
                    Sample(percent, radius, null);
                    Sample(percent, radius, new Vector3(1, 1, -3));
                    Sample(percent, radius, new Vector3(-24, 2, -34.7f));
                }
                var a = layout.Build(Deck, 30, 2.3f, null)[0];
                var b = layout.Build(Deck, 30, 2.3f, null)[0];
                Check((a - b).sqrMagnitude > 0, "repeated placements");
                Debug.Log($"COVERAGE PASS {cases} layouts, max deviation {error:F3} percentage points, peak {peak} sites");
            }
            finally { Random.state = state; }
        }
    }
}
