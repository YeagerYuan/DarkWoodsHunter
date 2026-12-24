using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkWoods.EditorTools
{
    // 只处理 Tools/Blender/tripo_prop.py 的本地输出。导入、刷新和运行游戏均不发起云端任务。
    public static class TripoPropImporter
    {
        const string Root = "Assets/DarkWoods/Game/Prefabs";
        const string Library = Root + "/Tripo";

        public static string Import(string source, string name, float longestSideMeters, bool boxCollider = false)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new InvalidOperationException("请在编辑模式并且编译完成后导入。");
            if (string.IsNullOrEmpty(name) || !Regex.IsMatch(name, @"\A[\p{L}\p{Nd}_-]{1,80}\z"))
                throw new ArgumentException("道具名只能使用中英文、数字、下划线或短横线。");
            if (!float.IsFinite(longestSideMeters) || longestSideMeters <= 0)
                throw new ArgumentException("请提供以米为单位的最长边。");

            string folder = Library + "/" + name;
            if (Directory.Exists(folder) || File.Exists(folder) || File.Exists(folder + ".meta"))
                throw new IOException("已有同名资源，请更换道具名或版本号。" + folder);
            var rows = (JArray)JObject.Parse(File.ReadAllText(Path.Combine(source, "manifest.json")))["materials"];
            if (rows == null || rows.Count == 0) throw new InvalidDataException("缺少材质清单。");
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader || !shader.isSupported) throw new InvalidOperationException("当前工程无法使用 URP Lit。");

            if (!AssetDatabase.IsValidFolder(Library)) CreateFolder(Root, "Tripo");
            CreateFolder(Library, name);
            try
            {
                string fbx = Copy(source, folder, "Prop.fbx");
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
                if (!model) throw new InvalidDataException("无法导入 FBX。");
                var materials = new Dictionary<string, Material>();
                for (int i = 0; i < rows.Count; i++)
                {
                    string slot = $"M{i:D3}";
                    if ((string)rows[i]["name"] != slot) throw new InvalidDataException("材质槽编号不连续。");
                    materials.Add(slot, MakeMaterial(source, folder, slot, rows[i], shader));
                }
                string path = folder + "/" + name + ".prefab";
                BuildPrefab(model, materials, name, path, longestSideMeters, boxCollider);
                return path;
            }
            catch
            {
                // 只回滚本次新建的独立目录。
                AssetDatabase.DeleteAsset(folder);
                throw;
            }
        }

        static void CreateFolder(string parent, string name)
        {
            string guid = AssetDatabase.CreateFolder(parent, name);
            if (AssetDatabase.GUIDToAssetPath(guid) != parent + "/" + name)
                throw new IOException("无法创建道具目录。" + name);
        }

        static string Copy(string source, string folder, string file)
        {
            string path = folder + "/" + file;
            File.Copy(Path.Combine(source, file), path, false);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            return path;
        }

        static Material MakeMaterial(string source, string folder, string slot, JToken row, Shader shader)
        {
            Texture2D Map(string suffix, bool optional = true)
            {
                string file = slot + "_" + suffix + ".png";
                if (optional && !File.Exists(Path.Combine(source, file))) return null;
                string path = Copy(source, folder, file);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.textureType = suffix == "Normal" ? TextureImporterType.NormalMap : TextureImporterType.Default;
                importer.sRGBTexture = suffix == "BaseColor";
                importer.alphaIsTransparency = false;
                importer.SaveAndReimport();
                return AssetDatabase.LoadAssetAtPath<Texture2D>(path) ?? throw new InvalidDataException(file);
            }

            var albedo = Map("BaseColor", false);
            var normal = Map("Normal");
            var mask = Map("MetallicSmoothness");
            var c = row["color"].ToObject<float[]>();
            var mat = new Material(shader) { name = slot };
            mat.SetTexture("_BaseMap", albedo);
            mat.SetColor("_BaseColor", new Color(c[0], c[1], c[2], c[3]).gamma);
            mat.SetFloat("_Metallic", (float)row["metallic"]);
            mat.SetFloat("_Smoothness", (float)row["smoothness"]);
            if (normal)
            {
                mat.SetTexture("_BumpMap", normal);
                mat.SetFloat("_BumpScale", (float)row["normalScale"]);
                mat.EnableKeyword("_NORMALMAP");
            }
            if (mask)
            {
                mat.SetTexture("_MetallicGlossMap", mask);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            AssetDatabase.CreateAsset(mat, folder + "/" + slot + ".mat");
            return mat;
        }

        static void BuildPrefab(GameObject model, Dictionary<string, Material> materials, string name,
            string path, float meters, bool boxCollider)
        {
            var preview = EditorSceneManager.NewPreviewScene();
            try
            {
                var root = new GameObject(name);
                SceneManager.MoveGameObjectToScene(root, preview);
                var body = UnityEngine.Object.Instantiate(model, root.transform, false);
                body.name = "模型";
                var renderer = body.GetComponentsInChildren<MeshRenderer>(true).Single();
                var mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
                if (!mesh || mesh.vertexCount == 0 || mesh.subMeshCount != renderer.sharedMaterials.Length)
                    throw new InvalidDataException("模型的网格或材质槽无效。");
                renderer.sharedMaterials = renderer.sharedMaterials.Select(m => materials[m.name]).ToArray();

                var size = renderer.bounds.size;
                float largest = Mathf.Max(size.x, size.y, size.z);
                if (!float.IsFinite(largest) || largest <= 0) throw new InvalidDataException("网格尺寸无效。");
                body.transform.localScale *= meters / largest;
                var bounds = renderer.bounds;
                body.transform.localPosition -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
                if (boxCollider)
                {
                    var box = root.AddComponent<BoxCollider>();
                    box.center = renderer.bounds.center;
                    box.size = renderer.bounds.size;
                }
                if (!PrefabUtility.SaveAsPrefabAsset(root, path)) throw new IOException("预制体保存失败。" + path);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(preview);
            }
        }
    }
}
