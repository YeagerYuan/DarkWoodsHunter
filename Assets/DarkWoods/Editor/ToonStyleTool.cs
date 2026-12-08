using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace DarkWoods.EditorTools
{
    public static class ToonStyleTool
    {
        const string ToonShaderName = "DarkWoods/Toon Surface";
        const string UrpLitName = "Universal Render Pipeline/Lit";

        [MenuItem("工具/渲染风格/应用全项目三渲二风格", false, 50)]
        public static void ApplyProjectToonStyle()
        {
            var toon = Shader.Find(ToonShaderName);
            if (!toon)
            {
                Debug.LogError("未找到着色器: " + ToonShaderName);
                return;
            }

            int converted = 0;
            string[] roots = { "Assets/DarkWoods/Game/Materials", "Assets/Art" };
            foreach (string root in roots)
            {
                if (!AssetDatabase.IsValidFolder(root)) continue;
                foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { root }))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (!mat || !mat.shader) continue;
                    string sh = mat.shader.name;
                    bool isUrpStandard = sh == UrpLitName || sh == "Universal Render Pipeline/Simple Lit" || sh == "Standard";
                    bool alreadyToon = sh == ToonShaderName;
                    if (!isUrpStandard && !alreadyToon) continue;

                    // Keep transparent, skybox, and glass materials untouched.
                    if (mat.HasProperty("_Surface") && mat.GetFloat("_Surface") > 0.5f) continue;
                    if (mat.renderQueue >= 2900) continue;
                    string lower = path.ToLowerInvariant();
                    if (lower.Contains("sky") || lower.Contains("glass") || lower.Contains("decal") || lower.Contains("vfx")) continue;

                    Texture baseMap = mat.HasProperty("_BaseMap") ? mat.GetTexture("_BaseMap") :
                        mat.HasProperty("_MainTex") ? mat.GetTexture("_MainTex") : null;
                    Vector2 baseScale = mat.HasProperty("_BaseMap") ? mat.GetTextureScale("_BaseMap") : Vector2.one;
                    Vector2 baseOffset = mat.HasProperty("_BaseMap") ? mat.GetTextureOffset("_BaseMap") : Vector2.zero;
                    Color baseColor = mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor") :
                        mat.HasProperty("_Color") ? mat.GetColor("_Color") : Color.white;
                    Texture bumpMap = mat.HasProperty("_BumpMap") ? mat.GetTexture("_BumpMap") : null;
                    float bumpScale = mat.HasProperty("_BumpScale") ? mat.GetFloat("_BumpScale") : 1f;
                    float metallic = mat.HasProperty("_Metallic") ? mat.GetFloat("_Metallic") : 0.1f;
                    float smoothness = mat.HasProperty("_Smoothness") ? mat.GetFloat("_Smoothness") : 0.45f;
                    Color emission = Color.black;
                    if (mat.HasProperty("_EmissionColor") && (alreadyToon || mat.IsKeywordEnabled("_EMISSION")))
                        emission = mat.GetColor("_EmissionColor");

                    Undo.RecordObject(mat, "应用三渲二材质");
                    mat.shader = toon;
                    mat.SetTexture("_BaseMap", baseMap);
                    mat.SetTextureScale("_BaseMap", baseScale);
                    mat.SetTextureOffset("_BaseMap", baseOffset);
                    mat.SetColor("_BaseColor", baseColor);
                    mat.SetColor("_ShadowTint", new Color(0.46f, 0.50f, 0.64f, 1f));
                    mat.SetFloat("_ShadowStep", 0.42f);
                    mat.SetFloat("_ShadowFeather", 0.04f);
                    mat.SetFloat("_MidBand", 0.35f);
                    if (bumpMap)
                    {
                        mat.SetTexture("_BumpMap", bumpMap);
                        mat.SetFloat("_BumpScale", bumpScale);
                        mat.EnableKeyword("_NORMALMAP");
                    }
                    else
                    {
                        mat.DisableKeyword("_NORMALMAP");
                    }
                    mat.SetFloat("_Metallic", metallic);
                    mat.SetFloat("_Smoothness", smoothness);
                    mat.SetColor("_SpecColor", Color.white);
                    mat.SetFloat("_SpecStep", 0.86f);
                    mat.SetColor("_RimColor", new Color(0.76f, 0.88f, 1f, 1f));
                    mat.SetFloat("_RimPower", 3.2f);
                    mat.SetFloat("_RimStrength", 0.34f);
                    mat.SetColor("_OutlineColor", new Color(0.04f, 0.05f, 0.08f, 1f));
                    bool environment = lower.Contains("floor") || lower.Contains("wall") || lower.Contains("grid") || lower.Contains("ground") || lower.Contains("blockkit");
                    mat.SetFloat("_OutlineWidth", environment ? 0.002f : 0.0045f);
                    mat.SetColor("_EmissionColor", emission);

                    EditorUtility.SetDirty(mat);
                    converted++;
                }
            }

            InstallOutlineFeature(true);
            AssetDatabase.SaveAssets();
            Debug.Log($"DARKWOODS_TOON_APPLIED: 已将 {converted} 个材质切换为三渲二风格 ({ToonShaderName})，并已启用全屏三渲二轮廓描边。");
        }

        static void InstallOutlineFeature(bool enable)
        {
            const string matPath = "Assets/DarkWoods/Game/Materials/Toon/M_ToonPostOutline.mat";
            var outlineShader = Shader.Find("DarkWoods/Toon Post Outline");
            Material mat = null;
            if (outlineShader)
            {
                if (!AssetDatabase.IsValidFolder("Assets/DarkWoods/Game/Materials/Toon"))
                    AssetDatabase.CreateFolder("Assets/DarkWoods/Game/Materials", "Toon");
                mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (!mat)
                {
                    mat = new Material(outlineShader);
                    AssetDatabase.CreateAsset(mat, matPath);
                }
                else
                {
                    mat.shader = outlineShader;
                }
                mat.SetColor("_OutlineColor", new Color(0.04f, 0.05f, 0.08f, 1f));
                mat.SetFloat("_OutlineStrength", 0.72f);
                mat.SetFloat("_Thickness", 1.0f);
                mat.SetFloat("_DepthThreshold", 0.22f);
                mat.SetFloat("_NormalThreshold", 0.55f);
                mat.SetFloat("_CelPosterize", 0.20f);
                mat.SetFloat("_CelSteps", 5.0f);
                EditorUtility.SetDirty(mat);
            }

            foreach (string rendererPath in new[] { "Assets/Settings/PC_Renderer.asset", "Assets/Settings/Mobile_Renderer.asset" })
            {
                var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
                if (!renderer) continue;
                var feature = renderer.rendererFeatures.OfType<FullScreenPassRendererFeature>()
                    .FirstOrDefault(f => f && f.name == "DarkWoodsToonOutline");
                if (!feature && enable && mat)
                {
                    feature = ScriptableObject.CreateInstance<FullScreenPassRendererFeature>();
                    feature.name = "DarkWoodsToonOutline";
                    AssetDatabase.AddObjectToAsset(feature, renderer);
                    renderer.rendererFeatures.Add(feature);
                }
                if (feature)
                {
                    if (mat) feature.passMaterial = mat;
                    feature.passIndex = 0;
                    feature.injectionPoint = FullScreenPassRendererFeature.InjectionPoint.BeforeRenderingPostProcessing;
                    feature.fetchColorBuffer = true;
                    feature.requirements = ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Normal | ScriptableRenderPassInput.Color;
                    feature.SetActive(enable);
                    EditorUtility.SetDirty(feature);
                    renderer.SetDirty();
                    EditorUtility.SetDirty(renderer);
                }
            }
        }

        [MenuItem("工具/渲染风格/恢复标准 URP Lit 材质", false, 51)]
        public static void RestoreUrpLit()
        {
            var lit = Shader.Find(UrpLitName);
            if (!lit) return;
            int restored = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets/DarkWoods/Game/Materials", "Assets/Art" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!mat || !mat.shader || mat.shader.name != ToonShaderName) continue;
                Undo.RecordObject(mat, "恢复 URP Lit");
                mat.shader = lit;
                EditorUtility.SetDirty(mat);
                restored++;
            }
            InstallOutlineFeature(false);
            AssetDatabase.SaveAssets();
            Debug.Log($"已恢复 {restored} 个材质为 URP Lit，并关闭全屏三渲二轮廓描边。");
        }
    }
}
