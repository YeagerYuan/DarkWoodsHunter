using System;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace DarkWoods
{
    /// <summary>One speaker per local story channel. No collider, input map, or scene asset required.</summary>
    internal sealed partial class SonnyProjection : IDisposable
    {
        readonly Hunter hunter;
        readonly Camera camera;
        readonly bool tutorial;
        readonly Transform bot;
        readonly RectTransform paper, pointer, arrow;
        readonly TextMeshProUGUI speech, prompt;
        readonly RectTransform[] keys = new RectTransform[3];
        readonly TextMeshProUGUI[] answers = new TextMeshProUGUI[3];
        readonly CanvasGroup[] opacity = new CanvasGroup[3];
        readonly RaycastHit[] hits = new RaycastHit[16];
        readonly TMP_FontAsset font;
        readonly Material ribbon, numerals;
        static readonly float[] CandidateTurns = { 0, 72, -72, 180 };
        static Color Shadow(float opacity)
        {
            var color=EndflowerUI.Obsidian;
            color.a=opacity;
            return color;
        }

        SonnyLine line;
        TMP_MeshInfo[] clean;
        int page=-1,chosen=-1;
        float choiceAt;
        internal const float ChoiceFeedback=.14f;
        const float ReplyWidth=690, NumberSpace=96, ReplySize=30;
        float started, age, span, asked;
        Vector3 velocity, paperVelocity;
        Vector3 replyCenter;
        bool rightHanded, placed;
        internal bool Choosing { get; private set; }
        internal bool Speaking => line!=null && Time.time-started<line.Duration;
        float Height => Mathf.Max(900,1180/camera.aspect);
        float Width => Height*camera.aspect;
        float Frustum(float distance) => 2*distance*Mathf.Tan(.5f*camera.fieldOfView*Mathf.Deg2Rad);

        public SonnyProjection(Hunter player)
        {
            hunter=player;
            camera=player.eye;
            tutorial=player.Prologue || player.gameObject.scene.name=="新手教程关";
            bot=new GameObject("Sonny").transform;
            SonnyFlightVisual.Attach(bot);

            // Use the same embeddable CJK source as the combat HUD. One dynamic atlas per scene.
            font=TMP_FontAsset.CreateFontAsset(HunterHUD.UiFont,64,8,GlyphRenderMode.SDFAA,2048,2048);
            font.name="Sonny · Noto SC";
            var ink=font.material;
            ink.shader=Resources.Load<Shader>("DarkWoodsUI/SonnyInk");
            ink.name="Sonny · 字幕";
            ink.renderQueue=4050;
            ink.EnableKeyword("OUTLINE_ON");
            ink.EnableKeyword("UNDERLAY_ON");
            ink.SetFloat("_FaceDilate",.095f);
            ink.SetColor("_OutlineColor",Shadow(.92f));
            ink.SetFloat("_OutlineWidth",.157f);
            ink.SetFloat("_OutlineSoftness",.04f);
            ink.SetColor("_UnderlayColor",Shadow(.87f));
            ink.SetFloat("_UnderlayDilate",.16f);
            ink.SetFloat("_UnderlaySoftness",.49f);
            ink.SetFloat("_UnderlayOffsetY",-.31f);
            numerals=new Material(ink){name="Sonny · 编号"};
            numerals.SetFloat("_FaceDilate",.22f);
            numerals.SetFloat("_OutlineWidth",0f);
            numerals.SetColor("_UnderlayColor",Color.clear);
            ribbon=new Material(Resources.Load<Shader>("DarkWoodsUI/SonnyChoice"));
            ribbon.SetColor("_KeyFace",EndflowerUI.Ivory);
            ribbon.SetColor("_KeyEdge",EndflowerUI.Obsidian);

            paper=CanvasAt("悬浮对白",bot);
            speech=Label(paper,"话音",35,820,116,EndflowerUI.Ivory);
            speech.richText=false;
            speech.characterSpacing=2f;
            speech.OnPreRenderText+=ApplyWhenRebuilt;
            prompt=Label(paper,"提问",37,980,115,EndflowerUI.Ivory);
            prompt.richText=false;
            for(int i=0;i<3;i++)
            {
                var key=keys[i]=Rect(paper,"回应 "+(i+1),ReplyWidth,84);
                opacity[i]=key.gameObject.AddComponent<CanvasGroup>();
                var cap=Rect(key,"键帽",70,70);
                cap.anchorMin=cap.anchorMax=new Vector2(0,.5f);
                cap.anchoredPosition=new Vector2(41,0);
                var image=cap.gameObject.AddComponent<Image>();
                image.raycastTarget=false;
                image.material=ribbon;
                var digit=Label(key,"编号",43,70,75,EndflowerUI.Ink);
                digit.fontSharedMaterial=numerals;
                digit.text=(i+1).ToString();
                digit.rectTransform.anchorMin=digit.rectTransform.anchorMax=cap.anchorMin;
                digit.rectTransform.anchoredPosition=new Vector2(41,1);
                var answer=answers[i]=Label(key,"内容",ReplySize,ReplyWidth-NumberSpace,78,EndflowerUI.Ivory);
                answer.alignment=TextAlignmentOptions.MidlineLeft;
                answer.rectTransform.anchorMin=new Vector2(0,.5f);
                answer.rectTransform.anchorMax=new Vector2(1,.5f);
                answer.rectTransform.sizeDelta=new Vector2(-NumberSpace,78);
                answer.rectTransform.anchoredPosition=new Vector2(NumberSpace*.5f,0);
                answer.enableAutoSizing=false;
            }
            pointer=CanvasAt("Sonny 方位",null);
            Label(pointer,"转回",23,170,42,EndflowerUI.Ivory).text="转向 Sonny";
            var icon=Label(pointer,"方向",39,80,80,EndflowerUI.WarnAmber);
            icon.text="▶";
            arrow=icon.rectTransform;
            pointer.gameObject.SetActive(false);
            ShowReplies(false);
            paper.gameObject.SetActive(false);
            if(!tutorial)bot.gameObject.SetActive(false);
        }

        static RectTransform Rect(Transform parent,string name,float w,float h)
        {
            var rect=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;
            rect.SetParent(parent,false);
            rect.sizeDelta=new Vector2(w,h);
            return rect;
        }

        RectTransform CanvasAt(string name,Transform parent)
        {
            var rect=Rect(parent,name,1600,900);
            var canvas=rect.gameObject.AddComponent<Canvas>();
            canvas.renderMode=RenderMode.WorldSpace;
            canvas.worldCamera=camera;
            canvas.sortingOrder=parent ? 25 : 26;
            canvas.additionalShaderChannels=AdditionalCanvasShaderChannels.TexCoord1 |
                AdditionalCanvasShaderChannels.Normal | AdditionalCanvasShaderChannels.Tangent;
            return rect;
        }

        TextMeshProUGUI Label(RectTransform parent,string name,float size,float w,float h,Color32 color)
        {
            var rect=Rect(parent,name,w,h);
            rect.gameObject.SetActive(false);
            var text=rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.font=font;
            text.fontSharedMaterial=font.material;
            text.fontSize=size;
            text.color=color;
            text.alignment=TextAlignmentOptions.Midline;
            text.textWrappingMode=TextWrappingModes.Normal;
            text.raycastTarget=false;
            text.maskable=false;
            rect.gameObject.SetActive(true);
            return text;
        }

        public void Say(SonnyLine message)
        {
            line=message;
            page=-1;
            clean=null;
            started=Time.time;
        }

        internal void Delay(float seconds){if(line!=null)started+=seconds;}

        public void Stop()
        {
            line=null;
            page=-1;
            clean=null;
            if(paper)paper.gameObject.SetActive(false);
        }

        void ApplyWhenRebuilt(TMP_TextInfo info)
        {
            // TMP can rebuild after LateUpdate when the world canvas changes scale.
            if(line==null || page<0 || Choosing)return;
            clean=info.CopyMeshInfoVertexData();
            line.Animate(info,clean,page,age,span);
        }

        void Type()
        {
            int next=line.At(Time.time-started,out age,out span);
            if(next!=page || clean==null)
            {
                page=next;
                speech.text=line.Page(page);
                speech.ForceMeshUpdate();
                return;
            }
            line.Animate(speech.textInfo,clean,page,age,span);
            speech.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices | TMP_VertexDataUpdateFlags.Colors32);
        }

        float Clearance(Vector3 offset)
        {
            float length=offset.magnitude;
            if(length<=.001f)return 0f;
            int n=Physics.SphereCastNonAlloc(camera.transform.position,.24f,offset/length,hits,length,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            for(int i=0;i<n;i++)
            {
                if(hits[i].transform.IsChildOf(hunter.transform))continue;
                length=Mathf.Min(length,Mathf.Max(.025f,hits[i].distance-.035f));
            }
            return length;
        }

        void Place(Vector3 position,Vector3 up,bool snap)
        {
            bot.position=position;
            Vector3 look=camera.transform.position-position;
            if(look.sqrMagnitude<.001f)return;
            var face=Quaternion.LookRotation(look,up);
            bot.rotation=snap ? face : Quaternion.Slerp(bot.rotation,face,1-Mathf.Exp(-Time.deltaTime*14));
        }

        void Follow()
        {
            var eye=camera.transform;
            bool speaking=Speaking;
            var target=eye.position-hunter.transform.right*.55f-hunter.transform.forward*.14f+
                Vector3.up*(.055f+Mathf.Sin(Time.time*2.41f)*.043f);
            if(speaking)
            {
                // Select a clear shoulder. Keep a stable side until the current sentence ends.
                var left=camera.ViewportToWorldPoint(new Vector3(.235f,.683f,1.55f))-eye.position;
                if(page==-1)
                {
                    var right=camera.ViewportToWorldPoint(new Vector3(.765f,.683f,1.55f))-eye.position;
                    float leftDistance=Clearance(left);
                    rightHanded=leftDistance<1.03f && Clearance(right)>leftDistance+.22f;
                }
                float x=rightHanded ? .765f : .235f;
                target=camera.ViewportToWorldPoint(new Vector3(x+.009f*Mathf.Sin(Time.time*2),
                    .683f+.014f*Mathf.Cos(Time.time*2.72f),1.55f));
            }
            Vector3 from=bot.position;
            var projection=camera.WorldToViewportPoint(from);
            bool snap=!placed || Vector3.SqrMagnitude(from-target)>12f ||
                (speaking && (projection.z<.28f || projection.x<-.1f || projection.x>1.1f));
            if(snap)velocity=paperVelocity=Vector3.zero;
            var next=snap ? target : Vector3.SmoothDamp(from,target,ref velocity,.105f);
            if(speaking)
            {
                var inView=camera.WorldToViewportPoint(next);
                inView.x=rightHanded ? Mathf.Clamp(inView.x,.68f,.87f) : Mathf.Clamp(inView.x,.13f,.32f);
                inView.y=Mathf.Clamp(inView.y,.59f,.79f);
                inView.z=Mathf.Clamp(inView.z,1.02f,1.88f);
                next=camera.ViewportToWorldPoint(inView);
            }
            var desired=next-eye.position;
            float free=Clearance(desired);
            bool visible=speaking ? free>.72f && hunter.Scope==0 : free>.37f;
            // In a tight corner text stays readable rather than clipping the wings through the lens.
            bot.gameObject.SetActive(true);
            if(visible)next=eye.position+desired.normalized*free;
            else next=target;
            SetVisualVisible(visible);
            Place(next,eye.up,snap);
            placed=true;
            paper.gameObject.SetActive(speaking);
            if(!speaking)return;

            Vector3 at=camera.WorldToViewportPoint(bot.position);
            float side=rightHanded ? -1 : 1;
            // Keep short calls close to the shoulder. Long lines clear the raised blade.
            int visiblePage=line.At(Time.time-started,out _,out _);
            float half=Mathf.Min(412f,line.PageLength(visiblePage)*18.5f+10f);
            float edge=(half+34)/Width;
            float join=(182+half)/Width;
            at.x=Mathf.Clamp(at.x+join*side,edge,1-edge);
            bool high=hunter.slot==2 || half>260f || camera.aspect<1.43f;
            at.y=high ? Mathf.Clamp(at.y+.192f,.853f,.89f) : Mathf.Clamp(at.y+.074f,.70f,.79f);
            at.z=Mathf.Max(.3f,at.z*.85f);
            Vector3 anchor=camera.ViewportToWorldPoint(at);
            if(!snap && page>=0)
                anchor=Vector3.SmoothDamp(paper.position,anchor,ref paperVelocity,.062f);
            var safe=camera.WorldToViewportPoint(anchor);
            safe.x=Mathf.Clamp(safe.x,edge,1-edge);
            safe.y=Mathf.Clamp(safe.y,high ? .853f : .66f,.89f);
            safe.z=Mathf.Clamp(safe.z,.29f,at.z);
            paper.SetPositionAndRotation(camera.ViewportToWorldPoint(safe),eye.rotation);
            paper.localScale=Vector3.one*(Frustum(safe.z)/Height);
            Type();
        }

        Renderer[] visuals;
        bool visualHidden;
        void SetVisualVisible(bool visible)
        {
            if(visible==!visualHidden)return;
            visualHidden=!visible;
            visuals??=bot.GetComponentsInChildren<Renderer>(true);
            foreach(var renderer in visuals)if(renderer)renderer.forceRenderingOff=!visible;
        }

        void ShowReplies(bool show)
        {
            speech.gameObject.SetActive(!show);
            prompt.gameObject.SetActive(show);
            foreach(var key in keys)key.gameObject.SetActive(show);
        }

        public void Ask(string question,string[] script,int index)
        {
            Stop();
            Choosing=true;
            chosen=-1;
            asked=Time.unscaledTime;
            bot.gameObject.SetActive(true);
            SetVisualVisible(true);
            ShowReplies(true);
            var text=new SonnyLine(question);
            prompt.text=text.Page(text.Count-1);
            float rowWidth=ReplyWidth;
            for(int i=0;i<3;i++)
            {
                var answer=answers[i];
                answer.text=new SonnyLine(SonnyLine.Answer(script[index+i].Trim())).RichAnswer();
                rowWidth=Mathf.Max(rowWidth,NumberSpace+Mathf.Ceil(answer.preferredWidth)+10);
            }
            PinToWorld(rowWidth);
            paper.gameObject.SetActive(true);
            ReplyMotion();
        }

        void PinToWorld(float rowWidth)
        {
            // Capture this plane exactly once. Turning subsequently moves only the eye and arrow.
            // 侧排会挤到角色或屏幕边缘时，改用居中上下排布。
            const float stagger=13, margin=30, peakScale=1.07f;
            float sideShift=Width*.145f;
            float maxWidth=(Width-2*margin)/peakScale;
            bool narrow=camera.aspect<1.43f || rowWidth*peakScale+2*(sideShift+stagger+margin)>Width;
            var eye=camera.transform;
            Quaternion basis=eye.rotation;
            Vector3 offset=Vector3.zero;
            float best=-1;
            foreach(int yaw in CandidateTurns)
            {
                Quaternion orientation=yaw==0 ? eye.rotation : Quaternion.AngleAxis(yaw,Vector3.up)*hunter.transform.rotation;
                for(int side=0;side<(narrow ? 1 : 2);side++)
                {
                    float x=narrow ? .5f : (side==0 ? .266f : .734f);
                    var proposed=orientation*eye.InverseTransformVector(
                        camera.ViewportToWorldPoint(new Vector3(x,narrow ? .68f : .515f,1.32f))-eye.position);
                    float distance=Clearance(proposed);
                    if(distance<=best)continue;
                    best=distance;
                    basis=orientation;
                    rightHanded=side!=0;
                    offset=proposed;
                }
                if(best>1.13f)break;
            }
            // Keep size and orientation independent of the player's later head motion.
            Vector3 position=eye.position+offset.normalized*Mathf.Max(best,.83f);
            Place(position,basis*Vector3.up,true);
            float depth=Vector3.Dot(position-eye.position,basis*Vector3.forward)*.82f;
            replyCenter=eye.position+basis*Vector3.forward*depth;
            paper.SetPositionAndRotation(replyCenter,basis);
            paper.localScale=Vector3.one*(Frustum(depth)/Height);
            prompt.rectTransform.anchoredPosition=new Vector2(0,(narrow ? .365f : .268f)*Height);
            // 整组点击区同步加宽。居中仍放不下的长句按原字号换行。
            rowWidth=Mathf.Min(rowWidth,maxWidth);
            for(int i=0;i<3;i++)
            {
                keys[i].SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,rowWidth);
                float x=narrow ? 0 : (rightHanded ? -sideShift : sideShift)+(1-i)*stagger;
                float y=(narrow ? -.13f : -.03f)*Height + (1-i)*106f;
                keys[i].anchoredPosition=new Vector2(x,y);
            }
            velocity=paperVelocity=Vector3.zero;
        }

        public void Select(int index)
        {
            chosen=index;
            choiceAt=Time.unscaledTime;
        }

        void ReplyMotion()
        {
            float age=Time.unscaledTime-asked;
            float close=chosen<0 ? 0 : Mathf.Clamp01((Time.unscaledTime-choiceAt)/ChoiceFeedback);
            for(int i=0;i<3;i++)
            {
                float intro=Mathf.Clamp01((age-i*.052f)/.205f);
                float alpha=Mathf.SmoothStep(0,1,intro);
                float pulse=chosen==i ? Mathf.Sin(close*Mathf.PI) : 0;
                opacity[i].alpha=alpha*(1-Mathf.SmoothStep(0,1,chosen==i ? close*close : 2*close));
                float scale=.87f+.13f*alpha+.045f*Mathf.Sin(intro*Mathf.PI)+.07f*pulse;
                keys[i].localScale=Vector3.one*scale;
            }
            var view=camera.WorldToViewportPoint(replyCenter);
            bool away=view.z<=0 || view.x<.32f || view.x>.68f || view.y<.31f || view.y>.69f;
            pointer.gameObject.SetActive(away);
            if(!away)return;

            // Camera-space direction works behind the lens too, where projected x and y flip.
            Vector3 local=camera.transform.InverseTransformPoint(replyCenter);
            var d=new Vector2(local.x,local.y);
            if(local.z<0 && Mathf.Abs(d.x)<.015f)d.x=.02f;
            if(d.sqrMagnitude<.00001f)d=Vector2.right;
            d.Normalize();
            var shift=d/Mathf.Max(Mathf.Abs(d.x)/(Width*.5f-180),Mathf.Abs(d.y)/(Height*.5f-110));
            float z=Mathf.Max(.3f,camera.nearClipPlane+.1f);
            pointer.SetPositionAndRotation(camera.ViewportToWorldPoint(new Vector3(.5f+shift.x/Width,.5f+shift.y/Height,z)),camera.transform.rotation);
            pointer.localScale=Vector3.one*Frustum(z)/Height;
            arrow.localRotation=Quaternion.Euler(0,0,Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg);
            arrow.anchoredPosition=d*(91+5*Mathf.Sin(age*5));
        }

        public int Tap(Vector2 position)
        {
            if(!Choosing || pointer.gameObject.activeSelf)return -1;
            for(int i=0;i<keys.Length;i++)
                if(RectTransformUtility.RectangleContainsScreenPoint(keys[i],position,camera))return i;
            return -1;
        }

        public void EndChoice()
        {
            if(!Choosing)return;
            Choosing=false;
            // Keep a visible speaker in place for the first frame of the next sentence.
            placed=true;
            if(pointer)pointer.gameObject.SetActive(false);
            if(!paper)return;
            paper.gameObject.SetActive(false);
            ShowReplies(false);
        }

        public void Tick(bool hidden)
        {
            if(Projecting) {PositionFilm();return;}
            if(Choosing) {ReplyMotion();return;}
            if(hidden){bot.gameObject.SetActive(false);placed=false;flight=0;return;}
            if(tutorial)Follow();
            else FollowSpeaker();
        }

        public void Dispose()
        {
            EndFilm();
            if(halo)Object.Destroy(halo);
            if(speech)speech.OnPreRenderText-=ApplyWhenRebuilt;
            if(bot)Object.Destroy(bot.gameObject);
            if(pointer)Object.Destroy(pointer.gameObject);
            if(numerals)Object.Destroy(numerals);
            if(ribbon)Object.Destroy(ribbon);
            if(!font)return;
            foreach(var texture in font.atlasTextures)if(texture)Object.Destroy(texture);
            Object.Destroy(font.material);
            Object.Destroy(font);
        }
    }
}
