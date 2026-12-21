using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkWoods.EditorTools
{
    // 烘焙灰潮港二维大地图底图（覆盖 [-360..360] x [-430..360]，存入 Resources/HarbourMap.png）。
    public static class HarbourMapBaker
    {
        public const string OutputPath = "Assets/DarkWoods/OpenWorld/Resources/HarbourMap.png";

        [MenuItem("工具/灰潮港/烘焙二维地图底图")]
        public static string Bake()
        {
            var main = SceneManager.GetSceneByPath(HarbourRegionSplitter.ScenePath);
            if (!main.IsValid() || !main.isLoaded)
                main = EditorSceneManager.OpenScene(HarbourRegionSplitter.ScenePath, OpenSceneMode.Single);

            var cat = AssetDatabase.LoadAssetAtPath<HarbourRegionCatalog>(HarbourRegionSplitter.CatalogPath);
            var tempOpened = new List<Scene>();
            if (cat)
            {
                foreach (var e in cat.街区)
                {
                    if (string.IsNullOrEmpty(e.场景路径)) continue;
                    var s = SceneManager.GetSceneByPath(e.场景路径);
                    if (s.IsValid() && s.isLoaded) continue;
                    tempOpened.Add(EditorSceneManager.OpenScene(e.场景路径, OpenSceneMode.Additive));
                }
            }

            const int w = 1440, h = 1580; // 严格匹配 720m × 790m（每米 2 像素）
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            var camGo = new GameObject("MapBakeCamera");
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.useOcclusionCulling = false; // 正射地图包含高空视点不可见的街区
            cam.orthographicSize = HarbourMapUI.MapHeight * .5f; // 395m
            cam.aspect = HarbourMapUI.MapWidth / HarbourMapUI.MapHeight;
            cam.nearClipPlane = 1f;
            cam.farClipPlane = 600f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(.08f, .10f, .12f, 1f);
            cam.transform.SetPositionAndRotation(
                new Vector3((HarbourMapUI.MapMinX + HarbourMapUI.MapMaxX) * .5f, 320f, (HarbourMapUI.MapMinZ + HarbourMapUI.MapMaxZ) * .5f),
                Quaternion.Euler(90f, 0f, 0f));

            bool prevFog = RenderSettings.fog;
            RenderSettings.fog = false;
            var prevRt = RenderTexture.active;
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);

                // 轻度战术冷灰低饱和压暗处理，让红/黄任务圆圈与青色导航线清晰突出
                var px = tex.GetPixels32();
                for (int i = 0; i < px.Length; i++)
                {
                    var c = px[i];
                    float lum = (c.r * .299f + c.g * .587f + c.b * .114f) / 255f;
                    float r = Mathf.Lerp(lum, c.r / 255f, .38f) * .88f;
                    float g = Mathf.Lerp(lum, c.g / 255f, .38f) * .91f;
                    float b = Mathf.Lerp(lum, c.b / 255f, .38f) * .96f;
                    px[i] = new Color32((byte)Mathf.Clamp(r * 255, 0, 255), (byte)Mathf.Clamp(g * 255, 0, 255), (byte)Mathf.Clamp(b * 255, 0, 255), 255);
                }
                tex.SetPixels32(px);
                tex.Apply();

                string full = Path.Combine(Path.GetDirectoryName(Application.dataPath), OutputPath);
                Directory.CreateDirectory(Path.GetDirectoryName(full));
                File.WriteAllBytes(full, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
            }
            finally
            {
                RenderSettings.fog = prevFog;
                RenderTexture.active = prevRt;
                cam.targetTexture = null;
                Object.DestroyImmediate(camGo);
                rt.Release();
                Object.DestroyImmediate(rt);
                foreach (var s in tempOpened) EditorSceneManager.CloseScene(s, true);
            }

            AssetDatabase.ImportAsset(OutputPath, ImportAssetOptions.ForceUpdate);
            var imp = AssetImporter.GetAtPath(OutputPath) as TextureImporter;
            if (imp)
            {
                imp.textureType = TextureImporterType.Default;
                imp.sRGBTexture = true;
                imp.mipmapEnabled = false;
                imp.npotScale = TextureImporterNPOTScale.None; // 保留 1440 × 1580 像素，避免路面标线被重采样
                imp.maxTextureSize = 2048;
                imp.SaveAndReimport();
            }
            Debug.Log("[灰潮港] 二维地图底图烘焙完成：" + OutputPath);
            return OutputPath;
        }
    }
}
