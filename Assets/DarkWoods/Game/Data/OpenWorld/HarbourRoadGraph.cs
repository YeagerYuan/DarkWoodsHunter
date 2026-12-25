using System;
using System.Collections.Generic;
using UnityEngine;

namespace DarkWoods
{
    // 灰潮港道路网格与右行车道路径规划（9×9 正交主干道，间距 80 m，范围 -320..320）。
    public static class HarbourRoadGraph
    {
        public const int Lines = 9; // 0..8 对应 -320, -240, ..., 320
        public static float Offset(Vector3 node, Vector2Int dir, int lane=-1)
            => HarbourGrid.LaneCenter(dir.x == 0 ? node.x : node.z, dir.x != 0, lane);
        const float CornerRadius = 6.2f;

        static Vector3 NodePos(int ix, int iz) => new(HarbourGrid.Origin + ix * HarbourGrid.Cell, 0, HarbourGrid.Origin + iz * HarbourGrid.Cell);

        public static bool TryPickRoadPoint(Vector3 world, out Vector3 snapped)
        {
            snapped = HarbourGrid.NearestRoadPoint(world);
            if (!HarbourGrid.OnRoad(world, 1.2f)) return false;
            snapped.y = 0;
            return true;
        }

        struct Snap
        {
            public bool horizontal; // true: 沿 X 轴（z 固定在 line），false: 沿 Z 轴（x 固定在 line）
            public int line;        // 0..8
            public int segA, segB;  // 相邻路口索引
            public Vector3 point;
        }

        static Snap ProjectToRoad(Vector3 p, Vector3? heading = null)
        {
            float cx = Mathf.Clamp(p.x, HarbourGrid.Origin, HarbourGrid.Max);
            float cz = Mathf.Clamp(p.z, HarbourGrid.Origin, HarbourGrid.Max);
            int ix = Mathf.Clamp(Mathf.RoundToInt((cx - HarbourGrid.Origin) / HarbourGrid.Cell), 0, Lines - 1);
            int iz = Mathf.Clamp(Mathf.RoundToInt((cz - HarbourGrid.Origin) / HarbourGrid.Cell), 0, Lines - 1);
            float rx = HarbourGrid.Origin + ix * HarbourGrid.Cell;
            float rz = HarbourGrid.Origin + iz * HarbourGrid.Cell;
            bool inVert = Mathf.Abs(cx - rx) <= HarbourGrid.HalfWidth(rx, false) + .5f;
            bool inHoriz = Mathf.Abs(cz - rz) <= HarbourGrid.HalfWidth(rz, true) + .5f;
            bool horiz;
            if (inVert && inHoriz && heading.HasValue && (Mathf.Abs(heading.Value.x) + Mathf.Abs(heading.Value.z)) > .05f)
            {
                horiz = Mathf.Abs(heading.Value.x) >= Mathf.Abs(heading.Value.z);
            }
            else
            {
                var projected = HarbourGrid.NearestRoadPoint(p);
                horiz = Mathf.Abs(projected.z - rz) < .001f;
            }

            var s = new Snap { horizontal = horiz };
            if (horiz)
            {
                s.line = iz;
                s.point = new Vector3(cx, 0, rz);
                int a = Mathf.Clamp(Mathf.FloorToInt((cx - HarbourGrid.Origin) / HarbourGrid.Cell), 0, Lines - 2);
                s.segA = a * Lines + iz;
                s.segB = (a + 1) * Lines + iz;
            }
            else
            {
                s.line = ix;
                s.point = new Vector3(rx, 0, cz);
                int a = Mathf.Clamp(Mathf.FloorToInt((cz - HarbourGrid.Origin) / HarbourGrid.Cell), 0, Lines - 2);
                s.segA = ix * Lines + a;
                s.segB = ix * Lines + (a + 1);
            }
            return s;
        }

