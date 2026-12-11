using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace DarkWoods.EditorTools
{
    public static class BatchMetalReview
    {
        [MenuItem("工具/新手关美术/06 核对 Metal 着色器与场景")]
        public static void Audit()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != BatchScene.Target || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("请在巨构版的编辑模式中检查。");
            var shader = Shader.Find("DarkWoods/MegaConcreteLit");
            var sub = ShaderUtil.GetShaderData(shader).GetSubshader(0);
            var lines = new List<string> { "Unity "+Application.unityVersion+" / "+SystemInfo.graphicsDeviceName+" / "+SystemInfo.graphicsDeviceType };
            int failures = 0;
            const string common = "_CLUSTER_LIGHT_LOOP _ADDITIONAL_LIGHTS _MAIN_LIGHT_SHADOWS_CASCADE _SHADOWS_SOFT_HIGH _SCREEN_SPACE_OCCLUSION _REFLECTION_PROBE_ATLAS _REFLECTION_PROBE_BOX_PROJECTION FOG_EXP2";
            for(int i=0;i<sub.PassCount;i++)
            {
                var pass=sub.GetPass(i);
                var configurations=pass.Name=="ForwardLit" ? new[]{
                    "", common+" PROBE_VOLUMES_L2 _DBUFFER_MRT3", common+" PROBE_VOLUMES_L1 _WRITE_RENDERING_LAYERS",
                    common+" PROBE_VOLUMES_L2 _ADDITIONAL_LIGHT_SHADOWS _LIGHT_LAYERS"
                } : pass.Name=="DepthNormals" ? new[]{"","_WRITE_RENDERING_LAYERS _GBUFFER_NORMALS_OCT"} : new[]{""};
                foreach(var keywords in configurations)
                foreach(var stage in new[]{ShaderType.Vertex, ShaderType.Fragment})
                {
                    var compiled=pass.CompileVariant(stage,keywords.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries),
                        ShaderCompilerPlatform.Metal,BuildTarget.StandaloneOSX);
                    lines.Add($"{pass.Name} / {stage} [{keywords}]  成功={compiled.Success}  消息={compiled.Messages.Length}");
                    if(!compiled.Success) failures++;
                    foreach(var m in compiled.Messages)
                    {
                        lines.Add($"  {m.severity} {m.file}:{m.line} {m.message}");
                        if(m.severity==ShaderCompilerMessageSeverity.Error || m.severity==ShaderCompilerMessageSeverity.Warning) failures++;
                    }
                }
            }
            var roots=scene.GetRootGameObjects();
            var renderers=roots.SelectMany(r=>r.GetComponentsInChildren<MeshRenderer>(true)).ToArray();
            var mat=AssetDatabase.LoadAssetAtPath<Material>("Assets/DarkWoods/Art_新手关/Materials/M_巨构混凝土.mat");
            var old=AssetDatabase.LoadAssetAtPath<Material>("Assets/DarkWoods/Game/Materials_巨构/M_粗混凝土.mat");
            var missing=renderers.Where(r=>r.enabled && r.gameObject.activeInHierarchy &&
                r.sharedMaterials.Any(m=>!m || !m.shader || !m.shader.isSupported || m.shader.name=="Hidden/InternalErrorShader")).ToArray();
            int used=renderers.Count(r=>r.sharedMaterials.Contains(mat)), previous=renderers.Count(r=>r.sharedMaterials.Contains(old));
            bool baked=BatchScene.ValidateBake();
            lines.Add($"展开 Prefab 后 MeshRenderer 总数 {renderers.Length}；当前混凝土 {used}；旧混凝土 {previous}；缺失或不支持材质 {missing.Length}；烘焙数据有效 {baked}");
            foreach(var r in missing) lines.Add("材质异常 "+r.name);
            if(used!=315||previous!=0||!baked||missing.Length>0) failures++;
            string dir="Logs/新手关美术/第1批";
            Directory.CreateDirectory(dir);
            File.WriteAllLines(Path.Combine(dir,"Metal与场景自检.txt"),lines);
            if(failures!=0) throw new InvalidOperationException("美术自检发现问题，请见 Metal与场景自检.txt");
            Debug.Log("[新手关美术] Metal 与场景核对通过。");
        }
    }
}
