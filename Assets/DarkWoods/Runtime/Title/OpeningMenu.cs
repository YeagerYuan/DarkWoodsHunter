using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.Video;

namespace DarkWoods.Opening
{
    // All dimensions live on the scene's RectTransforms. The scene owns its own input and time.
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed partial class OpeningMenu : MonoBehaviour
    {
        public const string Path="Assets/DarkWoods/Game/Scenes/开始界面.unity";
        public const string Prologue="新手教程关_巨构版", Harbour="修普诺斯港";
        public const string Unlock="DWH.Story.Port";
        public enum PistolStyle { 单独渲染, 融入人物剪影 }
        [HideInInspector] public PistolStyle pistolStyle=PistolStyle.单独渲染;
        public enum Page { 首页, 章节选择, 游戏设置, 退出确认 }
        public enum ActionId { 开始游戏, 游戏设置, 退出游戏, 序章, 港区, 返回, 灵敏度, 环境音量, 语音, 分辨率, 全屏, 应用显示, 确认退出, 新游戏, 大师模式, 普通模式, 剧情模式 }
        [Serializable] public class Entry
        {
            public ActionId action;
            public RectTransform rect;
            public Text label, value;
            public Image bar, pip, rail, fill, track;
            public bool Slider=>action is ActionId.灵敏度 or ActionId.环境音量 or ActionId.语音;
        }
        [Serializable] public class Sheet
        {
            public RectTransform rect;
            public Entry[] items;
        }
        [HideInInspector] public RawImage backdrop;
        [HideInInspector] public Camera ui;
        [HideInInspector] public RectTransform actor, bird, logo, blossom, farWing, nearWing, tail, chassis;
        [HideInInspector] public Sheet[] pages;
        [HideInInspector] public Shader composition, capture;
        [HideInInspector] public Texture2D still;
        [HideInInspector] public VideoClip harbourLoop;
        [HideInInspector] public GameObject lan, pistol;
        [HideInInspector] public Font fallback;
        [HideInInspector] public bool reveal;
        [HideInInspector] public float radius=104, birdSize=1, petals=1, tempo=1;
        [HideInInspector] public Page editPage;
        [HideInInspector] public float editTime=2.6f;
        public Page Current{get;private set;}
        public int Selected{get;private set;}
        public bool EndingPlaying {get; private set;}
        public bool PlayingFilm=>player && player.isPlaying && player.frame>=0;
        public float Clock{get;private set;}
        public bool Unlocked=>PlayerPrefs.GetInt(Unlock)==1;
        static readonly Color ivory=new Color32(239,235,223,255),ink=new Color32(28,28,25,255), muted=new Color32(156,155,148,255);
        static readonly string[] Prefs={"DarkWoods.Mouse","DWH.Sound","DWH.Sonny"};
        readonly float[] amounts=new float[3];
        Sheet Active=>Current==Page.章节选择 && chapterSheet!=null ? chapterSheet : pages[(int)Current];
        Vector2Int[] sizes;
        int size,drag=-1;
        bool full,started,loading;
        Vector2 lastPointer=new(-500,-500);
        Font serif;
        VideoPlayer player;
        StagePortrait stage;
        Material paper;
        Page back;
        public event Action<string> Loading;

        void OnEnable()
        {
            if(!backdrop || !ui || !lan || !harbourLoop)return;
            if(!Application.isPlaying)
            {
#if UNITY_EDITOR
                UnityEditor.EditorApplication.delayCall+=EditorStill;
#endif
                return;
            }
            Begin();
        }
#if UNITY_EDITOR
        void EditorStill()
        {
            if(!this || !isActiveAndEnabled || Application.isPlaying || !gameObject.scene.isLoaded || UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode)return;
            Begin();
        }
#endif
        void Begin()
        {
            if(started)return;
            started=true;
            if(Application.isPlaying){
                Time.timeScale=1;AudioListener.pause=false;Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
                AudioListener.volume=PlayerPrefs.GetFloat("DWH.Sound",1);
                serif=Font.CreateDynamicFontFromOSFont(new[]{"STZhongsong","SimSun","Songti SC","Noto Serif CJK SC"},42);
                foreach(var text in GetComponentsInChildren<Text>(true)){
                    if(serif)text.font=serif;
                    // Supersample the glyphs for the Game view at fractional Canvas scales.
                    var box=text.rectTransform;
                    box.sizeDelta*=3;box.localScale/=3;text.fontSize*=3;
                }
            }
            paper=new Material(composition){hideFlags=HideFlags.HideAndDontSave};
            paper.SetTexture("_Harbour",still);
            backdrop.material=paper;
            stage=new StagePortrait(this);
            paper.SetTexture("_Figure",stage.Frame);
            if(Application.isPlaying){
                player=stage.Root.AddComponent<VideoPlayer>();
                player.playOnAwake=false;
                player.renderMode=VideoRenderMode.APIOnly;player.source=VideoSource.VideoClip;
                player.clip=harbourLoop;player.audioOutputMode=VideoAudioOutputMode.None;
                player.timeUpdateMode=arrival.HasValue?VideoTimeUpdateMode.UnscaledGameTime:VideoTimeUpdateMode.GameTime;
                player.isLooping=true;player.skipOnDrop=true;player.waitForFirstFrame=true;
                player.errorReceived+=VideoError;player.Play();
            }
            Arrival();
            Show(Application.isPlaying?Page.首页:editPage);
            Paint(Application.isPlaying?0:editTime,new(-2000,-2000));
        }
        void VideoError(VideoPlayer source,string message)
        {
            Debug.LogWarning("港区视频暂不可用，显示首帧。"+message);
            if(paper)paper.SetTexture("_Harbour",still);
        }
        void OnDisable()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.delayCall-=EditorStill;
#endif
            if(player){player.errorReceived-=VideoError;player.Stop();}
            if(backdrop && backdrop.material==paper)backdrop.material=null;
            stage?.Dispose();stage=null;
            if(paper)StagePortrait.Free(paper);
            if(started && player){
                foreach(var label in GetComponentsInChildren<Text>(true)){
                    label.font=fallback;
                    label.rectTransform.sizeDelta/=3;label.rectTransform.localScale*=3;
                    label.fontSize/=3;
                }
            }
            if(serif)StagePortrait.Free(serif);
            started=false;
        }
        void Options()
        {
            for(int i=0;i<3;i++)amounts[i]=PlayerPrefs.GetFloat(Prefs[i],1);
            var current=new Vector2Int(Screen.width,Screen.height);
            sizes=Screen.resolutions.Select(r=>new Vector2Int(r.width,r.height)).Where(v=>v.x>=960 && v.y>=540)
                .Concat(new[]{new Vector2Int(1280,720),new Vector2Int(1600,900),new Vector2Int(1920,1080)}
                .Where(s=>s.x<=Screen.currentResolution.width && s.y<=Screen.currentResolution.height))
                .Append(current).Distinct().OrderBy(v=>v.x).ThenBy(v=>v.y).ToArray();
            size=Array.IndexOf(sizes,current);full=Screen.fullScreen;
        }
        public void Show(Page page)
        {
            if(page==Page.退出确认)back=Current;
            Current=page;Selected=0;drag=-1;
            logo.gameObject.SetActive(page!=Page.游戏设置);
            for(int i=0;i<pages.Length;i++)pages[i].rect.gameObject.SetActive(i==(int)page);
            if(page==Page.游戏设置)Options();
            if(Application.isPlaying && page==Page.章节选择)ConfigureChapters();
            Refresh();
        }
        static int Index(Entry e)=>(int)e.action-(int)ActionId.灵敏度;
        static float Fraction(int i,float v)=>i==0?Mathf.InverseLerp(.1f,4,v):v;
        void Refresh(){
            for(int i=0;i<Active.items.Length;i++)
            {
                var e=Active.items[i];
                bool locked=e.action==ActionId.港区 && !Unlocked;
                bool focus=i==Selected;
                e.bar.enabled=e.pip.enabled=e.rail.enabled=focus;
                e.label.color=focus ? ink : locked ? muted : ivory;
                if(e.action==ActionId.港区)e.label.text=locked?"修普诺斯港     ·     未解锁":"修普诺斯港";
                if(!e.value)continue;
                e.value.color=focus?ink:ivory;
                if(e.Slider){
                    int j=Index(e);float v=amounts[j];
                    e.value.text=j==0?v.ToString("0.00"):v.ToString("0%");
                    e.fill.rectTransform.anchorMax=new Vector2(Fraction(j,v),1);
                    e.fill.color=focus?ink:ivory;
                    e.fill.transform.GetChild(0).GetComponent<Image>().color=e.fill.color;
                    e.track.color=focus?new Color(0,0,0,.18f):new Color(1,1,1,.21f);
                }
                if(e.action==ActionId.分辨率)e.value.text="<  "+sizes[size].x+" × "+sizes[size].y+"  >";
                if(e.action==ActionId.全屏)e.value.text=full?"<   全屏   >":"<   窗口化   >";
            }
        }
        void Adjust(Entry e,float pct)
        {
            int i=Index(e);
            float v=amounts[i]=i==0?Mathf.Lerp(.1f,4,pct):Mathf.Clamp01(pct);
            PlayerPrefs.SetFloat(Prefs[i],v);
            if(i==1)AudioListener.volume=v;
            Refresh();
        }
        void Load(string name)
        {
            if(loading)return;
            PlayerPrefs.Save();
            loading=true;
            Loading?.Invoke(name);
            if(!ChapterEntry.Load(name, pendingMode))loading=false;
        }
        void Return(){
            if(Current==Page.章节选择 && BackFromChapters())return;
            if(Current==Page.游戏设置)PlayerPrefs.Save();
            if(Current==Page.首页)Show(Page.退出确认);
            else Show(Current==Page.退出确认?back:Page.首页);
        }
        public void Press(ActionId id,int dir=1)
        {
            switch(id){
                case ActionId.开始游戏: StartCampaign();break;
                case ActionId.新游戏: ChooseDifficulty();break;
                case ActionId.大师模式: case ActionId.普通模式: case ActionId.剧情模式:
                    SelectMode(id);break;
                case ActionId.游戏设置: Show(Page.游戏设置);break;
                case ActionId.退出游戏: Show(Page.退出确认);break;
                case ActionId.序章: Load(Prologue);break;
                case ActionId.港区: if(Unlocked)Load(Harbour);break;
                case ActionId.返回: Return();break;
                case ActionId.分辨率:size=(size+sizes.Length+dir)%sizes.Length;Refresh();break;
                case ActionId.全屏:full=!full;Refresh();break;
                case ActionId.应用显示:
                    var s=sizes[size];
                    Screen.SetResolution(s.x,s.y,full?FullScreenMode.FullScreenWindow:FullScreenMode.Windowed);
                    PlayerPrefs.Save();break;
                case ActionId.确认退出:
                    PlayerPrefs.Save();
#if UNITY_EDITOR
                    UnityEditor.EditorApplication.isPlaying=false;
#else
                    Application.Quit();
#endif
                    break;
            }
        }
        static float Horizontal(RectTransform rect,Vector2 point,Camera camera){
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rect,point,camera,out var local);
            return Mathf.InverseLerp(rect.rect.xMin,rect.rect.xMax,local.x);
        }
        void InputTick(Vector2 point)
        {
            var k=Keyboard.current;var m=Mouse.current;var pad=Gamepad.current;
            if(k?.escapeKey.wasPressedThisFrame==true || pad?.buttonEast.wasPressedThisFrame==true){Return();return;}
            var items=Active.items;
            bool click=m?.leftButton.wasPressedThisFrame==true;
            if(m?.leftButton.isPressed!=true)drag=-1;
            if(drag>=0){Adjust(items[drag],Horizontal(items[drag].track.rectTransform,point,ui));return;}
            if(point!=lastPointer || click){
                lastPointer=point;
                for(int i=0;i<items.Length;i++){
                    var e=items[i];if(!RectTransformUtility.RectangleContainsScreenPoint(e.rect,point,ui))continue;
                    if(i!=Selected){Selected=i;Refresh();}
                    if(!click)break;
                    if(e.Slider){
                        if(Horizontal(e.rect,point,ui)>.33f){
                            drag=i;Adjust(e,Horizontal(e.track.rectTransform,point,ui));
                        }
                    }else Press(e.action,Horizontal(e.rect,point,ui)<.72f?-1:1);
                    return;
                }
            }
            int step=(k?.downArrowKey.wasPressedThisFrame==true || pad?.dpad.down.wasPressedThisFrame==true)?1:
                (k?.upArrowKey.wasPressedThisFrame==true || pad?.dpad.up.wasPressedThisFrame==true)?-1:0;
            if(step!=0){Selected=(Selected+step+items.Length)%items.Length;Refresh();}
            var cur=items[Selected];
            int dir=(k?.rightArrowKey.wasPressedThisFrame==true || pad?.dpad.right.wasPressedThisFrame==true)?1:
                (k?.leftArrowKey.wasPressedThisFrame==true || pad?.dpad.left.wasPressedThisFrame==true)?-1:0;
            if(dir!=0){
                if(cur.Slider)Adjust(cur,Fraction(Index(cur),amounts[Index(cur)])+dir*.025f);
                else if(cur.action is ActionId.分辨率 or ActionId.全屏)Press(cur.action,dir);
            }else if(k?.enterKey.wasPressedThisFrame==true || k?.spaceKey.wasPressedThisFrame==true || pad?.buttonSouth.wasPressedThisFrame==true)Press(cur.action);
        }
        void LateUpdate()
        {
            if(!started || loading || stage==null)return;
            if(!Application.isPlaying){
                if(Current!=editPage)Show(editPage);
                Paint(editTime,new(-2000,-2000));
                return;
            }
            Vector2 point=Mouse.current!=null?Mouse.current.position.ReadValue():new(-2000,-2000);
            float dt=Mathf.Min(EndingPlaying?Time.deltaTime:Time.unscaledDeltaTime,.08f);
            if(EndingPlaying)filmTime+=dt;
            else InputTick(point);
            if(!loading)Paint(Clock+dt,point);
        }
        public void Paint(float time,Vector2 pointer){
            Clock=time;
            float t=time*tempo;
            stage.Pose(t,EndingPlaying?filmTime:-1,lostCity,ui.aspect);
            if(PlayingFilm && player.texture)paper.SetTexture("_Harbour",player.texture);
            var r=backdrop.rectTransform;
            Vector2 span=r.rect.size;
            Vector2 centre=r.InverseTransformPoint(actor.TransformPoint(actor.rect.center));
            var scale=actor.rect.height*actor.localScale.y;
            paper.SetVector("_Placement",new Vector4(centre.x,centre.y,scale,actor.rect.width*actor.localScale.x));
            paper.SetVector("_Size",new Vector4(span.x,span.y,petals,time));
            Vector2 title=r.InverseTransformPoint(logo.TransformPoint(logo.rect.center));
            paper.SetVector("_Logo",new Vector4(title.x,title.y,logo.rect.width*.5f,logo.gameObject.activeSelf?logo.rect.height*.5f:0));
            RectTransformUtility.ScreenPointToLocalPointInRectangle(r,pointer,ui,out var cursor);
            paper.SetVector("_Lens",new Vector4(cursor.x,cursor.y,radius,reveal?1:0));
            paper.SetFloat("_MergeWeapon",pistolStyle==PistolStyle.融入人物剪影?1:0);
            paper.SetFloat("_Sheet",Current==Page.首页?0:1);
            float beat=Mathf.Sin(time*13.8f+.37f*Mathf.Sin(time*3.7f));
            void Flap(RectTransform tr,float angle,float thin){
                tr.localRotation=Quaternion.Euler(0,0,angle);
                tr.localScale=new Vector3(1,thin,1);
            }
            Flap(nearWing,beat*27-5,.82f+.18f*beat);
            Flap(farWing,beat*18+9,.77f+.2f*beat);
            Flap(tail,3.4f*Mathf.Sin(3.3f*time),1);
            chassis.anchoredPosition=new Vector2(4*Mathf.Cos(time*1.82f),6*Mathf.Sin(time*2.34f)+1.5f*beat);
            chassis.localScale=Vector3.one*birdSize;
            if(EndingPlaying)CloseUp();
            chassis.localRotation=Quaternion.Euler(0,0,2.5f*Mathf.Cos(time*3.1f));
        }
    }
}
