using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkWoods.EditorTools
{
    sealed class DeviceTextureImport : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(DeviceImporter.Atlas)) return;
            var tex = (TextureImporter)assetImporter;
            tex.sRGBTexture = !assetPath.EndsWith("Alloy.png") && !assetPath.EndsWith("Grain.png");
            if (assetPath.EndsWith("Grain.png")) tex.textureType = TextureImporterType.NormalMap;
            tex.textureCompression = TextureImporterCompression.CompressedHQ;
            tex.maxTextureSize = 2048;
        }
    }

    // DWP1 stores rigid local tracks followed by split position, normal, UV and two triangle lists.
    // The blue and white finishes occupy adjacent columns in the same trim sheet.
    [ScriptedImporter(2, "dwprop")]
    sealed class DeviceImporter : ScriptedImporter
    {
        internal const string Atlas = "Assets/DarkWoods/Game/Art/Devices/";
        static readonly string[] Channels = {
            "localPosition.x", "localPosition.y", "localPosition.z",
            "localRotation.x", "localRotation.y", "localRotation.z", "localRotation.w",
            "localScale.x", "localScale.y", "localScale.z"
        };

        public override void OnImportAsset(AssetImportContext ctx)
        {
            using var input = new BinaryReader(File.OpenRead(ctx.assetPath));
            if (input.ReadUInt32() != 0x31505744) throw new InvalidDataException(ctx.assetPath);
            int parts = input.ReadInt32(), frames = input.ReadInt32(), rate = input.ReadInt32();
            string name = Path.GetFileNameWithoutExtension(ctx.assetPath);
            var root = new GameObject(name);
            var rig = root.AddComponent<DeviceRig>();
            ctx.AddObjectToAsset("root", root);
            ctx.SetMainObject(root);
            var clip = rig.motion = new AnimationClip { name = name + " Motion", frameRate = rate, legacy = true };
            var painted = new List<Renderer>();
            var body = Finish(ctx, "旧漆与钢", false);
            var nodes = new Transform[parts];

            for (int i = 0; i < parts; i++)
            {
                string part = input.ReadString();
                int parent = input.ReadInt32();
                bool glass = input.ReadBoolean();
                var obj = new GameObject(part);
                var node = nodes[i] = obj.transform;
                node.SetParent(parent < 0 ? root.transform : nodes[parent], false);
                int samples = input.ReadInt32();
                if (samples != 1 && samples != frames) throw new InvalidDataException(part);
                var keys = new Keyframe[Channels.Length][];
                for (int c = 0; c < keys.Length; c++) keys[c] = new Keyframe[samples];
                for (int frame = 0; frame < samples; frame++)
                    for (int c = 0; c < keys.Length; c++)
                        keys[c][frame] = new Keyframe((float)frame / rate, input.ReadSingle());
                float First(int i) => keys[i][0].value;
                node.SetLocalPositionAndRotation(new(First(0), First(1), First(2)), new(First(3), First(4), First(5), First(6)));
                node.localScale = new(First(7), First(8), First(9));
                if (samples > 1)
                {
                    string path = AnimationUtility.CalculateTransformPath(node, root.transform);
                    for (int c = 0; c < keys.Length; c++)
                    {
                        var curve = new AnimationCurve(keys[c]);
                        for (int k = 0; k < samples; k++) curve.SmoothTangents(k, 0);
                        clip.SetCurve(path, typeof(Transform), Channels[c], curve);
                    }
                }

                int count = input.ReadInt32(), fixedCount = input.ReadInt32(), paintCount = input.ReadInt32();
                var pos = new Vector3[count];
                var normal = new Vector3[count];
                var uv = new Vector2[count];
                Vector3 XYZ() => new(input.ReadSingle(), input.ReadSingle(), input.ReadSingle());
                for (int v = 0; v < count; v++)
                {
                    pos[v] = XYZ();
                    normal[v] = XYZ();
                    uv[v] = new(input.ReadSingle(), input.ReadSingle());
                }
                var mesh = new Mesh {
                    name = part, indexFormat = count > ushort.MaxValue ? IndexFormat.UInt32 : IndexFormat.UInt16,
                    vertices = pos, normals = normal, uv = uv, subMeshCount = fixedCount > 0 && paintCount > 0 ? 2 : 1
                };
                void Triangles(int size, int sub)
                {
                    var indices = new int[size];
                    for (int j = 0; j < size; j++) indices[j] = input.ReadInt32();
                    mesh.SetTriangles(indices, sub);
                }
                if (fixedCount > 0) Triangles(fixedCount, 0);
                if (paintCount > 0) Triangles(paintCount, mesh.subMeshCount - 1);
                mesh.RecalculateTangents();
                mesh.Optimize();
                ctx.AddObjectToAsset(part, mesh);
                obj.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = obj.AddComponent<MeshRenderer>();
                if (glass)
                {
                    renderer.sharedMaterial = Window(ctx);
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                }
                else renderer.sharedMaterials = mesh.subMeshCount == 1 ? new[] { body } : new[] { body, body };
                if (paintCount > 0) painted.Add(renderer);
                if (name == "Pod") renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
            clip.EnsureQuaternionContinuity();
            ctx.AddObjectToAsset("Motion", clip);
            rig.painted = painted.ToArray();
            if (painted.Count != 0) rig.white = Finish(ctx, "象牙白", true);
        }

        static Material Finish(AssetImportContext ctx, string title, bool white)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = title, enableInstancing = true };
            void Map(string property, string file)
            {
                string path = Atlas + file + ".png";
                ctx.DependsOnArtifact(path);
                m.SetTexture(property, AssetDatabase.LoadAssetAtPath<Texture2D>(path));
            }
            Map("_BaseMap", "Foundry");
            Map("_MetallicGlossMap", "Alloy");
            Map("_BumpMap", "Grain");
            Map("_EmissionMap", "Signal");
            if (white) m.SetTextureOffset("_BaseMap", new Vector2(.25f, 0));
            bool pod = ctx.assetPath.EndsWith("/Pod.dwprop");
            if (ctx.assetPath.EndsWith("/CRT.dwprop")) m.SetColor("_BaseColor", new Color(.79f,.78f,.76f));
            m.SetFloat("_Smoothness", .97f);
            m.SetFloat("_BumpScale", .77f);
            m.SetColor("_EmissionColor", Color.white * (white ? 2.1f : pod ? 5.1f : 2.6f));
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            m.EnableKeyword("_EMISSION");
            m.EnableKeyword("_NORMALMAP");
            m.EnableKeyword("_METALLICSPECGLOSSMAP");
            ctx.AddObjectToAsset(white ? "White" : "Finish", m);
            return m;
        }

        static Material Window(AssetImportContext ctx)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "耐压玻璃" };
            m.SetColor("_BaseColor", new Color(.16f, .37f, .43f, .16f));
            m.SetFloat("_Smoothness", .88f);
            m.SetFloat("_Surface", 1);
            m.SetFloat("_ZWrite", 0);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
            ctx.AddObjectToAsset("WindowMaterial", m);
            return m;
        }
    }
}
