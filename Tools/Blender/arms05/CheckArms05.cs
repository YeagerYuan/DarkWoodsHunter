// Only copy to the isolated probe created by unity_fixture.py. No scene is saved.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class CheckArms05
{
    const string FileName = "Assets/Arms05.fbx";
    static readonly List<string> Report = new List<string>();

    static void Require(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    static void Log(string message)
    {
        Debug.Log(message);
        Report.Add(message);
    }

    static Matrix4x4 ReadMatrix(BinaryReader data)
    {
        var m = Matrix4x4.identity;
        for (int r = 0; r < 4; ++r)
        for (int c = 0; c < 4; ++c)
            m[r,c] = data.ReadSingle();
        return m;
    }

    // Only allow a fixed orthogonal coordinate conversion. Do not fit scale or bone lengths.
    static Matrix4x4 ResolveAxes(Matrix4x4[] rest, Transform[] bones)
    {
        var result = Matrix4x4.identity;
        float best = float.PositiveInfinity;
        foreach (int a in new[]{0,1,2})
        foreach (int b in new[]{0,1,2})
        {
            if (a == b) continue;
            int c = 3-a-b;
            for (int sign=0; sign<8; ++sign)
            {
                var map = Matrix4x4.zero;
                map[0,a] = (sign&1)==0 ? 1 : -1;
                map[1,b] = (sign&2)==0 ? 1 : -1;
                map[2,c] = (sign&4)==0 ? 1 : -1;
                map[3,3] = 1;
                float max = 0;
                for (int i=0; i<rest.Length; ++i)
                    max = Mathf.Max(max, Vector3.Distance(map.MultiplyPoint3x4(rest[i].GetColumn(3)), bones[i].position));
                if (max < best) { best=max; result=map; }
            }
        }
        Log($"Joint positions in bind pose, max error {best*1000:F6} mm. Coordinate conversion\n{result}");
        Require(best < .00005f, "Bind joint mismatch");
        return result;
    }

    static Vector3Int Cell(Vector3 point) => Vector3Int.RoundToInt(point * 50000);

    static int[] Match(Vector3[] vertices, Vector3[] reference)
    {
        var lut = new Dictionary<Vector3Int, int>();
        for (int i = 0; i < reference.Length; i++) lut.Add(Cell(reference[i]), i);
        var order = new int[vertices.Length];
        for (int i = 0; i < vertices.Length; ++i)
        {
            var cell = Cell(vertices[i]);
            if (lut.TryGetValue(cell, out order[i])) continue;
            float best = .00001f;
            order[i] = -1;
            for (int x = -1; x <= 1; ++x)
            for (int y = -1; y <= 1; ++y)
            for (int z = -1; z <= 1; ++z)
            {
                if (!lut.TryGetValue(cell+new Vector3Int(x,y,z), out int id)) continue;
                float dist = Vector3.Distance(vertices[i], reference[id]);
                if (dist < best) { best=dist; order[i]=id; }
            }
            Require(order[i]>=0, "Could not match vertex " + i + " at " + vertices[i].ToString("F6"));
        }
        Require(order.Distinct().Count() == reference.Length, "Lost one or more unique vertices");
        return order;
    }

    static void Compare(GameObject instance, BinaryReader data, AnimationClip clip = null)
    {
        var skin = instance.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single();
        skin.quality = SkinQuality.Bone4;
        var m = skin.sharedMesh;
        int joints = data.ReadInt32(), poses = data.ReadInt32(), n = data.ReadInt32(), triangles = data.ReadInt32();
        Log($"Mesh vertices {m.vertexCount}, faces {m.triangles.Length/3}, renderer bones {skin.bones.Length}, binds {m.bindposes.Length}");
        Require(m.triangles.Length == triangles * 3 && m.uv.Length == m.vertexCount, "Geometry count or UV mismatch");
        Require(m.blendShapeCount == 0 && m.bindposes.Length == skin.bones.Length, "Wrong mesh data");
        Require(skin.bones.All(t => t != null), "Null bone");
        var influences = m.GetBonesPerVertex().ToArray();
        var weights = m.GetAllBoneWeights().ToArray();
        var drivers = new HashSet<string>();
        int next = 0;
        float worst = 0;
        foreach (var count in influences)
        {
            float sum = 0;
            for (int j=0; j<count; ++j)
            {
                var w = weights[next++];
                sum += w.weight;
                if (w.weight > 0) drivers.Add(skin.bones[w.boneIndex].name);
            }
            worst = Mathf.Max(worst, Mathf.Abs(sum-1));
        }
        Log($"Influences {influences.Min()}..{influences.Max()}, max normalization error {worst:F8}, weighted transforms {drivers.Count}");
        Require(influences.Min() > 0 && influences.Max() <= 4 && worst < .0001f, "Weights");
        Require(drivers.Count == 56 && !drivers.Contains("Root") && !drivers.Contains("spine_03"), "Unexpected groups");
        var all = instance.GetComponentsInChildren<Transform>(true);
        var root = all.Single(t=>t.name=="Root");
        Log("Root path relative to the imported model = " + AnimationUtility.CalculateTransformPath(root, instance.transform));
        Require(root.GetComponentsInChildren<Transform>(true).Length == joints, "Extra or missing bones");
        var rest = new Matrix4x4[joints];
        var nodes = new Transform[joints];
        var rotations = new Quaternion[joints];
        var scales = new Vector3[joints];
        var wristSupports = new HashSet<int>();
        var paths = new List<string>();
        for (int i=0; i<joints; ++i)
        {
            string name = data.ReadString(), path = data.ReadString();
            nodes[i] = all.Single(t=>t.name==name);
            string actual = AnimationUtility.CalculateTransformPath(nodes[i],root.parent);
            Require(path==actual, actual+" vs "+path);
            paths.Add(AnimationUtility.CalculateTransformPath(nodes[i],instance.transform));
            rest[i] = ReadMatrix(data);
            rotations[i] = nodes[i].rotation;
            scales[i] = nodes[i].localScale;
            if (name == "wrist_helper_l" || name == "wrist_helper_r")
            {
                Require(nodes[i].childCount == 0, name + " must be a leaf");
                wristSupports.Add(i);
            }
        }
        Require(wristSupports.Count == 2, "Missing wrist supports");
        File.WriteAllLines("Paths.txt", paths);
        var map = ResolveAxes(rest,nodes);
        var topological = Enumerable.Range(0,joints).OrderBy(i=>paths[i].Length).ToArray();
        int[] order = null;
        var baked = new Mesh();
        for (int j=0; j<poses; ++j)
        {
            string label = data.ReadString();
            var target = new Matrix4x4[joints];
            for (int i=0; i<joints; ++i) target[i] = ReadMatrix(data);
            var reference = new Vector3[n];
            for (int i=0; i<n; ++i)
                reference[i] = map.MultiplyPoint3x4(new Vector3(data.ReadSingle(),data.ReadSingle(),data.ReadSingle()));
            float maxPivot = 0;
            if (clip != null) clip.SampleAnimation(instance, j / clip.frameRate);
            foreach (int i in topological)
            {
                if (j>0 && clip == null)
                {
                    Matrix4x4 delta = map * target[i] * rest[i].inverse * map.transpose;
                    // Only the two wrist leaves animate additional translation
                    // and transverse scale. Recover their axes in imported bone space.
                    if (wristSupports.Contains(i))
                    {
                        Matrix4x4 axes = delta * Matrix4x4.Rotate(rotations[i]);
                        Vector3 right = axes.GetColumn(0), up = axes.GetColumn(1), forward = axes.GetColumn(2);
                        nodes[i].SetPositionAndRotation(map.MultiplyPoint3x4(target[i].GetColumn(3)),
                                                        Quaternion.LookRotation(forward, up));
                        var stretch = new Vector3(right.magnitude, up.magnitude, forward.magnitude);
                        nodes[i].localScale = Vector3.Scale(scales[i], stretch);
                    }
                    else nodes[i].rotation = delta.rotation * rotations[i];
                }
                maxPivot = Mathf.Max(maxPivot, Vector3.Distance(nodes[i].position, map.MultiplyPoint3x4(target[i].GetColumn(3))));
            }
            skin.BakeMesh(baked);
            Vector3[] v = baked.vertices;
            for (int k=0; k<v.Length; ++k) v[k]=skin.transform.TransformPoint(v[k]);
            if (order==null)
            {
                Require(label == "REST", "Need the rest sample first");
                // Match the raw geometry before skinning. UV seams can duplicate vertices.
                var initial = m.vertices;
                for (int k=0; k<initial.Length; ++k) initial[k]=skin.transform.TransformPoint(initial[k]);
                order = Match(initial, reference);
                // Weld only duplicate UV-seam entries for surface intersection checks.
                using (var faces = new BinaryWriter(File.Create("Triangles.bin")))
                    foreach (int vertex in m.triangles) faces.Write(order[vertex]);
                using (var input = new BinaryReader(File.OpenRead("BindWeights.bin")))
                {
                    int slot=0;
                    float weightError=0;
                    var original = new float[n, nodes.Length];
                    for (int i=0; i<n; ++i)
                    for (int b=0; b<nodes.Length; ++b)
                        original[i,b]=input.ReadSingle();
                    for (int i=0; i<order.Length; ++i)
                    {
                        var values = new float[nodes.Length];
                        for (int j2=0; j2<influences[i]; ++j2)
                        {
                            var influence = weights[slot++];
                            values[Array.IndexOf(nodes, skin.bones[influence.boneIndex])] = influence.weight;
                        }
                        for (int b=0; b<values.Length; ++b)
                            weightError = Mathf.Max(weightError, Mathf.Abs(values[b]-original[order[i],b]));
                    }
                    Log($"Max difference from authored weights {weightError:F9}");
                    Require(weightError < .000002f, "Importer modified bone influences");
                }
                float maxRest = 0;
                for (int k=0; k<initial.Length; ++k)
                    maxRest=Mathf.Max(maxRest, Vector3.Distance(initial[k], reference[order[k]]));
                Log($"Raw vertex position error {maxRest*1000:F6} mm");
            }
            float max=0;
            double sum=0;
            Vector3[] points = new Vector3[n];
            for (int k=0; k<v.Length; ++k)
            {
                float d = Vector3.Distance(v[k], reference[order[k]]) * 1000;
                max = Mathf.Max(max, d);
                sum += d;
                points[order[k]]=v[k];
            }
            using (var surface = new BinaryWriter(File.Create((clip == null ? "Mesh_" : "Clip_") + $"{j:00}.bin")))
                foreach (var point in points)
                {
                    surface.Write(point.x);
                    surface.Write(point.y);
                    surface.Write(point.z);
                }
            Log($"{label,-12} max joint {maxPivot*1000:F6} mm, max surface {max:F6} mm, mean surface {sum/v.Length:F6} mm");
            Require(maxPivot < .00005f && max < .05f, "Pose mismatch " + label);
        }
        UnityEngine.Object.DestroyImmediate(baked);
        string source = clip == null ? "matrix playback" : "FBX clip playback";
        Log($"PASS {joints} paths, {n} unique vertices, {poses} BakeMesh poses ({source})");
    }

    public static void Run()
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        Require(File.Exists("Reference.bin") && File.Exists(FileName), "Use unity_fixture.py first");
        try
        {
            Log("Unity " + Application.unityVersion + " Generic import / CPU skinning");
            var importer = (ModelImporter)AssetImporter.GetAtPath(FileName);
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = false;
            importer.importBlendShapes = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.optimizeGameObjects = false;
            importer.preserveHierarchy = true;
            importer.isReadable = true;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.skinWeights = ModelImporterSkinWeights.Standard;
            importer.globalScale = 1;
            importer.useFileScale = true;
            importer.SaveAndReimport();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FileName);
            Require(prefab && !AssetDatabase.LoadAllAssetsAtPath(FileName).OfType<AnimationClip>().Any(), "Asset missing or extraneous animation");
            var instance = UnityEngine.Object.Instantiate(prefab);
            try
            {
                using (var data = new BinaryReader(File.OpenRead("Reference.bin"))) Compare(instance, data);
            }
            finally { UnityEngine.Object.DestroyImmediate(instance); }
            const string probePath = "Assets/BakeProbe05.fbx";
            if (File.Exists(probePath))
            {
                var probe = (ModelImporter)AssetImporter.GetAtPath(probePath);
                probe.animationType = ModelImporterAnimationType.Generic;
                probe.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                probe.importAnimation = true;
                probe.importBlendShapes = false;
                probe.materialImportMode = ModelImporterMaterialImportMode.None;
                probe.optimizeGameObjects = false;
                probe.preserveHierarchy = true;
                probe.animationCompression = ModelImporterAnimationCompression.Off;
                probe.SaveAndReimport();
                var clip = AssetDatabase.LoadAllAssetsAtPath(probePath).OfType<AnimationClip>()
                                         .Single(c => !c.name.StartsWith("__preview__", StringComparison.Ordinal));
                Log($"FBX probe length {clip.length:F6} s at {clip.frameRate:F3} fps");
                var bindings = AnimationUtility.GetCurveBindings(clip);
                foreach (var side in new[]{ "l", "r" })
                {
                    var curves = bindings.Where(b => b.path.EndsWith("/wrist_helper_" + side,
                                                StringComparison.Ordinal)).Select(b=>b.propertyName).ToArray();
                    Log($"Wrist support {side} bindings " + string.Join(", ", curves));
                    Require(curves.Any(n=>n.Contains("Position")) && curves.Any(n=>n.Contains("Scale")),
                            "Missing wrist translation or scale");
                }
                instance = UnityEngine.Object.Instantiate(prefab);
                try
                {
                    using (var data = new BinaryReader(File.OpenRead("Reference.bin"))) Compare(instance, data, clip);
                }
                finally { UnityEngine.Object.DestroyImmediate(instance); }
            }
        }
        finally { File.WriteAllLines("Result.txt", Report); }
    }
}
