using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;

namespace DarkWoods.EditorTools
{
    public static partial class PortArtBuilder
    {
        const string Art = "Assets/DarkWoods/Game/Art/PortArt/";
        const string Library = "Assets/DarkWoods/Game/Resources/PortArt/";
        public static readonly string[] Designs = {"Sonny01B","T20","C03","C04","B03","B04"};
#pragma warning disable 0649
        [Serializable] class Design { public string code; public Section[] parts; public Surface[] palette; public int tri; }
        [Serializable] class Section
        {
            public string name,parent;
            public float[] origin,bounds;
            public string[] materials;
            public int tri;
        }
        [Serializable] class Surface { public string name,hex,pat; public float metal,rough,em,alpha; }
#pragma warning restore 0649
        static Vector3 V(float[] a) => new Vector3(a[0],a[1],a[2]);

        static Texture2D Enamel()
        {
            string path=Art+"Enamel.asset";
            var t=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if(t)return t;
            // Seamless powder coat, short patches of oxidation, salt pitting and fine grain.
            const int n=512;
            t=new Texture2D(n,n,TextureFormat.RGBA32,true,false){name="Enamel",wrapMode=TextureWrapMode.Repeat};
            var pixels=new Color32[n*n];
            var rng=new System.Random(912);
            float Field(float a,float b,float period)
            {
                var x=a*period;var y=b*period;
                return Mathf.Lerp(Mathf.Lerp(Mathf.PerlinNoise(x,y),Mathf.PerlinNoise(x-period,y),a),
                                  Mathf.Lerp(Mathf.PerlinNoise(x,y-period),Mathf.PerlinNoise(x-period,y-period),a),b);
            }
            for(int j=0;j<n;j++)for(int i=0;i<n;i++)
            {
                float u=i/(float)n, v=j/(float)n, grain=(float)rng.NextDouble();
                float rust=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.72f,.91f,Field(u,v,14)*.73f+.27f*Field(u,v,88)));
                float value=.725f+Field(u,v,6)*.15f+.09f*grain-.186f*rust;
                if(grain<.009f)value*=.74f;
                pixels[j*n+i]=new Color(value,value-.072f*rust,value-.14f*rust,1);
            }
            t.SetPixels32(pixels);t.Apply();AssetDatabase.CreateAsset(t,path);return t;
        }
        static Texture2D Links()
        {
            var path=Art+"Roller.asset";
            var t=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if(t)return t;
            t=new Texture2D(64,32,TextureFormat.RGBA32,true,false){name="Roller",wrapMode=TextureWrapMode.Repeat};
            for(int i=0;i<64;i++)for(int j=0;j<32;j++)
            {
                float x=Mathf.Abs(i-31.5f)/32f, y=Mathf.Abs(j-15.5f)/16f;
                float d=Vector2.Distance(new Vector2(x,y),new Vector2(.61f,0));
                float v=(y>.72f || x>.954f)?.16f: d<.23f?.95f:d<.38f?.32f:y>.61f?.95f:.69f;
                t.SetPixel(i,j,new Color(v,v,v));
            }
            t.Apply();AssetDatabase.CreateAsset(t,path);return t;
        }
        // Only used by the six mechanical assemblies. The normal is tangent-space,
        // linear RGBA with alpha=1 for URP's UnpackNormal path. Coat and rubber
        // share the relief field but use different strength and highlight widths.
        static Texture2D Relief()
        {
            string path=Art+"RolledSteelNormal.asset";
            var existing=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if(existing)return existing;
            const int n=256;
            var height=new float[n*n];
            var rng=new System.Random(7904);
            float Seamless(float a,float b,float f)
            {
                float x=a*f, y=b*f;
                float s=a*a*(3-2*a), blend=b*b*(3-2*b);
                return Mathf.Lerp(Mathf.Lerp(Mathf.PerlinNoise(x,y),Mathf.PerlinNoise(x-f,y),s),
                                  Mathf.Lerp(Mathf.PerlinNoise(x,y-f),Mathf.PerlinNoise(x-f,y-f),s),blend);
            }
            for(int j=0;j<n;j++)for(int i=0;i<n;i++)
            {
                float a=i/(float)n,b=j/(float)n, r=(float)rng.NextDouble();
                height[i+j*n]=.38f*Seamless(a,b,71)+.74f*Seamless(a,b,18)
                    +.125f*(r-.5f)-(r<.004f?.34f:0);
            }
            var pixels=new Color32[n*n];
            float Sample(int i,int j)=>height[(i&(n-1))+n*(j&(n-1))];
            for(int j=0;j<n;j++)for(int i=0;i<n;i++)
            {
                float dx=Sample(i-1,j)-Sample(i+1,j),dy=Sample(i,j-1)-Sample(i,j+1);
                var normal=new Vector3(dx,dy,1f).normalized;
                pixels[i+j*n]=new Color(.5f+.5f*normal.x,.5f+.5f*normal.y,.5f+.5f*normal.z,1f);
            }
            var t=new Texture2D(n,n,TextureFormat.RGBA32,true,true)
            {
                name="RolledSteelNormal",wrapMode=TextureWrapMode.Repeat,
                filterMode=FilterMode.Trilinear,anisoLevel=4
            };
            t.SetPixels32(pixels);
            t.Apply(true);
            AssetDatabase.CreateAsset(t,path);
            return t;
        }

        static Material Finish(Surface s, bool bird, bool aircraft)
        {
            string key = s.name + (s.name=="Accent" || s.name=="Beam" ? "_" + s.hex : "");
            if(bird && (s.name=="Iron" || s.name=="Rim" || s.name=="Coal")) key="01B_"+key;
            if (aircraft) key="Air_"+key;
            string path = Art+"Finish/"+key+".mat";
            var material=AssetDatabase.LoadAssetAtPath<Material>(path);
            bool create=!material;
            if(create)material=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=key};
            ColorUtility.TryParseHtmlString("#"+s.hex, out var color);
            color.a=s.alpha;
            material.SetColor("_BaseColor",color);
            material.SetFloat("_Metallic",s.metal);
            material.SetFloat("_Smoothness",1-s.rough);
            material.enableInstancing=true;
            bool coat=s.name is "Honey" or "Ivory" or "IvoryLip" or "Accent";
            bool metal=s.name is "Nickel" or "Rim" or "Iron" or "Brass" or "Edge" or "Vanadium" or "Coal";
            bool elastomer=s.name is "Rubber" or "Seam" or "Tread" or "Tyre";
            if(s.name=="Chain")material.SetTexture("_BaseMap",Links());
            else if(!string.IsNullOrEmpty(s.pat))
            {
                bool micro=coat||metal||elastomer;
                // Scaled local enamel grain replaces the tower's concrete and black drips on painted machines.
                bool marine=aircraft && s.pat=="SaltPaint";
                var tex=marine?AssetDatabase.LoadAssetAtPath<Texture2D>(Art+"SaltPaint.png"):micro?Enamel():AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/DarkWoods/Game/Art/P15/"+s.pat+".png");
                if(!tex)throw new FileNotFoundException(s.pat);
                material.SetTexture("_BaseMap",tex);
                var boost=marine ? 1.04f : s.name=="Ivory"?1.028f:micro?1.13f:s.pat=="Weather"?1.66f:1.14f;
                var boosted=color.linear*boost;
                boosted.a=1;
                material.SetColor("_BaseColor",boosted.gamma);
                material.SetTexture("_BumpMap",marine ? AssetDatabase.LoadAssetAtPath<Texture2D>(Art+"SaltDent.png") : Relief());
                if(!aircraft && s.name=="Ivory")material.SetFloat("_Smoothness",.612f);
                material.SetFloat("_BumpScale",marine?.57f:s.name=="Ivory"?.066f:coat?.195f:metal?.31f:elastomer?.51f:.71f);
                material.EnableKeyword("_NORMALMAP");
                // The unlit floor is restricted to these materials and retains their texture.
                // It stays below the lit colour, preserving the sun and reflection response.
                float amount=s.name switch
                {
                    "Honey" => .33f, "Accent"=>.285f, "Brass"=>.24f,
                    "Stone"=>.34f, "Deck"=>.24f, "Ivory"=>.13f, "IvoryLip"=>.18f,
                    "Tyre" or "Rubber" or "Tread"=>.295f, "Seam"=>.17f,
                    "Rim" or "Nickel" or "Edge"=>bird?.29f:.164f,
                    "Coal" or "Iron" or "Vanadium"=>bird?.33f:.212f,
                    _ => .45f
                };
                material.EnableKeyword("_EMISSION");
                material.SetTexture("_EmissionMap",tex);
                material.SetColor("_EmissionColor",color.linear*(marine?.113f:amount));
                material.globalIlluminationFlags=MaterialGlobalIlluminationFlags.BakedEmissive;
            }
            if(s.em>0)
            {
                material.EnableKeyword("_EMISSION");
                if(string.IsNullOrEmpty(s.pat))material.SetTexture("_EmissionMap",null);
                material.SetColor("_EmissionColor",color.linear*s.em);
                material.globalIlluminationFlags=MaterialGlobalIlluminationFlags.BakedEmissive;
            }
            if(s.alpha<1)
            {
                if(aircraft)material.SetFloat("_Cull",0);
                material.SetFloat("_Surface",1);material.SetFloat("_Blend",0);
                // Keep the specular highlight on the thin bottle, at low opacity.
                material.SetFloat("_BlendModePreserveSpecular",1);
                material.SetFloat("_QueueOffset",0);
                material.SetFloat("_SrcBlend",(float)BlendMode.One);
                material.EnableKeyword("_ALPHAPREMULTIPLY_ON");
                material.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
                material.SetFloat("_ZWrite",0);material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.SetOverrideTag("RenderType","Transparent");material.renderQueue=3000;
                material.SetShaderPassEnabled("ShadowCaster",false);
            }
            if(create)AssetDatabase.CreateAsset(material,path);else EditorUtility.SetDirty(material);
            return material;
        }
        static void Build(string code)
        {
            string path=Art+code+".fbx";
            var design=JsonUtility.FromJson<Design>(File.ReadAllText(Art+code+".json"));
            var importer=(ModelImporter)AssetImporter.GetAtPath(path);
            if(importer.materialImportMode!=ModelImporterMaterialImportMode.None || importer.importAnimation || importer.isReadable || importer.addCollider)
            {
                importer.materialImportMode=ModelImporterMaterialImportMode.None;importer.importAnimation=false;
                importer.isReadable=false;importer.addCollider=false;importer.importLights=false;importer.importCameras=false;
                importer.animationType=ModelImporterAnimationType.None;importer.SaveAndReimport();
            }
            var model=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var filters=model.GetComponentsInChildren<MeshFilter>(true).ToDictionary(m=>m.name);
            var finish=design.palette.Where(x=>design.parts.Any(p=>p.materials.Contains(x.name))).ToDictionary(x=>x.name,x=>Finish(x,code=="Sonny01B",code is "R01" or "H01"));
            var root=new GameObject(code);
            try
            {
                var table=new Dictionary<string,Transform>{{"",root.transform}};
                foreach(var p in design.parts)
                {
                    var src=filters[p.name];var mesh=src.sharedMesh;
                    if(!mesh || p.materials.Length!=mesh.subMeshCount)throw new InvalidDataException(code+" "+p.name+" 材质槽不匹配 "+p.materials.Length+" / "+mesh?.subMeshCount);
                    var tr=new GameObject(p.name).transform;table.Add(p.name,tr);
                    tr.SetParent(table[p.parent],false);
                    tr.position=V(p.origin);
                    var dims=mesh.bounds.size;
                    if((dims-V(p.bounds)).sqrMagnitude>.00016f)throw new InvalidDataException(code+" "+p.name+" 尺寸 "+dims+" / "+V(p.bounds)+" source "+src.transform.localEulerAngles);
                    tr.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
                    var r=tr.gameObject.AddComponent<MeshRenderer>();
                    r.sharedMaterials=p.materials.Select(m=>finish[m]).ToArray();
                    if(p.name=="Flare" || p.name=="OpticalCover" || p.name=="Canopy" || p.name=="Vial" || p.name.StartsWith("Lamp_") || p.name.StartsWith("Light_"))
                        r.shadowCastingMode=ShadowCastingMode.Off;
                    if(p.name.StartsWith("Wing_") || p.name.StartsWith("Door_") || p.name.StartsWith("Light_"))
                        Debug.Log($"PORT axis {code}/{p.name} FBX {src.transform.position:F3} -> {tr.position:F3}, center {mesh.bounds.center:F3}");
                }
                var rs=root.GetComponentsInChildren<MeshRenderer>();
                var bounds=rs[0].bounds;foreach(var r in rs)bounds.Encapsulate(r.bounds);
                if(code[0]=='S' && table["Wing_R"].GetComponent<Renderer>().bounds.center.x<table["Wing_R"].position.x)throw new InvalidDataException("翼轴反向");
                if((code[0]=='B'||code[0]=='C') && Mathf.Abs(bounds.min.y)>.03f)throw new InvalidDataException("轮胎离地 "+bounds.min.y);
                if(code is "H01" or "R01") SetupFlightParts(code,root,table);
                if(!PrefabUtility.SaveAsPrefabAsset(root,Library+code+".prefab"))throw new IOException("不能保存 "+code);
                Debug.Log($"PORT saved {code}  parts={rs.Length}  tri={design.tri}  size={bounds.size:F3} min={bounds.min:F3}");
            }
            finally{UnityEngine.Object.DestroyImmediate(root);}
        }

        [MenuItem("黑暗森林/美术/重新装配回身燕与交通中枢白底定稿")]
        public static void Run()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("请退出播放再装配");
            Directory.CreateDirectory(Library);Directory.CreateDirectory(Art+"Finish");AssetDatabase.Refresh();
            foreach(var code in Designs)Build(code);
            AssetDatabase.SaveAssets();
            Debug.Log("PORT all six prefabs OK");
        }
    }
}
