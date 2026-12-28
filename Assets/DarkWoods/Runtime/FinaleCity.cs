using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace DarkWoods
{
    // The director splices in the tank room at CutInside. Every animation is evaluated
    // on this clock, including the falling tower, so pausing and frame stepping agree.
    internal sealed partial class FinaleCity
    {
        public const float CutInside = 6.3f;
        public float Duration => 20f;

        readonly Scene port;
        readonly Camera camera;
        readonly GameObject stage;
        readonly List<Object> resources = new();
        readonly System.Random random = new(72341);
        readonly float fog, far, fov;
        readonly bool occlusion;
        readonly CameraClearFlags clear;
        readonly DepthOfField lens;
        readonly ColorAdjustments grade;
        GameObject beacon;
        readonly List<GameObject> offstage = new();
        float previous = -1;

        public FinaleCity(Scene port, Camera camera)
        {
            this.port = port;
            this.camera = camera;
            fog = RenderSettings.fogDensity;
            far = camera.farClipPlane;
            fov = camera.fieldOfView;
            clear = camera.clearFlags;
            occlusion = camera.useOcclusionCulling;
            stage = new GameObject("终幕 · 港区外景");
            SceneManager.MoveGameObjectToScene(stage, port);

            var volume = stage.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 2000;
            var profile = Own(ScriptableObject.CreateInstance<VolumeProfile>());
            volume.sharedProfile = profile;
            Own(profile.Add<Tonemapping>()).mode.Override(TonemappingMode.ACES);
            var bloom = Own(profile.Add<Bloom>());
            bloom.intensity.Override(.32f);
            bloom.clamp.Override(7);
            bloom.threshold.Override(1.1f);
            var vignette = Own(profile.Add<Vignette>());
            vignette.intensity.Override(.26f);
            vignette.smoothness.Override(.48f);
            grade = Own(profile.Add<ColorAdjustments>());
            grade.contrast.Override(12);
            grade.colorFilter.Override(new Color(.925f, .97f, 1));
            grade.saturation.Override(-11);
            lens = Own(profile.Add<DepthOfField>());
            lens.aperture.Override(2.8f);
            lens.focalLength.Override(55);
            lens.bladeCount.Override(8);

            void Hide(Transform prop)
            {
                if (!prop || !prop.gameObject.activeSelf) return;
                offstage.Add(prop.gameObject);
                prop.gameObject.SetActive(false);
            }
            foreach (var root in port.GetRootGameObjects())
            {
                if (root.name == "首领信物 · 掉落点") Hide(root.transform);
                var tower = root.transform.Find("21  修普诺斯塔体/实景/塔身");
                if (!tower) continue;
                var lamp = tower.parent.Find("引导照明/航空灯");
                if (lamp && lamp.gameObject.activeSelf) beacon = lamp.gameObject;
                Hide(root.transform.Find("25  交通中枢 · 十车道路口/交通中枢怪"));
                BreakTower(tower);
            }
            BuildBlasts();
            BuildPatrol();
            SetVisible(true);
        }

        T Own<T>(T resource) where T : Object
        {
            resources.Add(resource);
            return resource;
        }

        GameObject Child(string name)
        {
            var child = new GameObject(name);
            child.transform.SetParent(stage.transform, false);
            return child;
        }

        Light Point(Vector3 position, Color color, float radius)
        {
            var light = Child("反射光").AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.range = radius;
            light.transform.position = position;
            light.intensity = 0;
            return light;
        }

        float Range(float lo, float hi) => Mathf.Lerp(lo, hi, (float)random.NextDouble());

        static float Ease(float a, float b, float t) =>
            Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, t));

        public void SetVisible(bool visible)
        {
            if (stage) stage.SetActive(visible);
            // The director reactivates the original scene roots after the tank-room
            // insert. Pickups and dormant encounters stay off camera on both passes.
            if (visible)
                foreach (var prop in offstage) if (prop) prop.SetActive(false);
            if (SceneManager.GetActiveScene() == port)
                RenderSettings.fogDensity = visible ? .00194f : fog;
            if (!camera) return;
            camera.useOcclusionCulling = !visible && occlusion;
            camera.farClipPlane = visible ? 900 : far;
            camera.clearFlags = visible ? CameraClearFlags.Skybox : clear;
            if (!visible) camera.fieldOfView = fov;
        }

        public void Dispose()
        {
            SetVisible(false);
            if (beacon) beacon.SetActive(true);
            foreach (var prop in offstage) if (prop) prop.SetActive(true);
            foreach (var item in originals) if (item) item.enabled = true;
            if (stage) Object.Destroy(stage);
            foreach (var resource in resources) if (resource) Object.Destroy(resource);
            resources.Clear();
        }

        public void Sample(float seconds)
        {
            float t = Mathf.Clamp(seconds, 0, Duration);
            if (beacon) beacon.SetActive(t < 3.12f);
            Collapse(t);
            Patrol(t);
            float kick = Blast(t, previous);
            previous = t;

            // Cross the action axis once, on the cut to the scanner. From this point
            // we see the tower's fire reflected back at us, then the green wave.
            Vector3 from, to;
            float zoom, focus = 0, roll = 0;
            if (t < 2.89f)
            {
                // Highest point 229 m. Keep both slab crowns in silhouette.
                from = Vector3.Lerp(new(162, 31, 51), new(126, 38, 62), t / 2.89f);
                to = new(-14, 108 + t * 1.3f, 339);
                zoom = 55;
            }
            else if (t < CutInside)
            {
                float k = (t - 2.89f) / (CutInside - 2.89f);
                from = Vector3.Lerp(new(-109, 46, 134), new(-143, 70, 119), k);
                to = new(4, 110 - 49 * Ease(3.68f, 6.8f, t), 335);
                zoom = 63 - 13 * k;
                roll = -1.7f * (1 - k);
            }
            else if (t < 8.7f)
            {
                float k = (t - CutInside) / 2.4f;
                from = Vector3.Lerp(new(5.9f, 1.33f, 212.85f), new(7.98f, 1.96f, 213.47f), k);
                to = Vector3.Lerp(new(6.5f, 2.56f, 217), new(7, 2.95f, 218), k);
                zoom = 49;
            }
            else if (t < 11.12f)
            {
                float k = (t - 8.7f) / 2.42f;
                var eye = drones[0].optics.镜组.transform.position;
                from = eye + Vector3.Lerp(new(.59f, -.22f, 1.28f), new(-.1f, .035f, .89f), k);
                to = eye + new Vector3(-.062f * (1 - k), -.016f, 0);
                zoom = 36;
                focus = Vector3.Distance(from, eye) - .038f;
            }
            else if (t < 13.4f)
            {
                float k = (t - 11.12f) / 2.28f;
                from = Vector3.Lerp(new(8.6f, 2.35f, 224.7f), new(4.7f, 3.17f, 228), k);
                to = new(5.8f, 2.86f, 215.5f);
                zoom = 34;
            }
            else if (t < 15.42f)
            {
                // The faded customs sign above the junction.
                float k = (t - 13.4f) / 2.02f;
                from = Vector3.Lerp(new(-26, 8.4f, 198), new(-28, 9.85f, 202), k);
                to = new(-48.35f, 10.07f, 206.45f);
                zoom = 29;
                focus = Vector3.Distance(from, to);
            }
            else if (t < 17.61f)
            {
                // Through the rusted dock crane to the ship and the flooded skyline.
                float k = (t - 15.42f) / 2.19f;
                from = Vector3.Lerp(new(56, 14.6f, 11), new(57, 16.1f, 6), k);
                to = new(95, 8.8f, -20);
                zoom = 36;
            }
            else
            {
                // End on the negative space above the city where the tower used to be.
                float k = (t - 17.61f) / (Duration - 17.61f);
                from = Vector3.Lerp(new(26, 32, 82), new(14, 44, 64), k);
                to = new(0, 19, 265);
                zoom = 37;
            }

            grade.postExposure.Override(-.65f + .14f * kick);
            lens.mode.Override(focus > 0 ? DepthOfFieldMode.Bokeh : DepthOfFieldMode.Off);
            if (focus > 0) lens.focusDistance.Override(focus);
            camera.fieldOfView = zoom;
            var shake = Quaternion.Euler(kick * .76f * Mathf.Sin(49 * t),
                kick * .69f * Mathf.Sin(35 * t), roll + kick * .83f * Mathf.Sin(40 * t));
            camera.transform.SetPositionAndRotation(from, Quaternion.LookRotation(to - from) * shake);
        }

        sealed class Drone
        {
            internal PatrolOptics optics;
            internal Vector3 start;
            internal float yaw, delay;
            internal Light bounce;
        }

        readonly List<Drone> drones = new();
        readonly MaterialPropertyBlock iris = new();
        static readonly int Tint = Shader.PropertyToID("_BaseColor");
        static readonly int Emission = Shader.PropertyToID("_EmissionColor");

        Material redRim;
        void BuildPatrol()
        {
            var body = Resources.Load<GameObject>("PortArt/R01");
            void Add(float x, float y, float z, float yaw, float delay)
            {
                var go = Object.Instantiate(body, stage.transform);
                var optics = go.GetComponent<PatrolOptics>();
                optics.enabled = false;
                optics.推进台.Find("AttackBeacon").gameObject.SetActive(false);
                bool close = drones.Count < 4;
                if (close) go.GetComponent<LODGroup>().ForceLOD(0);
                // Tint only the metal inlay on the hero units, leaving the enamel
                // undisturbed. The reverse angles can read the alert through the rim.
                if (close)
                {
                    foreach (var panel in go.GetComponentsInChildren<MeshRenderer>())
                    {
                        var mats = panel.sharedMaterials;
                        for (int j = 0; j < mats.Length; j++)
                        {
                            if (!mats[j] || mats[j].name != "Air_Rim") continue;
                            if (!redRim)
                            {
                                redRim = Own(new Material(mats[j]));
                                redRim.EnableKeyword("_EMISSION");
                            }
                            mats[j] = redRim;
                        }
                        panel.sharedMaterials = mats;
                    }
                }
                drones.Add(new Drone
                {
                    optics = optics, start = new(x, y, z), yaw = yaw, delay = delay,
                    bounce = close ? Point(default, Color.red, 2.3f) : null
                });
            }
            // Leave a gap on axis so the camera can pass between the two front ranks.
            Add(7, 1.97f, 216, -155, 0);
            Add(4.66f, 1.73f, 217.2f, 143, .22f);
            Add(9.71f, 2.45f, 218.2f, -109, .43f);
            Add(5.44f, 3.03f, 219.8f, 115, .72f);
            // Stagger the rear ranks in height and in response time.
            for (int i = 0; i < 20; i++)
            {
                float x = (i % 7) * 3.12f - 3.8f + (i / 7) * .73f;
                float y = (i % 2 == 0 ? 1.37f : 3.62f) + .58f * Mathf.Sin(i * 2.4f);
                Add(x, y, 211.75f - (i / 7) * 4 + .53f * Mathf.Cos(i),
                    (i % 2 == 0 ? 1 : -1) * Range(90,176), .44f + i * .069f);
            }
        }

        void Patrol(float t)
        {
            if (redRim) redRim.SetColor(Emission, new Color(1.78f,.013f,.007f) * (1 - Ease(9.96f,10.54f,t)));
            foreach (var drone in drones)
            {
                var optics = drone.optics;
                float phase = t - drone.delay;
                float turn = Ease(6.52f, 7.71f, t - Mathf.Min(.84f,drone.delay));
                float pulse = Ease(9.85f, 10.08f, phase) - Ease(10.13f, 10.37f, phase);
                float tilt = .34f * Mathf.Sin(phase * 3);
                var at = drone.start + Vector3.up * (.29f * turn + .08f * Mathf.Sin(phase * 3));
                var aim = Quaternion.LookRotation(new Vector3(0, 24, 340) - at);
                optics.transform.SetPositionAndRotation(at, aim * Quaternion.Euler(tilt,
                    drone.yaw * (1 - turn), 8 * Mathf.Sin(turn * Mathf.PI) + tilt));
                float lid = pulse * optics.闭合角度;
                optics.左滑盖.localRotation = Quaternion.Euler(0, lid, 0);
                optics.右滑盖.localRotation = Quaternion.Euler(0, -lid, 0);
                optics.推进台.localRotation = Quaternion.Euler(tilt * 4, 0, tilt * 5);
                var color = phase < 10.1f ? new Color(1, .018f, .006f) : new Color(.016f, 1, .28f);
                float glint = Ease(10.14f, 10.32f, phase) - Ease(10.32f, 10.74f, phase);
                iris.SetColor(Tint, color * ((drone.bounce ? 1 : 1.65f) + .52f * glint));
                iris.SetColor(Emission, color * (5.4f - 4 * pulse));
                optics.镜组.SetPropertyBlock(iris);
                if (!drone.bounce) continue;
                drone.bounce.transform.position = optics.镜组.transform.position + optics.transform.forward * .43f;
                drone.bounce.color = color;
                drone.bounce.intensity = (1 - .93f * pulse) * (phase < 10.1f ? 1.06f : .24f);
            }
        }
    }
}
