using UnityEditor;
using UnityEngine;

namespace DarkWoods.EditorTools
{
    sealed class EndflowerUIArtImporter : AssetPostprocessor
    {
        const string Folder = "Assets/DarkWoods/Game/Resources/DarkWoodsUI/Art/";

        void OnPreprocessTexture()
        {
            if (string.IsNullOrEmpty(assetPath) || !assetPath.Replace('\\', '/').StartsWith(Folder))
                return;
            var imp = (TextureImporter)assetImporter;
            imp.textureType = TextureImporterType.Default;
            imp.sRGBTexture = true;
            imp.alphaSource = TextureImporterAlphaSource.FromInput;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.npotScale = TextureImporterNPOTScale.None;
            imp.filterMode = FilterMode.Bilinear;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.maxTextureSize = 1024;
        }
    }
}