        // 计算从 start 到 end 的靠右车道平滑路点序列（世界坐标，y 保持路面附近）。
        public static List<Vector3> BuildRoute(Vector3 start, Vector3 forward, Vector3 end)
        {
            var sSnap = ProjectToRoad(start, forward);
            var eSnap = ProjectToRoad(end);

            var centerline = new List<Vector3>();
            bool sameSegment = sSnap.horizontal == eSnap.horizontal && sSnap.line == eSnap.line
                && ((sSnap.segA == eSnap.segA && sSnap.segB == eSnap.segB));

            if (sameSegment)
            {
                centerline.Add(sSnap.point);
                centerline.Add(eSnap.point);
            }
            else
            {
                // 节点 0..80 为 9×9 路口，81 为起点投影，82 为终点投影
                const int N = Lines * Lines;
                const int START = N;
                const int GOAL = N + 1;
                var pos = new Vector3[N + 2];
                for (int x = 0; x < Lines; x++)
                    for (int z = 0; z < Lines; z++)
                        pos[x * Lines + z] = NodePos(x, z);
                pos[START] = sSnap.point;
                pos[GOAL] = eSnap.point;

                var adj = new List<(int to, float cost)>[N + 2];
                for (int i = 0; i < N + 2; i++) adj[i] = new List<(int, float)>();
                void Link(int a, int b, float extra = 0)
                {
                    float d = Vector3.Distance(pos[a], pos[b]) + extra;
                    adj[a].Add((b, d));
                }
                for (int x = 0; x < Lines; x++)
                {
                    for (int z = 0; z < Lines; z++)
                    {
                        int u = x * Lines + z;
                        if (x + 1 < Lines) { int v = (x + 1) * Lines + z; Link(u, v); Link(v, u); }
                        if (z + 1 < Lines) { int v = x * Lines + (z + 1); Link(u, v); Link(v, u); }
                    }
                }
                // 起点连接到所在路段两端；给逆向掉头增加少许惩罚，优先顺着当前车头方向出发
                var fwd = new Vector3(forward.x, 0, forward.z);
                if (fwd.sqrMagnitude < .01f) fwd = Vector3.forward; else fwd.Normalize();
                foreach (int endNode in new[] { sSnap.segA, sSnap.segB })
                {
                    var dir = pos[endNode] - pos[START];
                    float penalty = dir.sqrMagnitude > 1f && Vector3.Dot(dir.normalized, fwd) < -.25f ? 32f : 0f;
                    Link(START, endNode, penalty);
                }
                // 终点所在路段两端连向终点
                Link(eSnap.segA, GOAL);
                Link(eSnap.segB, GOAL);
                // 同一条直路但跨多个路口时，A* 自然沿直线走

                var path = AStar(START, GOAL, pos, adj);
                if (path == null || path.Count < 2)
                {
                    centerline.Add(sSnap.point);
                    centerline.Add(eSnap.point);
                }
                else
                {
                    foreach (int id in path)
                    {
                        var p = pos[id];
                        if (centerline.Count == 0 || (centerline[centerline.Count - 1] - p).sqrMagnitude > .25f)
                            centerline.Add(p);
                    }
                }
            }

            // 合并共线中间点，再做靠右偏移与转弯圆角插值
            var simplified = SimplifyCollinear(centerline);
            var laned = ApplyRightLaneAndFillets(simplified);
            // 若起点不在当前路线最前段，补入起点附近过渡点避免急打方向
            if (laned.Count > 0)
            {
                var p0 = new Vector3(start.x, 0, start.z);
                if ((sSnap.point - p0).sqrMagnitude > .01f && (laned[0] - p0).sqrMagnitude > 4f)
                {
                    var dir0 = laned.Count > 1 ? (laned[1] - laned[0]).normalized : (laned[0] - p0).normalized;
                    if (Vector3.Dot(laned[0] - p0, dir0) > -2f)
                        laned.Insert(0, Vector3.Lerp(p0, laned[0], .55f));
                }
            }
            return laned;
        }

        static List<int> AStar(int start, int goal, Vector3[] pos, List<(int to, float cost)>[] adj)
        {
            int n = pos.Length;
            var g = new float[n];
            var f = new float[n];
            var prev = new int[n];
            var closed = new bool[n];
            var open = new List<int> { start };
            for (int i = 0; i < n; i++) { g[i] = float.MaxValue; f[i] = float.MaxValue; prev[i] = -1; }
            g[start] = 0;
            f[start] = Vector3.Distance(pos[start], pos[goal]);

            while (open.Count > 0)
            {
                int bestIdx = 0;
                for (int i = 1; i < open.Count; i++) if (f[open[i]] < f[open[bestIdx]]) bestIdx = i;
                int u = open[bestIdx];
                open.RemoveAt(bestIdx);
                if (u == goal) break;
                if (closed[u]) continue;
                closed[u] = true;

                foreach (var (v, cost) in adj[u])
                {
                    if (closed[v]) continue;
                    float ng = g[u] + cost;
                    if (ng < g[v])
                    {
                        g[v] = ng;
                        f[v] = ng + Vector3.Distance(pos[v], pos[goal]);
                        prev[v] = u;
                        if (!open.Contains(v)) open.Add(v);
                    }
                }
            }
            if (prev[goal] < 0) return null;
            var res = new List<int>();
            for (int cur = goal; cur >= 0; cur = prev[cur]) res.Add(cur);
            res.Reverse();
            return res;
        }

        static List<Vector3> SimplifyCollinear(List<Vector3> pts)
        {
            if (pts.Count <= 2) return pts;
            var res = new List<Vector3> { pts[0] };
            for (int i = 1; i < pts.Count - 1; i++)
            {
                var a = (pts[i] - res[res.Count - 1]).normalized;
                var b = (pts[i + 1] - pts[i]).normalized;
                if (Vector3.Dot(a, b) < .995f) res.Add(pts[i]);
            }
            res.Add(pts[pts.Count - 1]);
            return res;
        }

