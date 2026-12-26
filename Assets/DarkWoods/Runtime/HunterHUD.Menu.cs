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
        const string PortUnlocked=DarkWoods.Opening.OpeningMenu.Unlock;
        VisualElement menu;
        bool previousPause;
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
            OpenPlayerMenu();
            return true;
        }

        void OpenPlayerMenu()
        {
            if(MenuOpen)return;
            previousScale=Time.timeScale;
            previousPause=AudioListener.pause;
            Time.timeScale=0;
            AudioListener.pause=true;
            h.Lock(false);
            Show(battle,false);Show(bag,false);Show(wheel,false);Show(settings,false);
            menu=Node(root,new VisualElement{name="player-menu"},"stretch");
            menu.AddToClassList("pause-shade");
            Preferences();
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

        void Confirm(bool quit)
        {
            var page=MenuSheet(quit?"退出游戏？":"返回主菜单？","终焉之兰     /     确 认");
            Node(page,new Label("本次关卡进度将丢失。已收录的卡片和设置会保留。"),"pause-note");
            Command(page,quit?"确认退出":"返回主菜单",()=>{
                PlayerPrefs.Save();
                if(!quit){LoadChapter(DarkWoods.Opening.OpeningMenu.Path);return;}
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying=false;
#else
                Application.Quit();
#endif
            },true);
            menuBack=Preferences;
            Command(page,"取消",menuBack);
        }

        void Preferences()
        {
            menuBack=ClosePlayerMenu;
            var page=MenuSheet("游戏暂停",h.Prologue?"01    /    斯 瓦 尔 巴":"02    /    修 普 诺 斯 港");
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
            Command(page,"继续游戏     /     Esc",menuBack,true);
            Command(page,"返回主菜单",()=>Confirm(false));
            Command(page,"退出游戏",()=>Confirm(true));
        }
    }
}
