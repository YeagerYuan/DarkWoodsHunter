using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DarkWoods
{
    // Batch entry only. Keep the source scene read-only, simulate in an unsaved scene.
    public static class RoadTrainingCheck
    {
        const string Session = "RD04.Test";
        const string Port = "Assets/DarkWoods/Game/Scenes/修普诺斯港.unity";
        const string Output = "Logs/RoadTrainingEvidence";
        static IEnumerator check;
        static double deadline;
        static int frame = -1;

        public static void Run()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("请使用隔离工作树批处理");
            Directory.CreateDirectory(Output);
            // Install reuses the authored prefabs and never rebakes existing scenes.
            var stage = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var source = EditorSceneManager.OpenScene(Port, OpenSceneMode.Additive);
            try
            {
                var roots = source.GetRootGameObjects();
                var boss = roots.SelectMany(g => g.GetComponentsInChildren<TrafficNexus>()).Single();
                var junction = Object.Instantiate(boss.transform.parent.gameObject);
                SceneManager.MoveGameObjectToScene(junction, stage);
                foreach (var script in junction.GetComponentsInChildren<MonoBehaviour>(true))
                    if (script && !(script is TrafficNexus)) script.enabled = false;

                Physics.SyncTransforms();
                var corridor = new Bounds(new Vector3(-29,1.1f,126), new Vector3(70,1.75f,49.9f));
                File.WriteAllLines(Output+"/overlap.tsv",roots.SelectMany(g=>g.GetComponentsInChildren<Collider>())
                    .Where(c=>c.enabled && !c.isTrigger && corridor.Intersects(c.bounds))
                    .Select(c=>AnimationUtility.CalculateTransformPath(c.transform,null)+"\t"+c.bounds.ToString("F2")));
            }
            finally { EditorSceneManager.CloseScene(source,true); }

            var container = new GameObject("04 · 隔离测试").transform;
            var roads = RoadTrainingBuilder.Install(container);
            Require(roads.SequenceEqual(RoadTrainingBuilder.Install(container)), "重复装配不增加实例");
            var arena = new GameObject("测试战场").AddComponent<Arena>();
            arena.library = AssetDatabase.LoadAssetAtPath<GameLibrary>("Assets/DarkWoods/Game/游戏资源.asset");
            arena.balance = AssetDatabase.LoadAssetAtPath<PlayerBalance>("Assets/DarkWoods/Game/Data/玩家全局数值.asset");
            arena.mode = Arena.Mode.极性战斗;
            arena.手工波次 = true;
            var sun = new GameObject("阴天").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(41,-38,0);
            sun.intensity = 1.35f;
            sun.shadows = LightShadows.Soft;
            SessionState.SetBool(Session,true);
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        static void Restore()
        {
            if (!SessionState.GetBool(Session,false)) return;
            SessionState.EraseBool(Session);
            deadline = EditorApplication.timeSinceStartup + 240;
            EditorApplication.update += Tick;
        }

        static void Tick()
        {
            try
            {
                if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException("道路测试超时");
                if (!EditorApplication.isPlaying || frame == Time.frameCount) return;
                frame = Time.frameCount;
                check ??= Play();
                if (check.MoveNext()) return;
                Debug.Log("RD04 PASS");
                EditorApplication.update -= Tick;
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                EditorApplication.update -= Tick;
                Debug.LogException(ex);
                EditorApplication.Exit(1);
            }
        }

        static void Require(bool result, string label)
        {
            if (!result) throw new InvalidOperationException("RD04 FAIL " + label);
            Debug.Log("RD04 OK " + label);
        }

        static void Capture(string id, Vector3 from, Vector3 target)
        {
            if(SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null)return;
            var camera = new GameObject("验收镜头").AddComponent<Camera>();
            camera.transform.SetPositionAndRotation(from, Quaternion.LookRotation(target-from));
            camera.fieldOfView = 62;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = RenderSettings.fogColor;
            var rt = RenderTexture.GetTemporary(1280,720,24);
            var prev = RenderTexture.active;
            var image = new Texture2D(1280,720,TextureFormat.RGB24,false);
            try
            {
                camera.targetTexture = rt;
                camera.Render();
                RenderTexture.active = rt;
                image.ReadPixels(new Rect(0,0,1280,720),0,0);
                image.Apply();
                File.WriteAllBytes(Output+"/"+id+".png",image.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = prev;
                camera.targetTexture = null;
                RenderTexture.ReleaseTemporary(rt);
                Object.Destroy(image);
                Object.Destroy(camera.gameObject);
            }
        }

        static void Shoot(Monster bike)
        {
            var point = bike.transform.Find("头部弱点");
            Require(point && point.TryGetComponent<SphereCollider>(out var weak) && weak.enabled &&
                !point.GetComponentInChildren<Renderer>(true), $"极性 {bike.polarity} 单车车头保留判定且无球体显示");
            var box = bike.GetComponent<BoxCollider>();
            var before = bike.health;
            bike.Hit(box,1-bike.polarity,1000,1);
            Require(bike.health == before,"异色无伤");
            bike.Hit(box,bike.polarity,1000,1);
            Require(bike.health == 0,"同色击破");
        }

        static IEnumerator Play()
        {
            yield return null;
            yield return null;
            Time.captureDeltaTime = .05f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.71f,.75f,.8f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(.52f,.61f,.64f);
            RenderSettings.fogDensity = .014f;
            var h = Hunter.Current;
            h.enabled = false; // deterministic held input, no keyboard or physical cursor required
            h.GetComponent<CharacterController>().enabled = false;
            h.health=1000;
            h.stamina=100;
            var boss = TrafficNexus.Instance;
            Require(boss && boss.enabled && !boss.Active && boss.街区战 && boss.灯面.Length==4,"T20 待机");
            float hp=boss.Health;
            var roads=Object.FindObjectsByType<RoadTraining>(FindObjectsSortMode.None).OrderBy(r=>r.编号).ToArray();
            Require(roads.Length==3,"三处训练");
            int signals=0;
            foreach(var r in roads)
            {
                Require(r.波次.Length==6 && r.波次.All(w=>w.红单车 || w.蓝单车 || w.汽车?.来车),r.编号+" 六波均有车辆");
                r.训练达成.AddListener(()=>signals++);
                foreach(var wave in r.波次)
                {
                    if (wave.汽车 == null || !wave.汽车.来车) continue;
                    var a=wave.汽车.来车.position;
                    var b=wave.汽车.回收.position;
                    Require(!Physics.BoxCast(a+Vector3.up*.8f,new Vector3(.96f,.62f,.1f),(b-a).normalized,
                        out var hit,Quaternion.LookRotation(b-a),Vector3.Distance(a,b),-1,QueryTriggerInteraction.Ignore),r.编号+" 车道净空"+(hit.collider ? " "+AnimationUtility.CalculateTransformPath(hit.transform,null)+" "+hit.point : "" ));
                }
            }

            var one=roads[0];
            h.transform.position=new Vector3(-15,.15f,109);
            h.guard=true;
            h.slot=0;
            one.BeginAttempt();
            for(int n=0;n<9;n++) yield return null;
            Require(one.Bikes.Count==1 && one.Bikes[0].GetComponentInChildren<NexusVehicleRig>(), "红单车绑定");
            Capture("RD01",new Vector3(-11,2.45f,108),new Vector3(-26,1.4f,109));
            var bike=one.Bikes[0];
            h.transform.position=bike.transform.position+bike.transform.forward;
            float life=h.health;
            int blocks=h.blocks;
            for(int n=0;n<45 && h.health==life;n++) yield return null;
            Require(h.health<life && h.blocks==blocks && one.Returns==0 && bike.health>0,"同色盾不能反弹单车");
            Shoot(bike);
            h.transform.position=new Vector3(-19,.15f,109);
            for (int i=1;i<6;i++)
            {
                while(one.WaveIndex<i) yield return null;
                yield return null;
                var wave=one.波次[i];
                int count=(wave.红单车?1:0)+(wave.蓝单车?1:0);
                Require(!one.Completed && signals==0 && one.Bikes.Count==count && one.Released==0 &&
                    one.Bikes.Count(b=>b.polarity==1)==(wave.蓝单车?1:0),$"RD01 第 {i+1} 波单车");
                if(i==3) Require(one.Bikes.All(b=>Vector3.Distance(h.transform.position,b.transform.position)>5),
                    "避开玩家占用的出生点");
                foreach(var b in one.Bikes) Shoot(b);
                if (i==2) h.transform.position=one.波次[3].红单车.position;
                if (i==3) h.transform.position=new Vector3(-19,.15f,109);
                yield return null;
                if (i<5) Require(one.Resting && one.WaveIndex==i,"清场后有间歇");
            }
            while(!one.Completed) yield return null;
            Require(signals==1 && one.WaveIndex==6,"RD01 单次完成");

            var two=roads[1];
            h.transform.position=new Vector3(-51,.15f,115);
            two.BeginAttempt();
            Require(two.NeedsParry,"等待来车时提示反弹");
            while(two.Released<1) yield return null;
            yield return null;
            Capture("RD02",new Vector3(-54.2f,2.3f,109),new Vector3(-56,1.2f,127));
            Require(two.NeedsParry,"预告中仍提示反弹");
            while(two.Released<2) yield return null;
            Require(two.Returns==0 && two.WaveIndex==0 && two.Bikes.Count==0,"漏车补发");
            var lane=two.波次[0].汽车;
            h.transform.position=lane.拦截.position;
            h.slot=1;
            h.guard=true;
            life=h.health;
            while(two.Car) yield return null;
            Require(h.health<life && two.Returns==0 && h.blocks==blocks,"异色盾失败");
            while(!two.Incoming) yield return null;
            h.slot=0;
            while(two.Car && Vector3.Distance(two.Car.position,h.transform.position)>4) yield return null;
            h.guard=false;
            h.Hit(1,0,Shot.领域,Vector3.forward);
            h.guard=true;
            life=h.health;
            while(two.Car) yield return null;
            Require(h.Broken && h.health<life && two.Returns==0,"破盾失败");
            while(two.Released<4 || h.Broken) yield return null;
            h.guard=true;
            h.stamina=100;
            float held=Time.time;
            while(two.Returns==0) yield return null;
            Require(Time.time-held>1 && h.blocks==blocks+1 && Mathf.Approximately(h.stamina,100-two.反弹配置.格挡消耗体力),
                "持续红盾反弹并消耗配置体力");
            for(int i=1;i<6;i++)
            {
                while(two.WaveIndex<i) yield return null;
                var wave=two.波次[i];
                h.slot=wave.蓝车?1:0;
                h.transform.position=wave.汽车.拦截.position;
                h.guard=true;
                while(two.Returns<=i) yield return null;
                Require(!two.NeedsParry && two.WaveIndex==i && two.Bikes.Count==0 && signals==1,
                    $"RD02 第 {i+1} 波同色反弹");
            }
            while(!two.Completed) yield return null;
            Require(two.Returns==6 && two.Released==9 && signals==2,"六次反弹和三次补发，RD02 单次完成");

            var three=roads[2];
            h.stamina=100;
            h.guard=true;
            h.slot=three.波次[0].蓝车?1:0;
            h.transform.position=three.波次[0].汽车.拦截.position;
            three.BeginAttempt();
            while(!three.Car) yield return null;
            var previous=three.Car;
            var oldBike=three.Bikes[0];
            three.CancelAttempt();
            yield return null;
            Require(!previous && !oldBike && !three.Incoming && three.Bikes.Count==0 && three.Returns==0 && !three.Running,"撤离回收");
            three.BeginAttempt();
            while(!three.Incoming) yield return null;
            Capture("RD03",new Vector3(-38,2.6f,142.8f),new Vector3(-17,1.1f,143));
            while(three.Returns<1 || three.Car) yield return null;
            Require(!three.NeedsParry && three.WaveIndex==0 && three.Bikes.Count==1 && signals==2,"反弹后仍等单车");
            Shoot(three.Bikes[0]);
            for(int i=1;i<6;i++)
            {
                while(three.WaveIndex<i) yield return null;
                yield return null;
                var wave=three.波次[i];
                bool mustReturn=wave.汽车?.来车;
                int before=three.Returns;
                int expected=(wave.红单车?1:0)+(wave.蓝单车?1:0);
                Require(three.Bikes.Count==expected && signals==2,$"RD03 第 {i+1} 波单车");
                foreach(var b in three.Bikes) Shoot(b);
                yield return null;
                if(!mustReturn)
                {
                    Require(three.Resting && !three.Car && three.Returns==before,"双单车清场后留出整备时间");
                    continue;
                }
                h.guard=true;
                h.slot=wave.蓝车?1:0;
                h.transform.position=wave.汽车.拦截.position;
                while(three.Returns==before) yield return null;
                Require(three.WaveIndex==i && signals==2,"先清单车仍需反弹");
            }
            while(!three.Completed) yield return null;
            Require(signals==3 && three.Returns==5 && three.Released==5,"混合车流六波，RD03 单次完成");
            Require(!boss.Active && !boss.Cleared && !boss.Shielded && boss.Health==hp && boss.PhaseIndex==0 &&
                boss.Reflected==0 && boss.HazardCount==0 && boss.Released==0,"T20 生命、阶段、护罩、车流和计数未变");
        }
    }
}