        static List<Vector3> ApplyRightLaneAndFillets(List<Vector3> pts)
        {
            var outPts = new List<Vector3>();
            if (pts.Count < 2) return outPts;

            // 先计算每一段的靠右偏移起点与终点
            int segs = pts.Count - 1;
            var segA = new Vector3[segs];
            var segB = new Vector3[segs];
            var segDir = new Vector3[segs];
            for (int i = 0; i < segs; i++)
            {
                var d = pts[i + 1] - pts[i]; d.y = 0;
                if (d.sqrMagnitude < .001f) d = Vector3.forward; else d.Normalize();
                float axis = Mathf.Abs(d.x) > .5f ? pts[i].z : pts[i].x;
                var right = new Vector3(d.z, 0, -d.x) * HarbourGrid.LaneCenter(axis, Mathf.Abs(d.x) > .5f);
                segDir[i] = d;
                segA[i] = pts[i] + right;
                segB[i] = pts[i + 1] + right;
            }

            void AddSampled(Vector3 a, Vector3 b)
            {
                float len = Vector3.Distance(a, b);
                int steps = Mathf.Max(1, Mathf.CeilToInt(len / 8f));
                for (int s = 0; s <= steps; s++)
                {
                    var p = Vector3.Lerp(a, b, s / (float)steps);
                    if (outPts.Count == 0 || (outPts[outPts.Count - 1] - p).sqrMagnitude > .5f)
                        outPts.Add(p);
                }
            }

            Vector3 curStart = segA[0];
            for (int i = 0; i < segs; i++)
            {
                if (i == segs - 1)
                {
                    if (Vector3.Dot(segB[i] - curStart, segDir[i]) > .25f)
                        AddSampled(curStart, segB[i]);
                    break;
                }
                // 计算当前段右行线与下一段右行线的交点（转角控制点），用有向投影防止十车道右转倒刺
                Vector3 corner = Intersect2D(segA[i], segDir[i], segA[i + 1], segDir[i + 1], pts[i + 1]);
                float len1 = Vector3.Dot(corner - curStart, segDir[i]);
                float len2 = Vector3.Dot(segB[i + 1] - corner, segDir[i + 1]);
                if (len1 <= .25f || len2 <= .25f)
                {
                    Vector3 safeCorner = len1 > .25f ? corner : curStart;
                    if (len1 > .25f) AddSampled(curStart, safeCorner);
                    float forwardOnNext = Mathf.Max(0f, Vector3.Dot(safeCorner - segA[i + 1], segDir[i + 1]));
                    float nextSegLen = Mathf.Max(0f, Vector3.Dot(segB[i + 1] - segA[i + 1], segDir[i + 1]));
                    float mergeLead = Mathf.Min(Mathf.Max(6f, Mathf.Abs(len1) * 1.2f), Mathf.Max(0f, nextSegLen - forwardOnNext));
                    Vector3 nextAnchor = segA[i + 1] + segDir[i + 1] * (forwardOnNext + mergeLead);
                    if ((nextAnchor - safeCorner).sqrMagnitude > .25f) AddSampled(safeCorner, nextAnchor);
                    curStart = nextAnchor;
                    continue;
                }
                bool avenue = HarbourGrid.IsAvenue(pts[i+1].x) || HarbourGrid.IsAvenue(pts[i+1].z);
                float r = Mathf.Min(avenue ? 8.4f : CornerRadius, len1 * .42f, len2 * .42f);
                if (r < 1.2f)
                {
                    AddSampled(curStart, corner);
                    curStart = corner;
                    continue;
                }
                Vector3 pIn = corner - segDir[i] * r;
                Vector3 pOut = corner + segDir[i + 1] * r;
                AddSampled(curStart, pIn);
                // 二次贝塞尔平滑过弯（5 段）
                for (int k = 1; k <= 5; k++)
                {
                    float t = k / 5f;
                    float omt = 1 - t;
                    var q = omt * omt * pIn + 2 * omt * t * corner + t * t * pOut;
                    if (outPts.Count == 0 || (outPts[outPts.Count - 1] - q).sqrMagnitude > .3f)
                        outPts.Add(q);
                }
                curStart = pOut;
            }
            return outPts;
        }

        static Vector3 Intersect2D(Vector3 p1, Vector3 d1, Vector3 p2, Vector3 d2, Vector3 fallback)
        {
            float det = d1.x * d2.z - d1.z * d2.x;
            if (Mathf.Abs(det) < .05f) return fallback;
            float dx = p2.x - p1.x, dz = p2.z - p1.z;
            float t = (dx * d2.z - dz * d2.x) / det;
            var hit = p1 + d1 * t;
            if ((hit - fallback).sqrMagnitude > 576f) return fallback;
            hit.y = 0;
            return hit;
        }
    }
}
