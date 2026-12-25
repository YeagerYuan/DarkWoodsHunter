using System;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace DarkWoods
{
    public partial class HunterHUD
    {
        const string TutorialScene="新手教程关_巨构版", PortScene="修普诺斯港";
        const string PortUnlocked="DWH.Story.Port";
        static bool titleShown;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetTitle()=>titleShown=false;

        VisualElement menu;
        bool atTitle, previousPause;
        float previousScale;
        int dismissed=-1;
        Action menuBack;
        internal bool MenuOpen=>menu!=null;
        float speechLevel=1;
        void SetupPlayerMenu()
        {
            h.playerMenu=this;
            AudioListener.volume=PlayerPrefs.GetFloat("DWH.Sound",1);
            speechLevel=PlayerPrefs.GetFloat("DWH.Sonny",1);
            if(!Application.isEditor && !titleShown && h.Prologue && gameObject.scene.buildIndex==0)
            {
                titleShown=true;
                OpenPlayerMenu(true);
            }
        }

        internal bool MenuInput()
        {
            if(dismissed==Time.frameCount)return true;
            bool esc=Keyboard.current?.escapeKey.wasPressedThisFrame==true;
            if(MenuOpen)
            {
                if(esc)menuBack?.Invoke();
                return true;
            }
            if(!esc || h.bag || h.wheel || h.map || h.tuning || (modal && modalCancel!=null))return false;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if(h.dev && h.dev.Popup)return false;
#endif
            OpenPlayerMenu(false);
            return true;
        }

        void OpenPlayerMenu(bool title)
        {
            if(MenuOpen)return;
            previousScale=Time.timeScale;
            previousPause=AudioListener.pause;
            Time.timeScale=0;
            AudioListener.pause=true;
            h.Lock(false);
            atTitle=title;
            Show(battle,false);Show(bag,false);Show(wheel,false);Show(settings,false);
            menu=Node(root,new VisualElement{name="player-menu"},"stretch");
            menu.AddToClassList("pause-shade");
            if(title)TitlePage();else Preferences();
        }

        void ClosePlayerMenu()
        {
            if(!MenuOpen)return;
            PlayerPrefs.Save();
            menu.RemoveFromHierarchy();menu=null;menuBack=null;
            dismissed=Time.frameCount;
            Time.timeScale=previousScale;
            AudioListener.pause=previousPause;
            if(h)h.Lock(!h.StoryLocked && !h.bag && !h.tuning && !h.map);
        }

        void LoadChapter(string scene)
        {
            ClosePlayerMenu();
            ReleaseStory();
            Time.timeScale=1;AudioListener.pause=false;
            SceneManager.LoadScene(scene);
        }

        VisualElement MenuSheet(string heading, string subtitle)
        {
            menu.Clear();
            var sheet=Node(menu,new VisualElement(),"pause-sheet");
            Node(sheet,new Label(subtitle),"pause-tag");
            Node(sheet,new Label(heading),"pause-title");
            return sheet;
        }

        static Button Command(VisualElement parent,string text,Action action,bool primary=false)
        {
            var button=Node(parent,new Button(action){text=text,focusable=false},"pause-button");
            if(primary)button.AddToClassList("pause-primary");
            return button;
        }

        void TitlePage()
        {
            atTitle=true;menuBack=null;
            var page=MenuSheet("黑暗森林猎手","D A R K    W O O D S    /    H U N T E R");
            page.AddToClassList("front-page");
            var backdrop=new VisualElement {pickingMode=PickingMode.Ignore};
            backdrop.AddToClassList("stretch");
            backdrop.generateVisualContent+=PaintVault;
            menu.Insert(0,backdrop);
            Command(page,"开始游戏     /     斯瓦尔巴",()=>LoadChapter(TutorialScene),true);
            if(PlayerPrefs.GetInt(PortUnlocked)==1 && Application.CanStreamedLevelBeLoaded(PortScene))
                Command(page,"重玩修普诺斯港",()=>LoadChapter(PortScene));
            Command(page,"游戏设置",Preferences);
            Command(page,"退出游戏",()=>Confirm(true));
        }

        void Confirm(bool quit)
        {
            var page=MenuSheet(quit?"退出游戏？":"返回主菜单？","黑 暗 森 林 猎 手     /     确 认");
            if(!atTitle)Node(page,new Label("本次关卡进度将丢失。已收录的卡片和设置会保留。"),"pause-note");
            Command(page,quit?"确认退出":"返回主菜单",()=>{
                PlayerPrefs.Save();
                if(!quit){TitlePage();return;}
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying=false;
#else
                Application.Quit();
#endif
            },true);
            menuBack=atTitle?TitlePage:Preferences;
            Command(page,"取消",menuBack);
        }

        void Preferences()
        {
            menuBack=atTitle?TitlePage:ClosePlayerMenu;
            var page=MenuSheet(atTitle?"游戏设置":"游戏暂停",h.Prologue?"01    /    斯 瓦 尔 巴":"02    /    修 普 诺 斯 港");
            void Level(string label,string key,float value,float min,float max,Action<float> apply)
            {
                var row=Node(page,new VisualElement(),"pause-row");
                Node(row,new Label(label),"pause-label");
                var slider=Node(row,new Slider(min,max){value=value,name=key},"pause-slider");
                string Format(float n)=>max>1?n.ToString("0.00"):n.ToString("0%");
                var readout=Node(row,new Label(Format(value)),"pause-value");
                slider.RegisterValueChangedCallback(e=>{
                    apply(e.newValue);readout.text=Format(e.newValue);PlayerPrefs.SetFloat(key,e.newValue);
                });
            }
            Level("鼠标灵敏度","DarkWoods.Mouse",h.sensitivity,.1f,4,v=>h.sensitivity=v);
            Level("环境与音效","DWH.Sound",AudioListener.volume,0,1,v=>AudioListener.volume=v);
            Level("Sonny 语音","DWH.Sonny",speechLevel,0,1,v=>{
                speechLevel=v;
                if(voice)voice.volume=baseVoiceVolume*v;
            });
            var current=new Vector2Int(Screen.width,Screen.height);
            var sizes=Screen.resolutions.Where(r=>r.width>=960 && r.height>=540)
                .Select(r=>new Vector2Int(r.width,r.height)).Append(current)
                .Concat(new[]{new Vector2Int(1280,720),new Vector2Int(1600,900),new Vector2Int(1920,1080)}
                .Where(s=>s.x<=Screen.currentResolution.width && s.y<=Screen.currentResolution.height))
                .Distinct().OrderBy(v=>v.x).ThenBy(v=>v.y).ToList();
            int index=sizes.IndexOf(current);
            bool full=Screen.fullScreen;
            var display=Node(page,new VisualElement(),"pause-row");
            Node(display,new Label("分辨率"),"pause-label");
            var value=new Label();
            void Shift(int step)
            {
                index=(index+step+sizes.Count)%sizes.Count;
                value.text=$"{sizes[index].x} × {sizes[index].y}";
            }
            Command(display,"<",()=>Shift(-1));
            Node(display,value,"pause-resolution");Shift(0);
            Command(display,">",()=>Shift(1));
            var mode=Node(page,new VisualElement(),"pause-row");
            Node(mode,new Label("显示模式"),"pause-label");
            string Mode()=>full?"全屏":"窗口化";
            var toggle=Command(mode,Mode(),null);
            toggle.clicked+=()=>{full=!full;toggle.text=Mode();};
            Command(mode,"应用显示",()=>{
                var size=sizes[index];
                Screen.SetResolution(size.x,size.y,full?FullScreenMode.FullScreenWindow:FullScreenMode.Windowed);
                PlayerPrefs.Save();
            });
            Node(page,new Label("音量和灵敏度即时生效，切换显示模式后请点「应用显示」。"),"pause-note");
            Command(page,atTitle?"返回主菜单":"继续游戏     /     Esc",menuBack,true);
            if(!atTitle)Command(page,"返回主菜单",()=>Confirm(false));
            Command(page,"退出游戏",()=>Confirm(true));
        }

        // Distant pylons and the vault lift, drawn in panel coordinates at any aspect ratio.
        static void PaintVault(MeshGenerationContext ctx)
        {
            var p=ctx.painter2D; var r=ctx.visualElement.contentRect;
            float w=r.width,h=r.height;
            if(w<1||h<1)return;
            Vector2 Pt(float x,float y)=>new(w*.72f+x*h,y*h);
            void Shape(Color c,params Vector2[] v){
                p.fillColor=c;p.BeginPath();p.MoveTo(v[0]);
                for(int i=1;i<v.Length;i++)p.LineTo(v[i]);
                p.ClosePath();p.Fill();
            }
            void Box(float x,float y,float a,float b,Color c)=>Shape(c,Pt(x,y),Pt(a,y),Pt(a,b),Pt(x,b));
            Color ink=new Color32(12,24,29,255),face=new Color32(43,63,67,255),mist=new Color32(165,185,181,255),amber=new Color32(255,195,94,255);
            for(int i=0;i<72;i++)Box(-5,i/72f,5,(i+1.5f)/72f,Color.Lerp(mist,face,Mathf.Abs(i/72f-.42f)*1.25f));
            var rand=new System.Random(31);
            for(int i=-18;i<18;i++){
                float x=i*.085f,y=.32f+(float)rand.NextDouble()*.32f;
                Box(x,y,x+.065f,1,Color.Lerp(mist,face,.22f+(float)rand.NextDouble()*.22f));
            }
            for(int i=0;i<6;i++){
                float x=.14f+i*.11f;
                Box(x,.37f,x+.028f,1,face);
            }
            Box(-.42f,.355f,4,.39f,face);
            Box(-.09f,.14f,.12f,1,face);Box(.038f,.14f,.12f,1,ink);
            Box(-.122f,.155f,.15f,.246f,ink);Box(-.104f,.25f,.135f,.269f,face);
            Box(-.055f,.07f,-.05f,.16f,face);Box(-.056f,.067f,-.049f,.072f,amber);
            for(int i=0;i<8;i++)Box(-.1f+i*.018f,.207f,-.09f+i*.018f,.212f,amber);
            for(int i=0;i<3;i++)Box(-.07f+i*.028f,.28f,-.062f+i*.028f,.82f,ink);
            Shape(ink,Pt(-.8f,.53f),Pt(.9f,.93f),Pt(.9f,1),Pt(-.8f,.61f));
            Box(-.59f,0,-.44f,1,ink);Box(-.46f,.1f,-.41f,.75f,ink);
            for(int i=0;i<3;i++)Box(-.37f+i*.045f,.67f,-.346f+i*.045f,1,ink);
            for(int i=0;i<100;i++)Box(-5+i*.053f,0,-5+(i+1.1f)*.053f,1,new Color(.018f,.054f,.068f,Mathf.SmoothStep(1,0,(i-80)/17f)*.95f));
        }
    }
}
