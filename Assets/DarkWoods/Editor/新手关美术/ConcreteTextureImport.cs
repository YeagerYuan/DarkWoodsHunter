using System;
using System.IO;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

// Only small recipe files are stored beside the Fab source. The imported arrays
// use platform texture compression and rebuild when a source or its settings change.
[ScriptedImporter(1, "dwhconcretearray")]
public sealed class ConcreteTextureImport : ScriptedImporter
{
    private const string Art = "Assets/DarkWoods/Art_新手关";
    private const string Fab = Art + "/Fab_仅限本项目";
    private const string Hdr = Art + "/HDRI/overcast_soil_2k.hdr";
    private static readonly string[] Layers =
    {
        Art + "/Textures/concrete_wall_008", Art + "/Textures/concrete_layers",
        Art + "/Textures/brushed_concrete_2", Art + "/Textures/dirty_concrete",
        Art + "/Textures/concrete_floor_damaged_01", Fab + "/Stained Concrete Floor",
        Art + "/Textures/concrete_moss"
    };
    private static readonly string[] Channels = { "Albedo", "Normal", "Mask" };

    public static Cubemap EnvironmentCube => Require<Cubemap>(Hdr);

    [MenuItem("工具/新手关美术/01 导入混凝土贴图和环境图")]
    public static void Prepare()
    {
        foreach (string channel in Channels)
        {
            foreach (string path in SourcePaths(channel))
                ConfigureSource(path, channel);

            string pathToArray = ArrayPath(channel);
            if (!File.Exists(pathToArray))
                File.WriteAllText(pathToArray, channel + "\n");
            if (AssetDatabase.LoadAssetAtPath<Texture2DArray>(pathToArray) == null)
                AssetDatabase.ImportAsset(pathToArray, ImportAssetOptions.ForceSynchronousImport);
            Require<Texture2DArray>(pathToArray);
        }

        TextureImporter sky = ImporterAt(Hdr);
        var settings = new TextureImporterSettings();
        sky.ReadTextureSettings(settings);
        if (sky.textureShape != TextureImporterShape.TextureCube ||
            sky.generateCubemap != TextureImporterGenerateCubemap.AutoCubemap ||
            settings.cubemapConvolution != TextureImporterCubemapConvolution.Specular ||
            sky.sRGBTexture || !sky.mipmapEnabled || sky.maxTextureSize != 512)
        {
            settings.textureShape = TextureImporterShape.TextureCube;
            settings.generateCubemap = TextureImporterGenerateCubemap.AutoCubemap;
            settings.cubemapConvolution = TextureImporterCubemapConvolution.Specular;
            sky.SetTextureSettings(settings);
            sky.sRGBTexture = false;
            sky.mipmapEnabled = true;
            // 2048 x 1024 latitude-longitude source, at most 512 pixels per face.
            sky.maxTextureSize = 512;
            sky.SaveAndReimport();
        }
        Require<Cubemap>(Hdr);
    }

    public static void Bind(Material material)
    {
        foreach (string channel in Channels)
        {
            string property = "_" + channel + "Array";
            if (!material.HasProperty(property))
                throw new InvalidOperationException("巨构混凝土材质缺少属性 " + property);
            material.SetTexture(property, Require<Texture2DArray>(ArrayPath(channel)));
        }
    }

    private static string ArrayPath(string channel) => Fab + "/" + channel + ".dwhconcretearray";

    private static string[] SourcePaths(string channel)
    {
        string suffix = "/" + channel + (channel == "Mask" ? ".png" : ".jpg");
        return Array.ConvertAll(Layers, layer => layer + suffix);
    }

    private static T Require<T>(string path) where T : UnityEngine.Object
    {
        T asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset == null)
            throw new InvalidDataException("第 1 批素材缺失或导入失败：" + path);
        return asset;
    }

    private static TextureImporter ImporterAt(string path)
    {
        if (AssetImporter.GetAtPath(path) is TextureImporter importer)
            return importer;
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        return AssetImporter.GetAtPath(path) as TextureImporter
               ?? throw new InvalidDataException("找不到贴图导入器：" + path);
    }

    private static void ConfigureSource(string path, string channel)
    {
        TextureImporter importer = ImporterAt(path);
        bool isNormal = channel == "Normal";
        bool isColor = channel == "Albedo";
        TextureImporterType type = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        TextureImporterFormat format = isNormal ? TextureImporterFormat.BC5 :
            isColor ? TextureImporterFormat.DXT1 : TextureImporterFormat.BC7;
        var desktop = importer.GetPlatformTextureSettings("Standalone");
        if (importer.textureType == type && importer.sRGBTexture == isColor &&
            !importer.flipGreenChannel && !importer.convertToNormalmap &&
            importer.isReadable && importer.mipmapEnabled && importer.maxTextureSize == 2048 &&
            importer.wrapMode == TextureWrapMode.Repeat && importer.filterMode == FilterMode.Trilinear &&
            desktop.overridden && desktop.format == format && desktop.maxTextureSize == 2048)
            return;

        // Readability is required only on the seven import dependencies. The shader
        // references the generated arrays, so the source Texture2Ds do not enter a build.
        importer.textureType = type;
        importer.sRGBTexture = isColor;
        importer.flipGreenChannel = false;
        importer.convertToNormalmap = false;
        importer.isReadable = true;
        importer.mipmapEnabled = true;
        importer.maxTextureSize = 2048;
        importer.wrapMode = TextureWrapMode.Repeat;
        importer.filterMode = FilterMode.Trilinear;
        desktop.overridden = true;
        desktop.maxTextureSize = 2048;
        desktop.format = format;
        importer.SetPlatformTextureSettings(desktop);
        importer.SaveAndReimport();
    }

    // Unity calls this before import scheduling, including a clean Library rebuild.
    private static string[] GatherDependenciesFromSourceFile(string path)
    {
        return SourcePaths(Path.GetFileNameWithoutExtension(path));
    }

    public override void OnImportAsset(AssetImportContext context)
    {
        string channel = Path.GetFileNameWithoutExtension(context.assetPath);
        if (Array.IndexOf(Channels, channel) < 0)
            throw new InvalidDataException("未知的混凝土纹理数组：" + context.assetPath);
        string[] sources = SourcePaths(channel);
        Texture2D first = Require<Texture2D>(sources[0]);
        var array = new Texture2DArray(first.width, first.height, sources.Length, first.format,
            first.mipmapCount, channel != "Albedo")
        {
            name = channel, wrapMode = TextureWrapMode.Repeat,
            filterMode = FilterMode.Trilinear, anisoLevel = 4
        };
        for (int slice = 0; slice < sources.Length; slice++)
        {
            Texture2D source = Require<Texture2D>(sources[slice]);
            if (!source.isReadable || source.width != first.width || source.height != first.height ||
                source.format != first.format || source.mipmapCount != first.mipmapCount)
                throw new InvalidDataException("纹理尺寸、格式、可读性或 Mipmap 不一致：" + sources[slice]);
            for (int mip = 0; mip < source.mipmapCount; mip++)
                array.SetPixelData(source.GetPixelData<byte>(mip), mip, slice);
        }
        // Serialize the populated CPU buffer (including its imported compressed mips).
        // A GPU-only copy would leave black layers when reopening the project.
        array.Apply(false, false);
        context.AddObjectToAsset("array", array);
        context.SetMainObject(array);
    }
}
