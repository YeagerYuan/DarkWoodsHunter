using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DarkWoods
{
    // 利维坦遭遇临时天气。每次入场保存场景自己的天气，退场或卸载时交还。
    [DisallowMultipleComponent, AddComponentMenu("")]
    internal sealed class LeviathanStorm : MonoBehaviour
    {
        const string Folder="DarkWoodsVFX/LeviathanStorm";
        static readonly int Storm=Shader.PropertyToID("_Squall");
        static readonly int Lightning=Shader.PropertyToID("_Lightning");
        readonly List<Object> owned=new();
        readonly List<Material> materials=new();
        readonly List<MeshRenderer> layers=new();
        readonly List<LineRenderer> hoops=new();
        readonly List<Light> lanterns=new();
        Material oldSky, sky;
        Texture2D noise;
        Camera eye;
        CameraClearFlags clearFlags;
        bool offshore;
        MeshRenderer flatSea;
        float previousClip, stormClip;
        Light sun;
        Quaternion sunAngle;
        float sunPower, density, reflection, age;
        Color sunTint, fogTint, zenith, horizon, ground;
        Transform field;
        Bounds deck;
        bool applied;
        Volume volume;
        bool weather;
        bool controlled;
        readonly System.Random thunder=new(122929);
        float squall, strikeIn=5.2f;
        Vector4 flash;

        public void ArrivalWeather(float progress,float seconds,float scale)
        {
            controlled=progress<1;
            age=1.65f*progress;
            Set(progress);
        }

        public static LeviathanStorm StartFor(Leviathan boss)
        {
            if(!boss)return null;
            var go=new GameObject("利维坦 · 海上风暴");
            go.transform.SetParent(boss.transform,false);
            var fx=go.AddComponent<LeviathanStorm>();
            fx.controlled=boss.State==Leviathan.Stage.入场;
            fx.Build(boss);
            return fx;
        }

        T Own<T>(T asset) where T:Object
        {
            asset.hideFlags=HideFlags.DontSave;
            owned.Add(asset);
            return asset;
        }

        Material Make(string name)
        {
            var material=Own(new Material(Resources.Load<Shader>(Folder+name)));
            if(material.HasProperty("_CloudNoise"))material.SetTexture("_CloudNoise",noise);
            materials.Add(material);
            return material;
        }

        void Build(Leviathan boss)
        {
            var player=Hunter.Current;
            offshore=!boss.PortDeck;
            if(offshore)
            {
                foreach(var root in gameObject.scene.GetRootGameObjects())
                    if(root.name=="海面" && root.TryGetComponent<MeshRenderer>(out var plane) && plane.enabled)
                        flatSea=plane;
            }
            eye=player?player.eye:null;
            if(eye)
            {
                clearFlags=eye.clearFlags;
                previousClip=eye.farClipPlane;
                stormClip=Mathf.Max(previousClip,boss.配置.鲸体倍率*70);
            }
            oldSky=RenderSettings.skybox;
            sun=RenderSettings.sun;
            if(sun){sunPower=sun.intensity;sunTint=sun.color;sunAngle=sun.transform.rotation;}
            fogTint=RenderSettings.fogColor;
            density=RenderSettings.fogDensity;
            reflection=RenderSettings.reflectionIntensity;
            zenith=RenderSettings.ambientSkyColor;
            horizon=RenderSettings.ambientEquatorColor;
            ground=RenderSettings.ambientGroundColor;
            weather=true;

            // 用局部随机源生成可平铺的云噪声，避免改变首领招式的随机序列。
            var random=new System.Random(122606);
            noise=Own(new Texture2D(256,256,TextureFormat.RGBA32,true,true));
            var pixels=new byte[256*256*4];
            random.NextBytes(pixels);
            noise.SetPixelData(pixels,0);
            noise.filterMode=FilterMode.Trilinear;
            noise.wrapMode=TextureWrapMode.Repeat;
            noise.Apply(true,true);
            sky=Make("Sky");

            volume=gameObject.AddComponent<Volume>();
            volume.isGlobal=true;
            volume.priority=25;
            var profile=Own(volume.profile);
            var grade=Own(profile.Add<ColorAdjustments>());
            grade.postExposure.Override(-.18f);
            grade.saturation.Override(-17);
            grade.contrast.Override(6);
            grade.colorFilter.Override(new Color(1,.99f,.97f));
            var bloom=Own(profile.Add<Bloom>());
            bloom.intensity.Override(.37f);

            var layout=transform.root.GetComponentInChildren<LeviathanDeck>();
            if(layout && layout.mainDeck)
            {
                var floor=layout.mainDeck.bounds;
                deck=new Bounds(transform.InverseTransformPoint(floor.center),floor.size);
            }
            else deck=new Bounds(new Vector3(0,-.4f,-3.95f),new Vector3(31.6f,.8f,76.1f));
            var min=deck.min;var max=deck.max;
            // 主甲板本身有约一厘米起伏，水膜仅压在低处，高出的铆钉、焊缝保留原材质。
            Add("甲板雨水",Grid(min.x+.14f,max.x-.14f,min.z,max.z,max.y+.008f,1,1),Make("Deck"));
            // 近船处加密。左右舷共用连续波相，港区西侧在岸线前逐渐收平。
            var swell=Make("Swell");
            swell.SetFloat("_Harbour",boss.PortDeck ? 1 : 0);
            Add("外海涌浪",Grid(-215,215,-215,215,boss.SeaLevel+.08f,248,248,true),swell);
            Add("斜雨",Seeds(random,Application.isMobilePlatform?4200:13120,new Vector3(130,120,160)),Make("Rain"));
            var spindrift=Make("Spindrift");
            spindrift.SetFloat("_Harbour",boss.PortDeck ? 1 : 0);
            Add("拍舷飞沫",Seeds(random,Application.isMobilePlatform?380:1280,new Vector3(52,14,106)),spindrift)
                .localPosition=Vector3.up*(boss.SeaLevel+.08f);
            Add("舷灯",LampMesh(),Make("Lamps"));
            var shell=boss.transform.Find("独眼鲸/蓝色护盾");
            if(shell)
            {
                foreach(var line in shell.GetComponentsInChildren<LineRenderer>(true))
                    if(line.enabled)hoops.Add(line);
                field=Add("折射界面",ShieldMesh(),Make("Shield"));
                field.SetParent(shell,false);
                field.localScale=Vector3.one*Mathf.Max(boss.配置.核心半径+.15f,boss.CurrentPhase.护盾半径);
            }
            Set(offshore?1:0);
            if(offshore)age=1.65f;
        }

        void ShowEffects(bool visible)
        {
            if(eye)
            {
                eye.farClipPlane=visible?stormClip:previousClip;
                if(offshore)eye.clearFlags=visible?CameraClearFlags.Skybox:clearFlags;
            }
            if(flatSea)flatSea.enabled=!visible;
            foreach(var layer in layers)if(layer)layer.enabled=visible;
            foreach(var lamp in lanterns)if(lamp)lamp.enabled=visible;
            foreach(var hoop in hoops)if(hoop)hoop.enabled=!visible;
            if(volume)volume.enabled=visible;
        }

        void Set(float t)
        {
            if(applied && squall==t)return;
            // 登船演出前半沿用港区的天空、海水倒影和光线，只为远处鲸体放开裁剪距离。
            if(!applied || (squall>0)!=(t>0))
            {
                applied=true;
                ShowEffects(t>0);
                if(eye)eye.farClipPlane=stormClip;
                RenderSettings.skybox=t>0 ? sky : oldSky;
            }
            squall=t;
            if(t<=0)flash=Vector4.zero;
            LightWeather();
            RenderSettings.fogDensity=Mathf.Lerp(density,.0062f,t);
            RenderSettings.ambientGroundColor=Color.Lerp(ground,new Color(.21f,.23f,.27f),t);
            RenderSettings.reflectionIntensity=Mathf.Lerp(reflection,.54f,t);
            if(sun)
            {
                sun.transform.rotation=Quaternion.Slerp(sunAngle,Quaternion.LookRotation(new Vector3(-.67f,-1,-.30f)),t);
                sun.color=Color.Lerp(sunTint,new Color(.90f,.95f,.99f),t);
            }
            volume.weight=t;
            foreach(var l in lanterns)l.intensity=t*3.3f;
            foreach(var mat in materials)mat.SetFloat(Storm,t);
        }

        // 云内放电仅一次缓升、衰减。天空、积水、雨丝和主光共用包络，不使用全屏闪白。
        void LightWeather()
        {
            var light=new Color(.56f,.78f,1,0)*flash.z;
            RenderSettings.fogColor=Color.Lerp(fogTint,new Color(.525f,.594f,.632f)+light*.083f,squall);
            RenderSettings.ambientSkyColor=Color.Lerp(zenith,new Color(.68f,.77f,.85f)+light*.28f,squall);
            RenderSettings.ambientEquatorColor=Color.Lerp(horizon,new Color(.42f,.47f,.51f)+light*.15f,squall);
            if(sun)sun.intensity=Mathf.Lerp(sunPower,1.72f+flash.z*.84f,squall);
            foreach(var mat in materials)if(mat.HasProperty(Lightning))mat.SetVector(Lightning,flash);
        }

        void Thunderhead()
        {
            if(!applied || squall<.99f || Time.deltaTime<=0)return;
            float before=strikeIn;
            strikeIn-=Time.deltaTime;
            if(strikeIn>0)return;
            if(before>0)
            {
                float angle=((float)thunder.NextDouble()-.5f)*2.6f;
                flash=new Vector4(Mathf.Cos(angle),Mathf.Sin(angle),0,(float)thunder.NextDouble()*11);
            }
            float t=-strikeIn;
            flash.z=Mathf.SmoothStep(0,1,t/.095f)*(1-Mathf.SmoothStep(0,1,(t-.095f)/.53f));
            if(t>=.625f)strikeIn=10+13*(float)thunder.NextDouble();
            LightWeather();
        }

        void Update()
        {
            Thunderhead();
            if(controlled || offshore)return;
            // 通过调试入口切到港区其他场地时也不让风暴跟着玩家走。
            var player=Hunter.Current;
            if(!player || player.gameObject.scene!=gameObject.scene)return;
            Vector3 position=transform.InverseTransformPoint(player.transform.position);
            position.y=deck.center.y;
            float offset=deck.SqrDistance(position);
            if(offset>36)
            {
                if(applied)
                {
                    Set(0);
                    age=0;
                    RestorePort();
                }
                return;
            }
            if(age>=1.65f)return;
            age+=Time.deltaTime;
            Set(Mathf.SmoothStep(0,1,age/1.65f));
        }

        public void StopStorm()
        {
            if(!weather)return;
            if(gameObject.activeInHierarchy)gameObject.SetActive(false);
            Destroy(gameObject);
        }

        void RestorePort()
        {
            if(!applied)return;
            applied=false;
            ShowEffects(false);
            if(RenderSettings.skybox==sky)
            {
                RenderSettings.skybox=oldSky;
                RenderSettings.fogColor=fogTint;
                RenderSettings.fogDensity=density;
                RenderSettings.ambientSkyColor=zenith;
                RenderSettings.ambientEquatorColor=horizon;
                RenderSettings.ambientGroundColor=ground;
                RenderSettings.reflectionIntensity=reflection;
            }
            if(sun){sun.intensity=sunPower;sun.color=sunTint;sun.transform.rotation=sunAngle;}
        }

        void OnDisable()
        {
            if(!weather)return;
            weather=false;
            RestorePort();
            if(field)
            {
                if(field.gameObject.activeInHierarchy)field.gameObject.SetActive(false);
                Destroy(field.gameObject);
            }
            foreach(var asset in owned)if(asset)Destroy(asset);
            owned.Clear();
        }

        Transform Add(string name,Mesh mesh,Material material)
        {
            var node=new GameObject(name);
            node.transform.SetParent(transform,false);
            node.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=node.AddComponent<MeshRenderer>();
            layers.Add(r);
            r.sharedMaterial=material;
            r.shadowCastingMode=ShadowCastingMode.Off;
            r.receiveShadows=false;
            r.lightProbeUsage=LightProbeUsage.Off;
            r.reflectionProbeUsage=ReflectionProbeUsage.Off;
            return node.transform;
        }

        Mesh Grid(float x0,float x1,float z0,float z1,float y,int cols,int rows,bool ocean=false)
        {
            float Spread(float u)
            {
                if(!ocean)return u;
                float x=2*u-1;
                float horizon=offshore?Mathf.SmoothStep(0,1,Mathf.InverseLerp(.78f,1,Mathf.Abs(x))):0;
                return .5f+.5f*x*(.35f+.65f*x*x+horizon*1.4f);
            }
            var v=new Vector3[(cols+1)*(rows+1)];
            var tri=new int[cols*rows*6];
            int k=0;
            for(int z=0;z<=rows;z++)for(int x=0;x<=cols;x++)
            {
                int n=z*(cols+1)+x;
                v[n]=new Vector3(Mathf.LerpUnclamped(x0,x1,Spread((float)x/cols)),y,Mathf.LerpUnclamped(z0,z1,Spread((float)z/rows)));
                if(x==cols || z==rows)continue;
                tri[k++]=n;tri[k++]=n+cols+1;tri[k++]=n+1;
                tri[k++]=n+1;tri[k++]=n+cols+1;tri[k++]=n+cols+2;
            }
            var mesh=Own(new Mesh{vertices=v,triangles=tri});
            var bounds=mesh.bounds;bounds.Expand(Vector3.up*9);mesh.bounds=bounds;
            mesh.UploadMeshData(true);
            return mesh;
        }

        // 每滴雨用同一风场下的世界坐标运动；灯晕也共用这套四边形。
        static Mesh Billboards(Vector3[] centers,Bounds bounds)
        {
            int n=centers.Length;
            var v=new Vector3[n*4];
            var uv=new Vector2[n*4];
            var tri=new int[n*6];
            for(int i=0;i<n;i++)
            {
                int b=i*4,t=i*6;
                v[b]=v[b+1]=v[b+2]=v[b+3]=centers[i];
                uv[b]=Vector2.zero;uv[b+1]=Vector2.right;uv[b+2]=Vector2.one;uv[b+3]=Vector2.up;
                tri[t]=tri[t+3]=b;tri[t+1]=b+1;tri[t+2]=tri[t+4]=b+2;tri[t+5]=b+3;
            }
            var mesh=new Mesh{vertices=v,uv=uv,triangles=tri,bounds=bounds};
            mesh.UploadMeshData(true);
            return mesh;
        }

        Mesh Seeds(System.Random rnd,int count,Vector3 size)
        {
            var drops=new Vector3[count];
            float Next()=>(float)rnd.NextDouble();
            for(int i=0;i<drops.Length;i++)drops[i]=new Vector3(Next(),Next(),Next());
            return Own(Billboards(drops,new Bounds(Vector3.zero,size)));
        }

        Mesh LampMesh()
        {
            var nodes=new List<Vector3>();
            for(int i=-3;i<=4;i++)
            for(int sign=-1;sign<=1;sign+=2)
            {
                if(sign<0 && Mathf.Abs(i)<1)continue;
                var center=new Vector3(sign*15.55f,.80f,i*7f);
                nodes.Add(center);
                if(Mathf.Abs(i)>2)continue;
                var lamp=new GameObject("甲板应急灯").AddComponent<Light>();
                lamp.transform.SetParent(transform,false);
                lamp.transform.localPosition=center-Vector3.right*(sign*.56f);
                lamp.type=LightType.Point;
                lamp.range=4.6f;
                lamp.color=new Color(1,.54f,.23f);
                lamp.shadows=LightShadows.None;
                lanterns.Add(lamp);
            }
            // 前桅架横梁两端和外堤原有引航灯座，位置相对港区船体中心。
            nodes.Add(new Vector3(-1.12f,19.76f,36.28f));
            nodes.Add(new Vector3(1.12f,19.76f,36.28f));
            if(!offshore)nodes.Add(new Vector3(14,25.15f,92));
            return Own(Billboards(nodes.ToArray(),new Bounds(new Vector3(0,12,48),new Vector3(106,42,168))));
        }

        // 二十面体细分后的对偶网格。三角面内的重心等距线构成无接缝蜂巢。
        Mesh ShieldMesh()
        {
            var v=new List<Vector3>();var uv=new List<Vector2>();var tris=new List<int>();
            void Face(Vector3 a,Vector3 b,Vector3 c,int level)
            {
                if(level>0)
                {
                    var u=(a+b).normalized;var w=(b+c).normalized;var z=(c+a).normalized;
                    Face(a,u,z,level-1);Face(u,b,w,level-1);Face(z,w,c,level-1);Face(u,w,z,level-1);
                    return;
                }
                int n=v.Count;
                v.Add(a);v.Add(b);v.Add(c);
                uv.Add(Vector2.zero);uv.Add(Vector2.right);uv.Add(Vector2.up);
                if(Vector3.Dot(a,Vector3.Cross(b-a,c-a))<0){tris.Add(n+1);tris.Add(n);}
                else {tris.Add(n);tris.Add(n+1);}
                tris.Add(n+2);
            }
            Vector3 RingPoint(int i,int sign)
            {
                float t=Mathf.PI*(2*i+(sign<0?1:0))*.2f;
                return new Vector3(2*Mathf.Cos(t),sign,2*Mathf.Sin(t)).normalized;
            }
            for(int i=0;i<5;i++)
            {
                var a=RingPoint(i,1);var b=RingPoint(i+1,1);
                var c=RingPoint(i,-1);var e=RingPoint(i+1,-1);
                Face(Vector3.up,a,b,3);Face(Vector3.down,c,e,3);Face(a,c,b,3);Face(c,b,e,3);
            }
            var mesh=Own(new Mesh());
            mesh.SetVertices(v);mesh.SetUVs(0,uv);mesh.SetTriangles(tris,0);mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
