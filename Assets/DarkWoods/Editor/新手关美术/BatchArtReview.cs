using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Unity.Profiling;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkWoods.EditorTools
{
    [InitializeOnLoad]
    public static class BatchArtReview
    {
        const string ScenePath = "Assets/DarkWoods/Game/Scenes/新手教程关_巨构版.unity";
        const string Pending = "DarkWoods.BatchOne.PlayCapture";
        const string ReviewDir = "Logs/新手关美术/第1批";
        const string BaselineDir = "Temp/新手关美术对照";
        const string MaterialPath = "Assets/DarkWoods/Art_新手关/Materials/M_巨构混凝土.mat";
        const int SampleFrames = 100;

        static readonly (string name, Vector3 eye, Vector3 aim, bool measure)[] Views =
        {
            ("01_出生房",new Vector3(.5f,1.55f,-11.5f),new Vector3(.2f,9,13),true),
            ("02_断桥",new Vector3(3.2f,5.15f,56.5f),new Vector3(7,9,106),false),
            ("03_记忆殿",new Vector3(91.2f,19.45f,121.6f),new Vector3(108,24.5f,121.55f),false),
            ("04_竞技场入口",new Vector3(100.5f,-21.48f,112.5f),new Vector3(123,-16,104),true),
            ("05_方塔底部",new Vector3(187.6f,-9.6f,106.6f),new Vector3(205,12,110),false),
            ("06_红蓝机关核对",new Vector3(8.5f,6.6f,113.2f),new Vector3(17,5,120.5f),false),
            ("07_蓝色按钮核对",new Vector3(2.2f,1.75f,131.8f),new Vector3(2,1.82f,134.75f),false),
        };

        static BatchArtReview()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetString(Pending,"") != "")
                    EditorApplication.update += StartWhenReady;
                if (state == PlayModeStateChange.EnteredEditMode)
                {
                    EditorApplication.update -= StartWhenReady;
                    SessionState.EraseString(Pending);
                }
            };
        }

        [MenuItem("工具/新手关美术/04 重新输出巨构预览")]
        static void Preview()
        {
            RequireTarget();
            EditorApplication.ExecuteMenuItem("工具/巨构重构/2 输出预览截图");
        }

        static void RequireTarget()
        {
            if (SceneManager.GetActiveScene().path != ScenePath || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("请先在编辑模式打开新手教程关_巨构版。");
        }

        [MenuItem("工具/新手关美术/05 游戏相机截图与性能采样")]
        public static void Review()
        {
            RequireTarget();
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            bool applied = mat && SceneManager.GetActiveScene().GetRootGameObjects()
                .SelectMany(r => r.GetComponentsInChildren<MeshRenderer>(true)).Any(r => r.sharedMaterials.Contains(mat));
            SessionState.SetString(Pending, applied ? ReviewDir : BaselineDir);
            EditorApplication.EnterPlaymode();
        }

        static void StartWhenReady()
        {
            if (!EditorApplication.isPlaying || !Camera.main) return;
            var player = Camera.main.GetComponentInParent<Hunter>();
            if (!player || player.eye != Camera.main) return;
            EditorApplication.update -= StartWhenReady;
            EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")).Focus();
            player.StartCoroutine(Capture(player, SessionState.GetString(Pending,ReviewDir)));
        }

        static void Pose(Hunter player, Vector3 eye, Quaternion look)
        {
            var camera = player.eye.transform;
            player.transform.rotation = Quaternion.Euler(0, look.eulerAngles.y, 0);
            player.transform.position += eye - camera.position;
            camera.rotation = look;
        }

        static string Median(List<double> values)
        {
            if (values.Count == 0) return "N/A";
            values.Sort();
            return values[values.Count/2].ToString("0.0",CultureInfo.InvariantCulture);
        }

        static IEnumerator Capture(Hunter player, string output)
        {
            Directory.CreateDirectory(output);
            var lines = new List<string>{
                "GPU: "+SystemInfo.graphicsDeviceName+" / "+SystemInfo.graphicsDeviceType+"；Unity "+Application.unityVersion,
                $"VSync {QualitySettings.vSyncCount}；targetFrameRate {Application.targetFrameRate}；每站预热至少 2 秒，性能点取连续 "+SampleFrames+" 帧",
                "位置\t平均FPS\t平均帧时ms\tBatches中位数\tSetPass中位数\t主线程ms中位数\t渲染线程ms中位数\tGPU_ms中位数"
            };
            var gameFrame = new WaitForEndOfFrame();
            var timings = new FrameTiming[1];
            using (var mainThread = ProfilerRecorder.StartNew(ProfilerCategory.Internal,"Main Thread"))
            using (var renderThread = ProfilerRecorder.StartNew(ProfilerCategory.Internal,"Render Thread"))
            {
                foreach (var v in Views)
                {
                    var rotation = Quaternion.LookRotation(v.aim-v.eye);
                    var end = Time.realtimeSinceStartupAsDouble+2.0;
                    int warmCount=0;
                    do {
                        yield return null;
                        Pose(player,v.eye,rotation);
                        warmCount++;
                    } while (warmCount<24 || Time.realtimeSinceStartupAsDouble<end);

                    if (v.measure)
                    {
                        var batches=new List<double>(); var passes=new List<double>();
                        var main=new List<double>(); var render=new List<double>(); var gpu=new List<double>();
                        yield return gameFrame;
                        var start = Time.realtimeSinceStartupAsDouble;
                        for (int f=0;f<SampleFrames;f++)
                        {
                            yield return null;
                            Pose(player,v.eye,rotation);
                            yield return gameFrame;
                            batches.Add(UnityStats.batches);
                            passes.Add(UnityStats.setPassCalls);
                            if (mainThread.Valid && mainThread.LastValue>0) main.Add(mainThread.LastValue*1e-6);
                            if (renderThread.Valid && renderThread.LastValue>0) render.Add(renderThread.LastValue*1e-6);
                            if (FrameTimingManager.IsFeatureEnabled())
                            {
                                FrameTimingManager.CaptureFrameTimings();
                                if(FrameTimingManager.GetLatestTimings(1,timings)>0 && timings[0].gpuFrameTime>0)
                                    gpu.Add(timings[0].gpuFrameTime);
                            }
                        }
                        double time=Time.realtimeSinceStartupAsDouble-start;
                        lines.Add(string.Join("\t",v.name,(SampleFrames/time).ToString("F1",CultureInfo.InvariantCulture),
                            (1000*time/SampleFrames).ToString("F1",CultureInfo.InvariantCulture),
                            Median(batches),Median(passes),Median(main),Median(render),Median(gpu)));
                    }
                    yield return gameFrame;
                    var image = ScreenCapture.CaptureScreenshotAsTexture();
                    try {
                        if (v.name == Views[0].name) lines.Insert(1,$"Game View {image.width}x{image.height}");
                        File.WriteAllBytes(Path.Combine(output,v.name+".png"), image.EncodeToPNG());
                    }
                    finally { UnityEngine.Object.Destroy(image); }
                }
            }
            File.WriteAllLines(Path.Combine(output,"性能.tsv"),lines);
            Debug.Log("[新手关美术] 游戏画面及性能记录已输出 "+Path.GetFullPath(output));
            EditorApplication.delayCall += () => EditorApplication.ExitPlaymode();
        }
    }
}
