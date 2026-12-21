using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace DarkWoods.EditorTools
{
    // 一次性迁移：把灰潮港按 72 m 格子打包的合并网格，按 80 m 道路网格重新拆到 64 个街区子场景。
    // 直接读取场景里当前使用的显示网格与碰撞网格（保留历次离线美术处理），按三角形连通块拆分，
    // 再参考 Blender 母版的物体包围盒把连通块归并为单栋建筑；街区杂物再细拆成单件。
    public static class HarbourRegionSplitter
    {
        public const string ScenePath = "Assets/DarkWoods/Game/Scenes/灰潮港.unity";
        public const string RegionDir = "Assets/DarkWoods/Game/Scenes/灰潮港/街区";
        public const string MeshDir = "Assets/DarkWoods/Breakwater/Regions";
        public const string CatalogPath = "Assets/DarkWoods/OpenWorld/灰潮港区域目录.asset";
        const string FootprintPath = "Assets/DarkWoods/OpenWorld/Editor/BlenderFootprints.json";
        const string SaltMaterial = "盐蚀混凝土与烤漆";
        static readonly HashSet<string> KeepZones = new() { "11" };
        static readonly string[] ClutterNames = { "街区杂物", "杂物", "外围附属设施", "路牌与排水口", "Scene_Street_Props", "Scene_Structural_Details", "印字" };

        public static string RegionScenePath(int col, int row) => $"{RegionDir}/街区_{HarbourGrid.Key(col, row)}.unity";

        [Serializable] class Fp { public string name, col, zone; public float[] min, max; [NonSerialized] public Bounds box; }
        [Serializable] class FpFile { public Fp[] items; }

        sealed class Level
        {
            public Vector3[] pos, nrm; public Color32[] col; public Vector2[] uv; public int[] tri;
            public MeshRenderer src; public StaticEditorFlags flags;
        }

        sealed class Island { public readonly List<int> tris = new(); public Bounds box; }

        sealed class Piece
        {
            public string name, zone; public bool clutter;
            public HarbourBreakable.Kind? kind;
            public Bounds box;
            public readonly List<int>[] tris = { new(), new(), new() };
            public readonly List<int> hull = new();
            public int region = -1;
            public Level[] levels; public Level hullLevel;
            public Transform zoneRoot;
            public Vector3 pivot;
            public string key;
        }

        sealed class Report
        {
            public int rows, pieces, basePieces, breakables, movedProps;
            public readonly int[] perRegion = new int[64];
            public readonly Dictionary<int, string> blocked = new();
        }

        [MenuItem("工具/灰潮港/区域拆分/预览拆分结果（不修改场景）")]
        static void Preview() => Run(false);

        [MenuItem("工具/灰潮港/区域拆分/执行街区拆分（一次性迁移）")]
        static void Apply()
        {
            if (!EditorUtility.DisplayDialog("街区拆分", "将把灰潮港的合并网格拆成 64 个街区子场景，并改写主场景。\n开始前会把磁盘上的灰潮港场景复制到 美术素材/灰潮港区域拆分前备份。\n继续吗？", "开始拆分", "取消")) return;
            Run(true);
        }

        public static string Run(bool apply)
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath) throw new InvalidOperationException("请先打开灰潮港主场景");
            if (Application.isPlaying) throw new InvalidOperationException("请先退出播放模式");
            var fps = JsonUtility.FromJson<FpFile>(File.ReadAllText(FootprintPath)).items;
            foreach (var f in fps) { var mn = new Vector3(f.min[0], f.min[1], f.min[2]); var mx = new Vector3(f.max[0], f.max[1], f.max[2]); f.box = new Bounds((mn + mx) * .5f, mx - mn); }
            var byZone = fps.Where(f => f.box.size.x * f.box.size.z < 20000).GroupBy(f => f.zone).ToDictionary(g => g.Key, g => g.ToArray());
            var usable = fps.Where(f => f.box.size.x * f.box.size.z < 20000).ToArray();

            if (apply) Backup();
            var report = new Report();
            var allPieces = new List<Piece>();
            var props = new List<(Transform row, int region, bool tree, HarbourBreakable.Kind? kind)>();
            var splitRows = new List<GameObject>();

            foreach (var root in scene.GetRootGameObjects())
            {
                string zone = ZoneOf(root.name);
                if (zone == null) continue;
                foreach (Transform row in root.transform)
                {
                    if (row.name.StartsWith("S"))
                    {
                        if (!HarbourGrid.TryBlock(row.position, out int c, out int r, 2)) continue;
                        bool tree = row.name.Contains("树");
                        HarbourBreakable.Kind? kind = null;
                        if (row.name.StartsWith("S003")) kind = HarbourBreakable.Kind.杆件;
                        else if (row.name.StartsWith("S005")) kind = HarbourBreakable.Kind.座椅;
                        else if (row.name.StartsWith("S006") || row.name.StartsWith("S007")) kind = HarbourBreakable.Kind.杂物;
                        props.Add((row, c * 8 + r, tree, kind));
                        report.movedProps++;
                        if (kind.HasValue) report.breakables++;
                        continue;
                    }
                    if (!row.name.StartsWith("D") || KeepZones.Contains(zone)) continue;
                    var levels = ReadLevels(row);
                    if (levels[0] == null) continue;
                    if (levels[0].uv != null || !levels[0].src.sharedMaterial || levels[0].src.sharedMaterial.name != SaltMaterial) continue;
                    report.rows++;
                    var pieces = zone == "02" ? SplitRoadLamps(row, levels) : SplitRow(row, zone, levels, byZone, usable);
                    if (pieces == null) continue;
                    foreach (var p in pieces)
                    {
                        p.zoneRoot = root.transform;
                        p.region = zone == "02" && !p.kind.HasValue ? -1 : RegionOf(p.box);
                        if (p.region >= 0) report.perRegion[p.region]++;
                        else
                        {
                            report.basePieces++;
                            if (zone != "02") MarkBlocked(p, root.name, report);
                        }
                        if (p.kind.HasValue) report.breakables++;
                    }
                    report.pieces += pieces.Count;
                    allPieces.AddRange(pieces);
                    splitRows.Add(row.gameObject);
                }
            }

            var summary = new StringBuilder();
            summary.AppendLine($"[街区拆分] 拆分 {report.rows} 组合并网格 → {report.pieces} 个独立物体（留在主场景 {report.basePieces} 个），迁移道具/植被 {report.movedProps} 个，可撞飞物件 {report.breakables} 个");
            for (int c = 0; c < 8; c++)
            {
                var line = new StringBuilder("  列 " + (char)('A' + c) + "：");
                for (int r = 0; r < 8; r++) line.Append($"{HarbourGrid.Key(c, r)}={report.perRegion[c * 8 + r]} ");
                summary.AppendLine(line.ToString());
            }
            foreach (var kv in report.blocked.OrderBy(k => k.Key)) summary.AppendLine($"  不可放置特殊区域：{HarbourGrid.Key(kv.Key / 8, kv.Key % 8)}  ← {kv.Value}");
            Debug.Log(summary.ToString());
            if (!apply) return summary.ToString();

            EnsureFolder(MeshDir);
            EnsureFolder(RegionDir);
            WriteMeshes(allPieces);
            var regionRoots = BuildRegions(scene, allPieces, props);
            foreach (var row in splitRows) UnityEngine.Object.DestroyImmediate(row);
            Physics.SyncTransforms();
            var catalog = BuildCatalog(regionRoots, report);
            InstallWorld(scene, catalog);
            BuildBoundary(scene);
            SaveRegionScenes(regionRoots);
            AddToBuildSettings();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[街区拆分] 完成。打开「工具 → 灰潮港 → 区域编辑器」选择街区编辑。");
            return summary.ToString();
        }

        static string ZoneOf(string name)
        {
            if (name.Length < 5 || !char.IsDigit(name[0]) || !char.IsDigit(name[1]) || name.Substring(2, 3) != "   ") return null;
            return name.Substring(0, 2);
        }

        static void Backup()
        {
            string project = Path.GetDirectoryName(Application.dataPath);
            string dir = Path.Combine(project, "美术素材", "灰潮港区域拆分前备份");
            Directory.CreateDirectory(dir);
            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmm");
            File.Copy(Path.Combine(project, ScenePath), Path.Combine(dir, $"灰潮港_{stamp}.unity"), true);
            File.Copy(Path.Combine(project, ScenePath + ".meta"), Path.Combine(dir, $"灰潮港_{stamp}.unity.meta"), true);
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        static Level[] ReadLevels(Transform row)
        {
            var levels = new Level[4];
            for (int l = 0; l < 3; l++)
            {
                var child = row.Find("LOD " + l);
                if (!child) continue;
                var mf = child.GetComponent<MeshFilter>();
                var mr = child.GetComponent<MeshRenderer>();
                if (!mf || !mf.sharedMesh || !mr) continue;
                levels[l] = Read(mf.sharedMesh, child, false);
                levels[l].src = mr;
                levels[l].flags = GameObjectUtility.GetStaticEditorFlags(child.gameObject);
            }
            var hull = row.GetComponent<MeshCollider>();
            if (hull && hull.sharedMesh) levels[3] = Read(hull.sharedMesh, row, true);
            return levels;
        }

        static Level Read(Mesh mesh, Transform t, bool physics)
        {
            var L = new Level();
            var v = mesh.vertices;
            var m = t.localToWorldMatrix;
            L.pos = new Vector3[v.Length];
            for (int i = 0; i < v.Length; i++) L.pos[i] = m.MultiplyPoint3x4(v[i]);
            L.tri = mesh.triangles;
            if (physics) return L;
            var n = mesh.normals;
            L.nrm = new Vector3[n.Length];
            for (int i = 0; i < n.Length; i++) L.nrm[i] = m.MultiplyVector(n[i]).normalized;
            L.col = mesh.colors32;
            if (L.col == null || L.col.Length != v.Length) L.col = Enumerable.Repeat(new Color32(128, 128, 128, 0), v.Length).ToArray();
            var uv = mesh.uv;
            L.uv = uv != null && uv.Length == v.Length ? uv : null;
            return L;
        }

        static List<Island> Islands(Level L)
        {
            int nv = L.pos.Length;
            var weld = new int[nv];
            var map = new Dictionary<(int, int, int), int>(nv);
            for (int i = 0; i < nv; i++)
            {
                var p = L.pos[i];
                var q = (Mathf.RoundToInt(p.x * 500), Mathf.RoundToInt(p.y * 500), Mathf.RoundToInt(p.z * 500));
                if (!map.TryGetValue(q, out int j)) { map[q] = i; j = i; }
                weld[i] = j;
            }
            var parent = new int[nv];
            for (int i = 0; i < nv; i++) parent[i] = i;
            int Find(int x) { while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; } return x; }
            void Union(int a, int b) { a = Find(a); b = Find(b); if (a != b) parent[Math.Max(a, b)] = Math.Min(a, b); }
            int nt = L.tri.Length / 3;
            for (int t = 0; t < nt; t++)
            {
                int a = weld[L.tri[t * 3]], b = weld[L.tri[t * 3 + 1]], c = weld[L.tri[t * 3 + 2]];
                Union(a, b); Union(b, c);
            }
            var groups = new Dictionary<int, Island>();
            for (int t = 0; t < nt; t++)
            {
                int root = Find(weld[L.tri[t * 3]]);
                if (!groups.TryGetValue(root, out var island)) { island = new Island(); island.box = new Bounds(L.pos[L.tri[t * 3]], Vector3.zero); groups[root] = island; }
                island.tris.Add(t);
                for (int k = 0; k < 3; k++) island.box.Encapsulate(L.pos[L.tri[t * 3 + k]]);
            }
            return groups.Values.ToList();
        }

        static bool Contains(Bounds b, Vector3 p, float expand)
        {
            var mn = b.min - Vector3.one * expand; var mx = b.max + Vector3.one * expand;
            return p.x >= mn.x && p.y >= mn.y && p.z >= mn.z && p.x <= mx.x && p.y <= mx.y && p.z <= mx.z;
        }

        static int PickFootprint(Vector3 c, Fp[] list, float expand)
        {
            int best = -1; float bestVol = float.MaxValue;
            if (list == null) return -1;
            for (int i = 0; i < list.Length; i++)
            {
                if (!Contains(list[i].box, c, expand)) continue;
                var s = list[i].box.size;
                float vol = Mathf.Max(1, s.x * Mathf.Max(.5f, s.y) * s.z);
                if (vol < bestVol) { bestVol = vol; best = i; }
            }
            return best;
        }

        static List<Piece> SplitRoadLamps(Transform row, Level[] levels)
        {
            var islands = Islands(levels[0]);
            var road = new List<Island>();
            var cand = new List<Island>();
            foreach (var isl in islands)
            {
                var s = isl.box.size;
                if (isl.box.max.y > .6f && isl.box.min.y > .05f && s.x <= 4f && s.z <= 4f) cand.Add(isl);
                else road.Add(isl);
            }
            var lamps = new List<List<Island>>();
            foreach (var cl in Cluster(cand, .25f))
            {
                var b = cl[0].box;
                foreach (var isl in cl) b.Encapsulate(isl.box);
                if (b.max.y >= 4f && b.size.x <= 3.5f && b.size.z <= 3.5f) lamps.Add(cl);
                else road.AddRange(cl);
            }
            if (lamps.Count == 0 || road.Count == 0) return null;

            var pieces = new List<Piece> { MakePiece(row.name, "02", road, false) };
            foreach (var cl in lamps)
            {
                var lp = MakePiece("路灯", "02", cl, true);
                lp.kind = HarbourBreakable.Kind.杆件;
                pieces.Add(lp);
            }
            for (int l = 1; l < 3; l++)
            {
                if (levels[l] == null) continue;
                foreach (var isl in Islands(levels[l]))
                {
                    var p = pieces[0];
                    if (isl.box.max.y > .6f && isl.box.size.x <= 4f && isl.box.size.z <= 4f)
                    {
                        for (int i = 1; i < pieces.Count; i++)
                            if (Contains(pieces[i].box, isl.box.center, .6f)) { p = pieces[i]; break; }
                    }
                    p.tris[l].AddRange(isl.tris);
                }
            }
            if (levels[3] != null)
            {
                var H = levels[3];
                for (int t = 0; t < H.tri.Length / 3; t++)
                {
                    var c = (H.pos[H.tri[t * 3]] + H.pos[H.tri[t * 3 + 1]] + H.pos[H.tri[t * 3 + 2]]) / 3f;
                    var p = pieces[0];
                    if (c.y > .35f)
                        for (int i = 1; i < pieces.Count; i++)
                            if (Contains(pieces[i].box, c, .35f)) { p = pieces[i]; break; }
                    p.hull.Add(t);
                }
            }
            foreach (var p in pieces) { p.levels = levels; p.hullLevel = levels[3]; }
            return pieces;
        }

        static List<Piece> SplitRow(Transform row, string zone, Level[] levels, Dictionary<string, Fp[]> byZone, Fp[] usable)
        {
            var islands = Islands(levels[0]);
            byZone.TryGetValue(zone, out var local);
            bool generatedZone = zone == "20" || zone == "21";
            var assigned = new Dictionary<Fp, List<Island>>();
            var loose = new List<Island>();
            foreach (var isl in islands)
            {
                var c = isl.box.center;
                Fp fp = null;
                int i = generatedZone ? -1 : PickFootprint(c, local, 1.5f);
                if (i >= 0) fp = local[i];
                if (fp == null) { i = PickFootprint(c, usable, 1.5f); if (i >= 0) fp = usable[i]; }
                if (fp == null && !generatedZone) { i = PickFootprint(c, local, 4f); if (i >= 0) fp = local[i]; }
                if (fp == null) { loose.Add(isl); continue; }
                if (!assigned.TryGetValue(fp, out var list)) assigned[fp] = list = new List<Island>();
                list.Add(isl);
            }

            var pieces = new List<Piece>();
            foreach (var kv in assigned)
            {
                bool clutter = ClutterNames.Any(n => kv.Key.name.Contains(n)) || kv.Key.col.StartsWith("Scene_Street") || kv.Key.col.StartsWith("Scene_Bollards");
                if (clutter && kv.Value.Count > 1)
                    foreach (var cluster in Cluster(kv.Value, .12f)) pieces.Add(MakePiece(kv.Key.name, zone, cluster, true));
                else pieces.Add(MakePiece(kv.Key.name, zone, kv.Value, false));
            }
            foreach (var cluster in Cluster(loose, .3f)) pieces.Add(MakePiece(null, zone, cluster, true));

            // 远景层级与碰撞网格：按连通块中心归入包含它的最小物体。
            for (int l = 1; l < 3; l++)
            {
                if (levels[l] == null) continue;
                foreach (var isl in Islands(levels[l]))
                {
                    var p = Owner(pieces, isl.box.center, 1f);
                    p.tris[l].AddRange(isl.tris);
                }
            }
            if (levels[3] != null)
            {
                var H = levels[3];
                for (int t = 0; t < H.tri.Length / 3; t++)
                {
                    var c = (H.pos[H.tri[t * 3]] + H.pos[H.tri[t * 3 + 1]] + H.pos[H.tri[t * 3 + 2]]) / 3f;
                    Owner(pieces, c, .6f).hull.Add(t);
                }
            }
            foreach (var p in pieces) { p.levels = levels; p.hullLevel = levels[3]; Classify(p); }
            return pieces;
        }

        static Piece Owner(List<Piece> pieces, Vector3 c, float expand)
        {
            Piece best = null; float bestVol = float.MaxValue;
            foreach (var p in pieces)
            {
                if (!Contains(p.box, c, expand)) continue;
                var s = p.box.size; float vol = Mathf.Max(.001f, s.x * s.y * s.z);
                if (vol < bestVol) { bestVol = vol; best = p; }
            }
            if (best != null) return best;
            float bestD = float.MaxValue;
            foreach (var p in pieces)
            {
                float d = (p.box.ClosestPoint(c) - c).sqrMagnitude;
                if (d < bestD) { bestD = d; best = p; }
            }
            return best;
        }

        static IEnumerable<List<Island>> Cluster(List<Island> list, float gap)
        {
            int n = list.Count;
            var parent = Enumerable.Range(0, n).ToArray();
            int Find(int x) { while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; } return x; }
            var order = Enumerable.Range(0, n).OrderBy(i => list[i].box.min.x).ToArray();
            for (int a = 0; a < n; a++)
            {
                var A = list[order[a]].box;
                for (int b = a + 1; b < n; b++)
                {
                    var B = list[order[b]].box;
                    if (B.min.x > A.max.x + gap) break;
                    if (B.min.y > A.max.y + gap || A.min.y > B.max.y + gap || B.min.z > A.max.z + gap || A.min.z > B.max.z + gap) continue;
                    int ra = Find(order[a]), rb = Find(order[b]);
                    if (ra != rb) parent[Math.Max(ra, rb)] = Math.Min(ra, rb);
                }
            }
            return Enumerable.Range(0, n).GroupBy(Find).Select(g => g.Select(i => list[i]).ToList());
        }

        static Piece MakePiece(string name, string zone, List<Island> islands, bool clutter)
        {
            var p = new Piece { name = name, zone = zone, clutter = clutter };
            p.box = islands[0].box;
            foreach (var isl in islands) { p.box.Encapsulate(isl.box); p.tris[0].AddRange(isl.tris); }
            return p;
        }

        static void Classify(Piece p)
        {
            var s = p.box.size;
            float horiz = Mathf.Max(s.x, s.z), area = s.x * s.z;
            string n = p.name ?? "";
            if (n.Contains("Bollard")) p.kind = HarbourBreakable.Kind.护栏;
            else if (n.Contains("Guardrail") && horiz < 12) p.kind = HarbourBreakable.Kind.护栏;
            else if (n.Contains("Lamp") || n.Contains("路灯")) p.kind = HarbourBreakable.Kind.杆件;
            else if (n.Contains("Bench") || n.Contains("长椅")) p.kind = HarbourBreakable.Kind.座椅;
            else if (n.Contains("Trash") || n.Contains("Bike_Rack") || n.Contains("垃圾")) p.kind = HarbourBreakable.Kind.杂物;
            else if (p.clutter && !n.Contains("印字") && s.y > .25f && s.y < 7.5f && p.box.min.y < 4.2f)
            {
                if (horiz <= 1.3f && s.y >= 2.2f) p.kind = HarbourBreakable.Kind.杆件;
                else if (horiz <= 3.6f && area <= 4.5f) p.kind = horiz > 2.2f && s.y < 1.4f ? HarbourBreakable.Kind.护栏 : HarbourBreakable.Kind.杂物;
            }
        }

        static int RegionOf(Bounds b)
        {
            if (!HarbourGrid.TryBlock(b.center, out int c, out int r, 4)) return -1;
            var plot = HarbourGrid.Plot(c, r);
            float ox = Mathf.Max(0, Mathf.Min(b.max.x, plot.xMax + 2) - Mathf.Max(b.min.x, plot.xMin - 2));
            float oz = Mathf.Max(0, Mathf.Min(b.max.z, plot.yMax + 2) - Mathf.Max(b.min.z, plot.yMin - 2));
            float area = Mathf.Max(.01f, b.size.x) * Mathf.Max(.01f, b.size.z);
            return ox * oz / area >= .6f ? c * 8 + r : -1;
        }

        static void MarkBlocked(Piece p, string zoneName, Report report)
        {
            if (p.box.max.y < 6f) return;
            for (int c = 0; c < 8; c++)
                for (int r = 0; r < 8; r++)
                {
                    var plot = HarbourGrid.Plot(c, r);
                    float ox = Mathf.Max(0, Mathf.Min(p.box.max.x, plot.xMax + 0) - Mathf.Max(p.box.min.x, plot.xMin - 0));
                    float oz = Mathf.Max(0, Mathf.Min(p.box.max.z, plot.yMax + 0) - Mathf.Max(p.box.min.z, plot.yMin - 0));
                    if (ox * oz < 120) continue;
                    string reason = zoneName.Substring(5).Trim() + (string.IsNullOrEmpty(p.name) ? "" : " · " + p.name) + " 横跨此街区";
                    if (!report.blocked.ContainsKey(c * 8 + r)) report.blocked[c * 8 + r] = reason;
                }
        }

        // ---------- 网格写出（沿用 BW3 容器，交给 BreakwaterImporter 导入） ----------
        static byte[] Stream(Level L, List<int> tris, Vector3 pivot, bool physics)
        {
            if (L == null || tris.Count == 0) return null;
            var remap = new Dictionary<int, int>();
            var verts = new List<int>();
            var idx = new int[tris.Count * 3];
            int k = 0;
            foreach (int t in tris)
                for (int j = 0; j < 3; j++)
                {
                    int v = L.tri[t * 3 + j];
                    if (!remap.TryGetValue(v, out int n)) { n = verts.Count; remap[v] = n; verts.Add(v); }
                    idx[k++] = n;
                }
            using var ms = new MemoryStream();
            using var w = new BinaryWriter(ms);
            w.Write(verts.Count); w.Write(idx.Length);
            foreach (int v in verts) { var p = L.pos[v] - pivot; w.Write(p.x); w.Write(p.y); w.Write(p.z); }
            if (!physics)
            {
                foreach (int v in verts)
                {
                    var n = L.nrm.Length > v ? L.nrm[v] : Vector3.up;
                    w.Write((sbyte)Mathf.Clamp(Mathf.RoundToInt(n.x * 127), -127, 127));
                    w.Write((sbyte)Mathf.Clamp(Mathf.RoundToInt(n.y * 127), -127, 127));
                    w.Write((sbyte)Mathf.Clamp(Mathf.RoundToInt(n.z * 127), -127, 127));
                }
                foreach (int v in verts) { var c = L.col[v]; w.Write(c.r); w.Write(c.g); w.Write(c.b); w.Write(c.a); }
                if (L.uv != null) foreach (int v in verts) { w.Write(L.uv[v].x); w.Write(L.uv[v].y); }
            }
            foreach (int i in idx) w.Write(i);
            w.Flush();
            return ms.ToArray();
        }

        static string MeshFile(int region) => region < 0 ? $"{MeshDir}/R_Base.bwmesh" : $"{MeshDir}/R_{HarbourGrid.Key(region / 8, region % 8)}.bwmesh";

        static void WriteMeshes(List<Piece> pieces)
        {
            foreach (var group in pieces.GroupBy(p => p.region))
            {
                string path = MeshFile(group.Key);
                string full = Path.Combine(Path.GetDirectoryName(Application.dataPath), path);
                var list = group.ToList();
                using (var fs = File.Create(full))
                using (var gz = new GZipStream(fs, System.IO.Compression.CompressionLevel.Optimal))
                using (var w = new BinaryWriter(gz))
                {
                    w.Write(3); w.Write(list.Count);
                    for (int i = 0; i < list.Count; i++)
                    {
                        var p = list[i];
                        p.key = "P" + i.ToString("D4");
                        p.pivot = new Vector3(p.box.center.x, p.box.min.y, p.box.center.z);
                        var bytes = Encoding.ASCII.GetBytes(p.key);
                        w.Write(bytes.Length); w.Write(bytes);
                        for (int l = 0; l < 4; l++)
                        {
                            byte[] s = l < 3 ? Stream(p.levels[l], p.tris[l], p.pivot, false) : Stream(p.hullLevel, p.hull, p.pivot, true);
                            if (l == 0 && s == null) throw new InvalidDataException("Empty LOD0 " + p.name);
                            w.Write(s?.Length ?? 0);
                            if (s != null) w.Write(s);
                        }
                    }
                }
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
            }
        }

        // ---------- 场景装配 ----------
        static GameObject Child(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go;
        }

        static Dictionary<int, GameObject> BuildRegions(Scene scene, List<Piece> pieces, List<(Transform row, int region, bool tree, HarbourBreakable.Kind? kind)> props)
        {
            var roots = new Dictionary<int, GameObject>();
            var groups = new Dictionary<(int, string), Transform>();
            for (int c = 0; c < 8; c++)
                for (int r = 0; r < 8; r++)
                {
                    var go = new GameObject(HarbourGrid.Label(c, r));
                    SceneManager.MoveGameObjectToScene(go, scene);
                    var region = go.AddComponent<HarbourRegion>();
                    region.列 = c; region.行 = r;
                    region.街区内容 = Child("街区内容", go.transform).transform;
                    var slot = Child("特殊区域位", go.transform).transform;
                    slot.position = HarbourGrid.BlockCenter(c, r);
                    region.特殊区域位 = slot;
                    roots[c * 8 + r] = go;
                }
            Transform Group(int region, string name)
            {
                if (groups.TryGetValue((region, name), out var t)) return t;
                t = Child(name, roots[region].GetComponent<HarbourRegion>().街区内容).transform;
                groups[(region, name)] = t;
                return t;
            }

            var meshCache = new Dictionary<int, Dictionary<string, Mesh>>();
            int unnamed = 0;
            foreach (var p in pieces)
            {
                if (!meshCache.TryGetValue(p.region, out var meshes))
                    meshCache[p.region] = meshes = AssetDatabase.LoadAllAssetsAtPath(MeshFile(p.region)).OfType<Mesh>().ToDictionary(m => m.name);
                string label = p.name;
                if (string.IsNullOrEmpty(label)) label = "构件 " + (++unnamed).ToString("D3");
                if (p.clutter) label += "  ·  " + (p.kind.HasValue ? p.kind.Value.ToString() : "构件");
                var go = new GameObject(label);
                Transform parent = p.region < 0 ? p.zoneRoot : Group(p.region, p.kind.HasValue ? "街道小物件" : p.clutter ? "构件与杂项" : "建筑与构筑物");
                go.transform.SetParent(parent, false);
                go.transform.position = p.pivot;
                Assemble(go, p, meshes);
            }

            foreach (var (row, region, tree, kind) in props)
            {
                row.SetParent(Group(region, tree ? "植被" : kind.HasValue ? "街道小物件" : "设施"), true);
                if (!kind.HasValue) continue;
                foreach (Transform ch in row) GameObjectUtility.SetStaticEditorFlags(ch.gameObject, 0);
                if (!row.GetComponentInChildren<Collider>())
                {
                    bool any = false;
                    var lb = new Bounds();
                    foreach (var mf in row.GetComponentsInChildren<MeshFilter>())
                    {
                        if (!mf.sharedMesh) continue;
                        var mb = mf.sharedMesh.bounds;
                        var m = row.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                        for (int i = 0; i < 8; i++)
                        {
                            var pt = m.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
                            if (!any) { lb = new Bounds(pt, Vector3.zero); any = true; } else lb.Encapsulate(pt);
                        }
                        break;
                    }
                    if (any)
                    {
                        var box = row.gameObject.AddComponent<BoxCollider>();
                        box.center = lb.center;
                        box.size = Vector3.Max(lb.size * .94f, Vector3.one * .12f);
                    }
                }
                var b = row.gameObject.AddComponent<HarbourBreakable>();
                b.类型 = kind.Value; b.质量 = HarbourBreakable.DefaultMass(kind.Value);
            }
            return roots;
        }

        static void Assemble(GameObject go, Piece p, Dictionary<string, Mesh> meshes)
        {
            var t = go.transform;
            var lb = new Bounds(p.box.center - p.pivot, p.box.size);
            var s = p.box.size;
            bool small = Mathf.Max(s.x, s.y, s.z) < 4.5f;
            bool breakable = p.kind.HasValue;
            bool longView = !small && (s.y > 21 || s.magnitude > 145 || p.zone == "00" || p.zone == "05" || s.x * s.z > 1500);
            float near = small ? 19 : p.zone == "03" ? 121 : 87;
            float middle = small ? 49 : longView ? 236 : 172;
            float far = small ? 134 : longView ? 3000 : 390;
            float factor = QualitySettings.lodBias / (2 * Mathf.Tan(29.5f * Mathf.Deg2Rad));
            float size = Mathf.Min(Mathf.Max(1, s.magnitude), near * .88f / factor);
            var has = new bool[3];
            for (int l = 0; l < 3; l++) has[l] = meshes.ContainsKey(p.key + "_" + l);
            var levels = new List<LOD>();
            for (int l = 0; l < 3; l++)
            {
                if (!has[l]) continue;
                var src = p.levels[l].src;
                var part = Child("LOD " + l, t);
                part.AddComponent<MeshFilter>().sharedMesh = meshes[p.key + "_" + l];
                var mr = part.AddComponent<MeshRenderer>();
                mr.sharedMaterial = src.sharedMaterial;
                mr.shadowCastingMode = src.shadowCastingMode;
                mr.receiveShadows = src.receiveShadows;
                mr.lightProbeUsage = src.lightProbeUsage;
                mr.reflectionProbeUsage = src.reflectionProbeUsage;
                mr.motionVectorGenerationMode = src.motionVectorGenerationMode;
                mr.renderingLayerMask = src.renderingLayerMask;
                if (small && l == 2) mr.shadowCastingMode = ShadowCastingMode.Off;
                var flags = breakable ? 0 : StaticEditorFlags.OccludeeStatic;
                if (!breakable && !small && s.y > 3.4f && s.magnitude < 145 && p.zone != "19" && p.zone != "13") flags |= StaticEditorFlags.OccluderStatic;
                GameObjectUtility.SetStaticEditorFlags(part, flags);
                float cut = l == 2 ? far : l == 1 ? (has[2] ? middle : far) : has[1] ? near : has[2] ? middle : far;
                levels.Add(new LOD(size * factor / cut, new Renderer[] { mr }));
            }
            if (levels.Count > 1 || !longView)
            {
                var group = go.AddComponent<LODGroup>();
                group.SetLODs(levels.ToArray());
                group.localReferencePoint = lb.center;
                group.size = size;
            }
            meshes.TryGetValue(p.key + "_3", out var hull);
            if (breakable)
            {
                var box = go.AddComponent<BoxCollider>();
                box.center = lb.center; box.size = Vector3.Max(lb.size * .94f, Vector3.one * .08f);
                box.isTrigger = false;
                var b = go.AddComponent<HarbourBreakable>();
                b.类型 = p.kind.Value; b.质量 = HarbourBreakable.DefaultMass(p.kind.Value);
            }
            else if (hull) go.AddComponent<MeshCollider>().sharedMesh = hull;
        }

        static bool FindSpawn(int c, int r, out Vector3 point, out float yaw)
        {
            var bc = HarbourGrid.BlockCenter(c, r);
            var offsets = new List<Vector2>();
            foreach (var x in new[] { -30.5f, 30.5f }) foreach (var z in new[] { -30.5f, 30.5f }) offsets.Add(new Vector2(x, z));
            foreach (var o in new[] { new Vector2(0, -30.5f), new Vector2(-30.5f, 0), new Vector2(30.5f, 0), new Vector2(0, 30.5f), new Vector2(-18, -30.5f), new Vector2(18, -30.5f), new Vector2(-30.5f, 18), new Vector2(30.5f, -18) }) offsets.Add(o);
            foreach (var o in offsets)
            {
                var probe = new Vector3(bc.x + o.x, 90, bc.z + o.y);
                if (HarbourGrid.OnRoad(probe, .8f)) continue;
                if (!Physics.Raycast(probe, Vector3.down, out var hit, 140, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (hit.point.y > 2.4f || hit.point.y < -1) continue;
                if (Physics.CheckCapsule(hit.point + Vector3.up * .5f, hit.point + Vector3.up * 1.6f, .42f, ~0, QueryTriggerInteraction.Ignore)) continue;
                point = hit.point + Vector3.up * .03f;
                var d = bc - point;
                yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                return true;
            }
            point = new Vector3(HarbourGrid.PlotMin(c,true) + 2, .25f, HarbourGrid.PlotMin(r,false) + 2);
            yaw = 45;
            return false;
        }

        static HarbourRegionCatalog BuildCatalog(Dictionary<int, GameObject> roots, Report report)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<HarbourRegionCatalog>(CatalogPath);
            if (!catalog) { catalog = ScriptableObject.CreateInstance<HarbourRegionCatalog>(); AssetDatabase.CreateAsset(catalog, CatalogPath); }
            catalog.主场景路径 = ScenePath;
            catalog.街区.Clear();
            foreach (var kv in roots.OrderBy(k => k.Key))
            {
                int c = kv.Key / 8, r = kv.Key % 8;
                FindSpawn(c, r, out var p, out float yaw);
                var region = kv.Value.GetComponent<HarbourRegion>();
                var spawn = Child("测试出生点", kv.Value.transform).transform;
                spawn.SetPositionAndRotation(p, Quaternion.Euler(0, yaw, 0));
                region.测试出生点 = spawn;
                report.blocked.TryGetValue(kv.Key, out var reason);
                catalog.街区.Add(new HarbourRegionCatalog.Entry
                {
                    列 = c, 行 = r, 场景路径 = RegionScenePath(c, r),
                    禁止特殊区域 = reason != null, 禁止原因 = reason,
                    测试出生点 = p, 测试朝向 = yaw
                });
                if (reason != null) region.备注 = "不可放置特殊区域：" + reason;
            }
            EditorUtility.SetDirty(catalog);
            return catalog;
        }

        static void InstallWorld(Scene scene, HarbourRegionCatalog catalog)
        {
            var existing = UnityEngine.Object.FindObjectsByType<HarbourWorld>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(w => w.gameObject.scene == scene);
            if (!existing)
            {
                var go = new GameObject("灰潮港  /  世界装载");
                SceneManager.MoveGameObjectToScene(go, scene);
                existing = go.AddComponent<HarbourWorld>();
            }
            existing.目录 = catalog;
            EditorUtility.SetDirty(existing);
        }

        public static void BuildBoundary(Scene scene)
        {
            foreach (var old in scene.GetRootGameObjects().Where(g => g.name == "城市边界  ·  空气墙")) UnityEngine.Object.DestroyImmediate(old);
            var root = new GameObject("城市边界  ·  空气墙");
            SceneManager.MoveGameObjectToScene(root, scene);
            void Wall(string name, Vector3 center, Vector3 size)
            {
                var w = Child(name, root.transform);
                w.transform.position = center;
                w.AddComponent<BoxCollider>().size = size;
            }
            const float y = 20, h = 120, t = 4;
            Wall("北", new Vector3(0, y, 340), new Vector3(684, h, t));
            Wall("西", new Vector3(-340, y, 0), new Vector3(t, h, 684));
            Wall("东（含码头）", new Vector3(340, y, -39), new Vector3(t, h, 762));
            Wall("南（城区段）", new Vector3(-113, y, -340), new Vector3(458, h, t));
            Wall("码头西侧", new Vector3(116, y, -379), new Vector3(t, h, 82));
            Wall("码头南侧", new Vector3(229, y, -420), new Vector3(226, h, t));
        }

        static void SaveRegionScenes(Dictionary<int, GameObject> roots)
        {
            foreach (var kv in roots.OrderBy(k => k.Key))
            {
                int c = kv.Key / 8, r = kv.Key % 8;
                var sub = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                SceneManager.MoveGameObjectToScene(kv.Value, sub);
                EditorSceneManager.SaveScene(sub, RegionScenePath(c, r));
                EditorSceneManager.CloseScene(sub, true);
            }
        }

        public static void AddToBuildSettings()
        {
            var list = EditorBuildSettings.scenes.ToList();
            for (int c = 0; c < 8; c++)
                for (int r = 0; r < 8; r++)
                {
                    string path = RegionScenePath(c, r);
                    if (list.Any(s => s.path == path)) continue;
                    list.Add(new EditorBuildSettingsScene(path, true));
                }
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
