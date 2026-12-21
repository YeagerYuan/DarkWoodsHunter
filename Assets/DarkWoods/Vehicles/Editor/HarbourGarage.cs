using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using V=UnityEngine.Vector3;
using Object=UnityEngine.Object;

namespace DarkWoods.EditorTools
{
    public static partial class HarbourGarage
    {
        const string Folder="Assets/DarkWoods/Vehicles/Art";
        public const string CarPath="Assets/DarkWoods/Game/Prefabs/潮汐09.prefab";
        const string Dock="潮汐 09  /  驾驶载具";
        const int Black=0, Alloy=1, Paint=2, Gold=3, Tyre=4, Glass=5, White=6, Red=7, Mint=8, Wheel=9, Orange=10, Seat=11, Stop=12;
        static readonly int[] Both={-1,1};
        static Material[] materials;
        // A separate sub-mesh per finish, baked to disk once. No geometry generation during play.
        sealed partial class Panel
        {
            readonly List<V> vertices=new();
            readonly List<int>[] facets=Enumerable.Range(0,13).Select(i=>new List<int>()).ToArray();
            public void Face(int m,V towards,params V[] points)
            {
                var a=vertices.Count;vertices.AddRange(points);
                bool reverse=V.Dot(V.Cross(points[1]-points[0],points[2]-points[0]),towards)<0;
                for(int j=1;j<points.Length-1;j++){
                    facets[m].Add(a);facets[m].Add(a+j+(reverse?1:0));facets[m].Add(a+j+(reverse?0:1));
                }
            }
            public void Block(int m,V center,V size,Quaternion q)
            {
                var u=q*V.right*size.x*.5f;var v=q*V.up*size.y*.5f;var w=q*V.forward*size.z*.5f;
                foreach(var k in Both){
                    var a=center+u*k;Face(m,u*k,a-v-w,a+v-w,a+v+w,a-v+w);
                    a=center+v*k;Face(m,v*k,a-u-w,a+u-w,a+u+w,a-u+w);
                    a=center+w*k;Face(m,w*k,a-u-v,a+u-v,a+u+v,a-u+v);
                }
            }
            public void Box(int m,float x,float y,float z,float w,float h,float d,float rx=0,float ry=0,float rz=0)
                =>Block(m,new V(x,y,z),new V(w,h,d),Quaternion.Euler(rx,ry,rz));
            public void Beam(int m,V a,V b,float w,float h=0)
            {
                V dir=b-a;if(dir.sqrMagnitude<1e-8f)return;
                Block(m,(a+b)*.5f,new V(w,h>0?h:w,dir.magnitude),Quaternion.LookRotation(dir,Mathf.Abs(dir.normalized.y)>.98f?V.right:V.up));
            }
            public void Ring(int m,V p,Quaternion q,float r,float inner,float depth,int steps=32)
            {
                V normal=q*V.forward;
                var dz=normal*depth*.5f;
                for(int j=0;j<steps;j++){
                    V a=q*Quaternion.AngleAxis(j*360f/steps,V.forward)*V.up;
                    V b=q*Quaternion.AngleAxis((j+1)*360f/steps,V.forward)*V.up;
                    Face(m,a+b,p+a*r-dz,p+b*r-dz,p+b*r+dz,p+a*r+dz);
                    if(inner>.001f)Face(m,-a-b,p+a*inner-dz,p+b*inner-dz,p+b*inner+dz,p+a*inner+dz);
                    foreach(int s in Both){
                        var o=p+dz*s;
                        if(inner>.001f)Face(m,normal*s,o+a*r,o+b*r,o+b*inner,o+a*inner);
                        else Face(m,normal*s,o+a*r,o+b*r,o);
                    }
                }
            }
            public void Digits(int mat,V o,float width,bool front=false)
            {
                int sign=front?-1:1;
                for(int k=0;k<2;k++){
                    float x=o.x+(k-.5f)*width*1.38f*sign;
                    foreach(int i in Both){
                        Box(mat,x,o.y+width*.85f*i,o.z,width,.16f*width,.008f);
                        foreach(int j in Both){
                            if(k==1&&i<0&&j<0)continue;
                            Box(mat,x+width*.44f*i*sign,o.y+width*.43f*j,o.z,.14f*width,.72f*width,.008f);
                        }
                    }
                    if(k==1)Box(mat,x,o.y,o.z,.86f*width,width*.16f,.008f);
                }
            }
            public Transform Finish(string key,Transform parent,V pivot=default,string alias=null)
            {
                // Rebuild the saved mesh in place so prefab links and already-open GPU buffers agree.
                string path=Folder+"/"+key+".asset";
                var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                bool create=!mesh;
                if(contoursOnly && (create||mesh.subMeshCount!=facets.Count(list=>list.Count>0)))
                    throw new InvalidOperationException("缺少网格或材质槽变化 "+key);
                if(create)mesh=new Mesh{name=key};else mesh.Clear(false);
                mesh.SetVertices(vertices.Select(v=>v-pivot).ToList());
                var used=Enumerable.Range(0,13).Where(i=>facets[i].Count>0).ToArray();
                mesh.subMeshCount=used.Length;
                for(int j=0;j<used.Length;j++)mesh.SetTriangles(facets[used[j]],j);
                mesh.RecalculateNormals();ApplyNormals(mesh);mesh.RecalculateBounds();
                mesh.UploadMeshData(false);
                if(create)AssetDatabase.CreateAsset(mesh,path);else EditorUtility.SetDirty(mesh);
                var t=Child(parent,alias??key);t.localPosition=pivot;
                t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=t.gameObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterials=used.Select(i=>materials[i]).ToArray();renderer.lightProbeUsage=LightProbeUsage.Off;
                return t;
            }
        }
        static Transform Child(Transform root,string name){
            var g=new GameObject(name);g.transform.SetParent(root,false);return g.transform;
        }
        static Material Finish(string name,string hex,float metal,float smooth,float glow=0)
        {
            string path=Folder+"/"+name+".mat";
            var m=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(contoursOnly)return m;
            var shader=Shader.Find(glow>0?"Universal Render Pipeline/Unlit":"Universal Render Pipeline/Lit");
            if(!m){m=new Material(shader);AssetDatabase.CreateAsset(m,path);}
            else if(m.shader!=shader)m.shader=shader;
            ColorUtility.TryParseHtmlString("#"+hex,out var c);
            if(glow>0){c*=Mathf.Pow(glow,.34f);c.a=1;m.DisableKeyword("_EMISSION");}
            else{m.SetFloat("_Metallic",metal);m.SetFloat("_Smoothness",smooth);}
            m.SetColor("_BaseColor",c);
            m.SetFloat("_Cull",0);m.enableInstancing=true;
            EditorUtility.SetDirty(m);return m;
        }
        static void MakePaints()
        {
            materials=new[]{
                Finish("煤黑","252E34",.32f,.5f),Finish("钛灰","939D9E",.61f,.68f),Finish("潮汐蓝","267581",.35f,.64f),
                Finish("琥珀烤漆","FFAF31",.21f,.52f),Finish("橡胶","15191D",.02f,.25f),Finish("镀膜窗","203039",.58f,.906f),
                Finish("日行灯","D6F7FF",.1f,.65f,4.1f),Finish("尾灯","FF3830",.18f,.53f,1.6f),Finish("液晶","5BFFE1",.08f,.49f,2.1f),
                Finish("电泳黑","343F47",.57f,.6f),Finish("琥珀灯","FF9132",.1f,.6f,2.2f),Finish("麂皮","453730",.02f,.245f),
                Finish("刹车","FF5533",0,.6f,5)
            };
        }
        static void Shell(TideCar car)
        {
            var root=car.transform;
            var p=new Panel();var glass=new Panel();
            // Crowned hood and rolled shoulder panels. Vehicle length 4.78 m.
            p.Box(Black,0,.38f,0,1.62f,.19f,4.28f);
            p.Box(Black,0,.591f,0,1.43f,.44f,4.1f);
            p.Soft(Paint,0,.851f,1.55f,1.811f,.147f,1.42f,.206f,.063f,.036f,3,quality:7);
            p.Soft(Black,0,.823f,-1.72f,1.921f,.256f,1.02f,.202f,.065f);
            p.Box(Black,0,.805f,0,1.945f,.22f,1.93f);
            p.Box(Wheel,0,.406f,-.03f,1.99f,.098f,1.94f);
            foreach(int s in Both){
                // wheel arches with separate plastic liner and a painted top flange
                foreach(int z in Both){
                    p.Fender(s,z);
                    p.Soft(Paint,s*.898f,.656f,z*2.085f,.251f,.557f,.391f,.092f,.045f);
                    p.Soft(Black,s*.947f,.459f,z*2.12f,.19f,.155f,.403f,.074f,.034f);
                    p.Soft(Orange,s*1.025f,.767f,z*2.115f,.025f,.047f,.146f,.011f,.008f);
                }
                p.Soft(Black,s*.968f,.365f,0,.18f,.164f,1.928f,.079f,.062f);
                p.Soft(Gold,s*1.054f,.415f,0,.023f,.045f,1.872f,.011f,.009f);
                p.Box(Alloy,s*.955f,.905f,-1.895f,.052f,.063f,.67f);
                p.Soft(Paint,s*.858f,.951f,-1.475f,.238f,.128f,1.246f,.113f,.054f);
                p.Soft(Gold,s*.813f,.997f,1.578f,.096f,.024f,1.287f,.046f,.011f,0,4.1f);
                p.Soft(Black,s*.465f,.966f,1.455f,.37f,.041f,.63f,.091f,.019f,0,4);
                for(int j=0;j<5;j++)p.Box(Wheel,s*.458f,.987f-.006f*j,1.17f+.102f*j,.328f,.033f,.056f,12);
                p.Greenhouse(s,glass);
                p.Beam(Black,new V(s*.935f,.912f,-.733f),new V(s*.79f,1.536f,-.81f),.106f);
                p.Soft(Black,s*.342f,1.017f,-2.07f,.086f,.197f,.134f,.04f,.025f,0,-18);
                p.Soft(Black,s*.943f,.754f,-.849f,.153f,.527f,.264f,.067f,.035f);
                for(int k=0;k<3;k++)p.Box(Gold,s*1.021f,.697f,-.94f+k*.076f,.036f,.238f,.034f,17);
            }
            p.Soft(Paint,0,1.558f,-.344f,1.619f,.116f,1.26f,.211f,.052f,.042f,quality:7);
            p.Soft(Black,0,1.634f,-.332f,1.208f,.036f,1.077f,.155f,.013f,.022f,quality:6);
            p.Soft(Paint,0,1.513f,-.967f,1.636f,.081f,.253f,.099f,.039f,.027f,-6);
            glass.Windshield();
            p.Soft(Glass,0,1.25f,-1.394f,1.59f,.068f,1.05f,.09f,.031f,.028f,-32);
            for(int j=0;j<7;j++)p.Soft(Black,0,1.547f-j*.076f,-1.037f-j*.121f,
                1.59f+j*.022f,.038f,.158f,.066f,.015f,.026f,-11,quality:3);
            p.Soft(Gold,0,1.104f,-2.056f,2.012f,.071f,.193f,.084f,.028f,.028f,-6);
            p.Soft(Black,0,1.074f,-2.142f,1.921f,.039f,.079f,.033f,.016f,.024f);
            p.Soft(Black,0,.69f,-2.206f,1.989f,.514f,.247f,.112f,.066f,bow:-.011f,quality:6);
            p.Soft(Wheel,0,.382f,-2.217f,2.037f,.197f,.295f,.136f,.082f,bow:-.016f,quality:6);
            p.Soft(Paint,0,.932f,-2.166f,2.016f,.103f,.298f,.132f,.048f,.012f,bow:-.018f,quality:6);
            p.Soft(Black,0,.587f,2.159f,2.012f,.538f,.326f,.155f,.078f,bow:.012f,quality:7);
            p.Soft(Paint,0,.86f,2.15f,1.972f,.116f,.314f,.142f,.047f,.009f,bow:.01f,quality:7);
            p.Soft(Wheel,0,.336f,2.187f,2.04f,.153f,.359f,.168f,.069f,bow:.018f,quality:7);
            p.Soft(Gold,0,.361f,2.369f,1.852f,.034f,.038f,.018f,.012f,bow:.017f);
            var brake=new Panel();var reverse=new Panel();var lamps=new Panel();
            car.近光=new Light[2];
            foreach(int s in Both){
                p.Soft(Red,s*.553f,.803f,-2.344f,.767f,.039f,.048f,.02f,.014f,bow:-.004f);
                p.Box(Red,s*.804f,.707f,-2.351f,.295f,.042f,.029f);
                p.Soft(White,s*.609f,.763f,2.327f,.618f,.041f,.046f,.021f,.016f,bow:.008f);
                for(int j=0;j<4;j++){
                    p.Box(Red,s*(.91f-j*.061f),.759f,-2.355f,.025f,.095f,.033f,0,0,16*s);
                    lamps.Box(White,s*(.86f-j*.099f),.678f,2.347f,.076f,.067f,.027f);
                }
                for(int j=0;j<3;j++)p.Box(Alloy,s*.735f,.436f+.042f*j,2.329f,.329f,.019f,.029f);
                for(int j=0;j<6;j++)p.Box(Black,s*(.28f+.109f*j),.318f,-2.346f,.034f,.125f,.156f,16);
                p.Box(Gold,s*.927f,.452f,-2.36f,.124f,.118f,.048f);
                brake.Box(Stop,s*.543f,.756f,-2.357f,.31f,.047f,.027f);
                reverse.Box(White,s*.452f,.681f,-2.36f,.207f,.046f,.027f);
                var lt=Child(root,s<0?"左近光":"右近光");
                lt.localPosition=new V(.723f*s,.71f,2.39f);
                lt.localRotation=Quaternion.Euler(6,s*5,0);
                var l=lt.gameObject.AddComponent<Light>();
                l.type=LightType.Spot;l.color=new Color(.82f,.935f,1);l.intensity=68;l.range=28;l.spotAngle=53;
                l.innerSpotAngle=24;l.shadows=LightShadows.None;l.enabled=false;
                car.近光[s<0?0:1]=l;
            }
            for(int j=0;j<6;j++)p.Soft(Wheel,0,.463f+j*.044f,2.346f,.863f,.021f,.048f,.022f,.008f,bow:.009f,quality:2);
            p.Box(Black,0,.545f,-2.351f,.647f,.2f,.043f);
            p.Box(Gold,0,.552f,-2.381f,.5f,.145f,.021f);
            p.Digits(Black,new V(0,.552f,-2.396f),.067f);
            p.Digits(Mint,new V(0,.787f,-2.367f),.071f);
            p.Digits(Gold,new V(0,.774f,2.359f),.057f,true);
            p.TaperEnds();brake.TaperEnds();reverse.TaperEnds();lamps.TaperEnds();
            p.Finish("车体与扰流板",root);
            car.车窗=glass.Finish("镀膜玻璃",root).gameObject;
            car.红色制动灯=brake.Finish("制动光条",root).gameObject;
            car.白色倒车灯=reverse.Finish("倒车灯带",root).gameObject;
            car.前照灯=lamps.Finish("矩阵灯",root).gameObject;
            car.红色制动灯.SetActive(false);car.白色倒车灯.SetActive(false);car.前照灯.SetActive(false);
        }
        static void Cabin(TideCar car)
        {
            var root=car.transform;var panel=new Panel();
            foreach(int s in Both){
                var door=new Panel();
                float x=.993f*s;
                door.Soft(Paint,x,.681f,.071f,.104f,.474f,1.56f,.048f,.046f);
                door.Soft(Black,x,.931f,.073f,.101f,.079f,1.561f,.048f,.036f);
                door.Box(Gold,x+s*.057f,.521f,.07f,.016f,.062f,1.526f);
                door.Box(Alloy,x+s*.057f,.577f,.07f,.016f,.012f,1.526f);
                door.Box(Wheel,x+s*.055f,.747f,.57f,.016f,.15f,.381f);
                for(int j=0;j<4;j++)door.Box(j==0?White:Gold,x+s*.067f,.747f,.465f+j*.067f,.013f,.106f,.029f,23);
                door.Box(Gold,x+s*.098f,1.065f,.758f,.12f,.023f,.049f,0,s*12);
                door.Soft(Black,x+s*.057f,.827f,-.494f,.023f,.051f,.241f,.011f,.009f);
                door.Box(Alloy,x+s*.071f,.83f,-.494f,.022f,.023f,.165f);
                door.Box(Black,x+s*.08f,1.006f,.661f,.245f,.044f,.091f);
                door.Soft(Paint,x+s*.164f,1.065f,.695f,.26f,.132f,.129f,.06f,.05f,0,0,s*12);
                door.Soft(Alloy,x+s*.17f,1.072f,.633f,.199f,.078f,.023f,.011f,.009f,0,0,s*12);
                door.Box(Black,x-s*.148f,.759f,.08f,.17f,.294f,1.47f);
                door.Box(Mint,x-s*.238f,.875f,.072f,.014f,.013f,1.24f);
                door.Box(Wheel,x-s*.217f,.818f,.21f,.16f,.056f,.74f);
                var pivot=door.Finish(s<0?"左舱门":"右舱门",root,new V(x,.696f,.838f));
                if(s<0)car.左门=pivot;else car.右门=pivot;
                panel.Box(Seat,.425f*s,.664f,-.181f,.561f,.186f,.635f);
                panel.Box(Black,.425f*s,.929f,-.537f,.559f,.65f,.163f,-11);
                panel.Box(Seat,.425f*s,1.035f,-.535f,.465f,.423f,.156f,-11);
                panel.Box(Black,.425f*s,1.344f,-.639f,.332f,.239f,.141f,-10);
                panel.Box(Gold,.425f*s,1.17f,-.461f,.091f,.039f,.025f);
                for(int k=0;k<5;k++)panel.Box(Alloy,.726f*s,.923f+k*.021f,.567f,.137f,.009f,.074f,-4);
            }
            panel.Soft(Black,0,.86f,.719f,1.823f,.25f,.347f,.087f,.064f);
            panel.Box(Wheel,0,.988f,.779f,1.805f,.084f,.417f,4);
            panel.Box(Gold,0,.931f,.535f,1.761f,.024f,.028f);
            panel.Soft(Black,-.411f,1.022f,.529f,.621f,.19f,.15f,.049f,.034f,0,-12);
            panel.Box(Glass,-.411f,1.022f,.451f,.548f,.144f,.028f,-12);
            panel.Box(Mint,-.41f,1.081f,.421f,.48f,.009f,.012f);
            if(!contoursOnly)MakeSpeedometer(car);
            panel.Soft(Black,.15f,.963f,.514f,.339f,.261f,.117f,.028f,.021f,0,-14);
            panel.Box(Glass,.15f,.97f,.455f,.306f,.214f,.014f,-14);
            for(int i=0;i<5;i++){
                float z=.434f-i*.009f;
                panel.Box(i==0?Gold:Mint,.091f,.923f+i*.031f,z,.123f+i*.023f,.014f,.015f,-12);
                panel.Box(Alloy,.258f,.923f+i*.031f,z,.024f,.012f,.011f,-12);
            }
            panel.Soft(Black,.035f,1.456f,.354f,.307f,.096f,.051f,.018f,.012f);
            panel.Box(Alloy,.035f,1.456f,.324f,.287f,.076f,.015f);
            panel.Box(Mint,.199f,1.455f,.326f,.009f,.026f,.013f);
            panel.Beam(Wheel,new V(.024f,1.478f,.362f),new V(.024f,1.565f,.196f),.039f,.041f);
            panel.Soft(Black,.024f,1.556f,.195f,.118f,.046f,.114f,.032f,.017f);
            panel.Finish("舱内饰板",root);
            if(contoursOnly)return;
            car.驾驶视点=Child(root,"驾驶员眼位");car.驾驶视点.localPosition=new V(-.415f,1.302f,-.162f);
            var display=GameObject.CreatePrimitive(PrimitiveType.Quad);
            display.name="流媒体后视镜";
            display.transform.SetParent(root,false);
            Object.DestroyImmediate(display.GetComponent<Collider>());
            display.transform.localPosition=new V(.035f,1.456f,.314f);
            display.transform.localScale=new V(.284f,.073f,1);
            car.后视屏=display.GetComponent<MeshRenderer>();
            car.后视屏.shadowCastingMode=ShadowCastingMode.Off;
            car.后视屏.receiveShadows=false;
            string mirrorPath=Folder+"/车内显示.mat";
            var mirror=AssetDatabase.LoadAssetAtPath<Material>(mirrorPath);
            if(!mirror){mirror=new Material(Shader.Find("Universal Render Pipeline/Unlit"));AssetDatabase.CreateAsset(mirror,mirrorPath);}
            mirror.SetTextureScale("_BaseMap",new Vector2(-1,1));mirror.SetTextureOffset("_BaseMap",new Vector2(1,0));
            EditorUtility.SetDirty(mirror);car.后视屏.sharedMaterial=mirror;car.后视屏.enabled=false;
            var wheel=new Panel();
            wheel.SteeringRim();
            wheel.Ring(Alloy,V.zero,Quaternion.identity,.063f,0,.046f,12);
            wheel.Ring(Wheel,new V(0,0,-.019f),Quaternion.identity,.055f,0,.036f,12);
            wheel.Box(Gold,0,.18f,0,.037f,.026f,.04f);
            wheel.Box(Gold,0,0,-.038f,.07f,.012f,.01f);
            foreach(int k in Both){
                wheel.Beam(Wheel,new V(k*.169f,.019f,0),new V(.035f*k,-.006f,0),.047f,.04f);
                wheel.Beam(Wheel,new V(k*.07f,-.158f,0),new V(k*.019f,-.038f,0),.028f,.022f);
                wheel.Box(Mint,k*.117f,.011f,-.024f,.025f,.009f,.009f);
            }
            car.方向盘=wheel.Finish("方向盘",root);
            car.方向盘.localPosition=new V(-.416f,.932f,.322f);
            car.方向盘.localRotation=Quaternion.Euler(23,0,0);
            car.仪表格=new Transform[14];
            var bar=new Panel();bar.Box(Mint,0,0,0,.022f,.031f,.012f);
            for(int i=0;i<14;i++){
                var part=i==0?bar.Finish("仪表光栅",root):Object.Instantiate(car.仪表格[0],root);
                part.localPosition=new V(-.633f+.033f*i,.984f,.414f);
                part.name="动力 "+(i+1);car.仪表格[i]=part;part.gameObject.SetActive(false);
            }
        }
        static void MakeSpeedometer(TideCar car)
        {
            var masks=new[]{63,6,91,79,102,109,125,7,127,111};
            car.数码字形=new Mesh[10];
            car.车速表=new MeshFilter[3];
            for(int n=0;n<10;n++){
                var digit=new Panel();
                for(int k=0;k<7;k++){
                    if((masks[n]&(1<<k))==0)continue;
                    if(k==0||k==3||k==6)digit.Box(Mint,0,k==6?0:k==0?.032f:-.032f,0,.035f,.0056f,.007f);
                    else digit.Box(Mint,k<=2?.016f:-.016f,k==1||k==5?.016f:-.016f,0,.0058f,.029f,.007f);
                }
                var mesh=digit.Finish("读数"+n,car.transform);
                var mf=mesh.GetComponent<MeshFilter>();
                car.数码字形[n]=mf.sharedMesh;
                if(n>=3){Object.DestroyImmediate(mesh.gameObject);continue;}
                mesh.name="时速屏 "+n;
                mesh.localPosition=new V(-.462f+.046f*n,1.034f,.409f);
                mesh.gameObject.SetActive(false);car.车速表[n]=mf;
            }
        }
        static Transform Rim(Transform root,int s)
        {
            var p=new Panel();
            var q=Quaternion.Euler(0,s*90,0);
            p.Tire();
            p.Ring(Black,V.right*(s*.115f),q,.364f,.337f,.044f,40);
            p.Ring(Alloy,V.right*(s*.106f),q,.269f,.245f,.055f,40);
            p.Ring(Gold,V.right*(s*.14f),q,.255f,.245f,.01f,40);
            p.Ring(Wheel,V.zero,q,.236f,0,.158f);
            p.Ring(Alloy,V.right*(s*.101f),q,.185f,.099f,.011f);
            p.Ring(Black,V.right*(s*.114f),q,.09f,0,.069f,10);
            p.Ring(Gold,V.right*(s*.148f),q,.049f,0,.016f,10);
            for(int i=0;i<10;i++){
                var dir=Quaternion.AngleAxis(36*i,V.right);
                var v=dir*V.up;
                p.Beam(i%2==1?Black:Wheel,new V(s*.142f,0,0)+v*.067f,new V(s*.128f,0,0)+dir*new V(0,.24f,.023f),.035f,.054f);
                p.Ring(Alloy,new V(.151f*s,0,0)+v*.068f,q,.008f,0,.009f,6);
            }
            for(int i=0;i<34;i++){
                var rad=Quaternion.AngleAxis(i*360/34f,V.right);
                p.Block(Black,rad*V.up*.385f,new V(.237f,.008f,.021f),rad*Quaternion.Euler(0,13,0));
            }
            return p.Finish(s<0?"左轮":"右轮",root);
        }
        static void Chassis(TideCar car)
        {
            var root=car.transform;
            var rb=car.GetComponent<Rigidbody>();
            rb.mass=1530;rb.interpolation=RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
            rb.linearDamping=.048f;rb.angularDamping=1.36f;
            const string surfacePath=Folder+"/滑动护板.physicMaterial";
            var pm=AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(surfacePath);
            if(!pm){
                pm=new PhysicsMaterial("滑动护板"){staticFriction=.12f,dynamicFriction=.14f,bounciness=.012f,frictionCombine=PhysicsMaterialCombine.Minimum};
                AssetDatabase.CreateAsset(pm,surfacePath);
            }
            void Shape(V center,V size){
                var b=car.gameObject.AddComponent<BoxCollider>();
                b.center=center;b.size=size;b.sharedMaterial=pm;
            }
            Shape(new V(0,.629f,0),new V(2.044f,.613f,4.706f));
            Shape(new V(0,1.184f,-.332f),new V(1.716f,.818f,1.719f));
            Shape(new V(0,1.025f,-.284f),new V(1.827f,.343f,2.532f));
            car.车轮=new WheelCollider[4];car.轮毂=new Transform[4];
            for(int j=0;j<4;j++){
                int s=j%2==0?-1:1;
                var center=new V(s*.913f,.39f,j<2?1.465f:-1.465f);
                var t=Child(root,(j<2?"前":"后")+(s<0?"左":"右")+"悬挂");
                t.localPosition=center+V.up*.201f;
                var w=t.gameObject.AddComponent<WheelCollider>();w.mass=36;w.radius=.39f;
                w.suspensionDistance=.263f;w.forceAppPointDistance=.17f;w.wheelDampingRate=.62f;
                w.suspensionSpring=new JointSpring{spring=43400,damper=5210,targetPosition=.56f};
                var f=w.forwardFriction;f.stiffness=1.36f;w.forwardFriction=f;
                var side=w.sidewaysFriction;side.stiffness=1.46f;w.sidewaysFriction=side;
                var mesh=j<2?Rim(root,s):Object.Instantiate(car.轮毂[j-2],root);
                mesh.name=(j<2?"前":"后")+(s<0?"左":"右")+"轮";mesh.localPosition=center;
                car.车轮[j]=w;car.轮毂[j]=mesh;
            }
            car.障碍=car.gameObject.AddComponent<NavMeshObstacle>();
            car.障碍.shape=NavMeshObstacleShape.Box;car.障碍.center=new V(0,.85f,0);car.障碍.size=new V(2.09f,1.66f,4.84f);
            car.障碍.carving=true;car.障碍.carveOnlyStationary=true;car.障碍.carvingTimeToStationary=.42f;
        }
        public static GameObject MakeCar()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("请先退出运行模式");
            if(!AssetDatabase.IsValidFolder(Folder))AssetDatabase.CreateFolder("Assets/DarkWoods/Vehicles","Art");
            MakePaints();
            var preview=EditorSceneManager.NewPreviewScene();
            try{
                var obj=new GameObject("潮汐09");SceneManager.MoveGameObjectToScene(obj,preview);
                var car=obj.AddComponent<TideCar>();Shell(car);Cabin(car);Chassis(car);
                var prefab=PrefabUtility.SaveAsPrefabAsset(obj,CarPath);
                if(!prefab)throw new IOException(CarPath);
                foreach(string id in AssetDatabase.FindAssets("",new[]{Folder}))
                    AssetDatabase.SaveAssetIfDirty(AssetDatabase.LoadMainAssetAtPath(AssetDatabase.GUIDToAssetPath(id)));
                return prefab;
            }finally{EditorSceneManager.ClosePreviewScene(preview);}
        }
        [MenuItem("GameObject/极性关卡/可驾驶载具  潮汐 09",false,13)]
        static void Place()
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(CarPath);
            if(!prefab)prefab=MakeCar();
            var cam=SceneView.lastActiveSceneView?.camera;
            var p=Vector3.zero;
            if(cam){
                var ray=cam.ViewportPointToRay(new V(.5f,.5f,0));
                p=Physics.Raycast(ray,out var surface,1200,~0,QueryTriggerInteraction.Ignore)?surface.point:ray.GetPoint(8);
            }
            var instance=(GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.transform.position=p+V.up*.09f;
            Undo.RegisterCreatedObjectUndo(instance,"放置驾驶载具");
            Selection.activeGameObject=instance;
        }
        public static string Install()
        {
            var scene=SceneManager.GetActiveScene();
            if(scene.path!=BreakwaterBuilder.SceneFile||scene.isDirty||EditorApplication.isPlayingOrWillChangePlaymode)return "当前场景有改动或未打开灰潮港";
            var prefab=MakeCar();
            if(scene.GetRootGameObjects().Any(o=>o.name==Dock))return "车库已存在";
            var root=new GameObject(Dock);
            void Spot(string name,float x,float y,float z,float angle){
                var car=(GameObject)PrefabUtility.InstantiatePrefab(prefab,root.transform);
                car.name=name;
                car.transform.SetPositionAndRotation(new V(x,y,z),Quaternion.Euler(0,angle,0));
                PrefabUtility.RecordPrefabInstancePropertyModifications(car.transform);
            }
            var carSpot=HarbourGrid.Layout.Car;
            Spot("潮汐 09 · 十字路口",carSpot.x,carSpot.y,carSpot.z,180);
            Spot("潮汐 09 · 地下车库",125,-5.17f,-39.3f,-90);
            Spot("潮汐 09 · 货运码头",197,.20f,-365,90);
            Undo.RegisterCreatedObjectUndo(root,"添加灰潮港载具");
            EditorSceneManager.MarkSceneDirty(scene);
            if(!EditorSceneManager.SaveScene(scene)) throw new IOException(scene.path);
            return "已保存 3 辆载具 / "+CarPath;
        }
    }
}

