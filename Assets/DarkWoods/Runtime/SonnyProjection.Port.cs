using UnityEngine;
using UnityEngine.UI;

namespace DarkWoods
{
    internal sealed partial class SonnyProjection
    {
        // 序章以外共用肩侧起降。飞行进度独立于字幕分页，连着说话时无需重新起飞。
        SonnyFlightVisual flightRig;
        CharacterController carrier;
        // Seat XY is in the player's viewport, Z is forward distance in metres.
        Vector3 previousEye, seat, seatRate;
        Vector2 textAnchor, textRate;
        float tuck, tuckRate, lastNarrow;
        Vector3 previousLook;
        Vector2 gazeLag;
        float bank,flight;
        readonly Collider[] wingProbe=new Collider[16];
        RawImage shade;
        Texture2D halo;

        void PrepareEscort()
        {
            flightRig=bot.GetComponentInChildren<SonnyFlightVisual>(true);
            carrier=hunter.GetComponent<CharacterController>();

            var ink=font.material;
            ink.SetColor("_OutlineColor",EndflowerUI.Obsidian);
            ink.SetFloat("_OutlineWidth",.25f);
            ink.SetFloat("_UnderlayDilate",.28f);
            ink.SetFloat("_UnderlaySoftness",.59f);
            ink.SetColor("_UnderlayColor",Shadow(.98f));
            speech.fontSize=36;
            // Feather the light behind the letters only, without a fixed HUD panel.
            const int w=96,h=24;
            halo=new Texture2D(w,h,TextureFormat.RGBA32,false)
                { name="Sonny · 墨晕",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear };
            var pixels=new Color32[w*h];
            Color32 tint=EndflowerUI.Obsidian;
            for(int y=0;y<h;y++)for(int x=0;x<w;x++)
            {
                float dx=Mathf.Min(x,w-1-x)/9f,dy=Mathf.Min(y,h-1-y)/8f;
                float a=Mathf.SmoothStep(0,1,dx)*Mathf.SmoothStep(0,1,dy);
                tint.a=(byte)(175*a);
                pixels[y*w+x]=tint;
            }
            halo.SetPixels32(pixels);
            halo.Apply(false,true);
            var strip=Rect(paper,"话音衬光",720,90);
            strip.SetAsFirstSibling();
            shade=strip.gameObject.AddComponent<RawImage>();
            shade.raycastTarget=false;
            shade.maskable=false;
            shade.texture=halo;
        }

        // Independent of the tutorial reply plane. Ignore the player's controller, carried equipment
        // and trigger volumes. Check the endpoint too, as a sphere cast can begin inside the wall.
        float FreeFraction(Vector3 offset,float radius)
        {
            var origin=camera.transform.position;
            float distance=offset.magnitude;
            if(distance<.01f)return 0;
            float free=distance;
            int count=Physics.SphereCastNonAlloc(origin,radius,offset/distance,hits,distance,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            for(int i=0;i<count;i++)
            {
                if(hits[i].transform.IsChildOf(hunter.transform))continue;
                free=Mathf.Min(free,Mathf.Max(0,hits[i].distance-.045f));
            }
            float ratio=free/distance;
            if(ratio<.01f)return 0;
            count=Physics.OverlapSphereNonAlloc(origin+offset*ratio,radius,wingProbe,
                Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            for(int i=0;i<count;i++)
                if(!wingProbe[i].transform.IsChildOf(hunter.transform))return 0;
            return ratio;
        }

        const float FoldedRadius=.246f, MinDepth=.84f;
        Vector3 ChooseSeat(bool fighting,Vector3 ahead,out float compact)
        {
            var eye=camera.transform;
            float t=Time.time;
            float rise=Mathf.Sin(2.35f*t),drift=Mathf.Sin(t*1.17f);
            // An emergency exit runs past the left frame edge. Keep positive depth even off-screen
            // so that returning through a newly opened channel never crosses the camera plane.
            Vector3 edge=new(-.21f,.76f+.012f*rise,1.07f);
            compact=1;
            if(hunter.Scope>0)return edge;
            // The bird cruises under its own inertia. Apply the lag before the free-space tests.
            Vector3 home=new(.213f+.012f*drift+.21f*gazeLag.x,.664f+.015f*rise+.21f*gazeLag.y,1.57f);
            home.y=Mathf.Max(.646f,home.y);
            // 打印舱门柱没有碰撞体。出舱前靠近门内缘收翼，避免被门框遮住。
            bool atDoor=hunter.InsidePrinter;
            if(atDoor)home=new(.327f,.626f+.012f*rise,1.68f);
            Vector3 best=edge;
            float score=0;
            // Try the free air just below lintels as well as above railings. Only the last
            // three positions assume fully swept wings. Forecast influences ranking, never
            // rejects a valid perch solely because the player's next step might be blocked.
            for(int i=0;i<7;i++)
            {
                Vector3 test=i switch
                {
                    0=>home,
                    1=>new(.254f,.764f+.016f*rise,1.59f),
                    2=>new(.309f,.784f+.012f*rise,1.33f),
                    3=>new(.319f,.645f+.012f*rise,1.24f),
                    4=>new(.334f,.705f+.011f*rise,1.13f),
                    5=>new(.326f,.572f+.013f*rise,1.08f),
                    _=>new(.275f,.477f+.013f*rise,1.04f)
                };
                float radius=i==0?.45f:i==1?.37f:i<=3?.318f:FoldedRadius;
                var ray=camera.ViewportToWorldPoint(test)-eye.position;
                float space=FreeFraction(ray,radius);
                if(test.z*space<(i<=3?1.08f:MinDepth))continue;
                float future=ahead.sqrMagnitude>.001f?FreeFraction(ray+ahead,radius):space;
                float fit=space*.62f+future*.38f-i*.032f;
                if(fit>score)
                {
                    test.z*=space;
                    best=test;
                    score=fit;
                    compact=atDoor?1:i==0?Mathf.Max(fighting?.55f:.08f,Mathf.InverseLerp(1,.68f,fit)):i==1?.72f:1;
                }
                if(space>.995f && future>.995f)break;
            }
            return best;
        }

        void FollowSpeaker()
        {
            bool speaking=Speaking;
            flight=Mathf.MoveTowards(flight,speaking?1:0,Time.deltaTime/(speaking?.38f:.32f));
            if(!speaking && flight<=0)
            {
                if(bot.gameObject.activeSelf)bot.gameObject.SetActive(false);
                placed=false;
                return;
            }
            if(!shade)PrepareEscort();
            var eye=camera.transform;
            float dt=Mathf.Clamp(Time.deltaTime,.0001f,.06f);
            bool fighting=hunter.guard || Time.time-Mathf.Max(hunter.attackTime,hunter.defenseTime)<1.3f ||
                (TrafficNexus.Instance && TrafficNexus.Instance.Active);
            var shift=eye.position-previousEye;
            bool snap=!placed;
            Vector3 lead=snap || shift.sqrMagnitude>9?Vector3.zero:Vector3.ClampMagnitude(shift*(.31f/dt),1.12f);
            var last=eye.InverseTransformDirection(previousLook);
            previousLook=eye.forward;
            if(snap || shift.sqrMagnitude>9 || last.z<.28f)gazeLag=Vector2.zero;
            else
            {
                float decay=Mathf.Exp(-dt*4.41f);
                gazeLag=Vector2.ClampMagnitude(gazeLag*decay+new Vector2(.387f*last.x,.403f*last.y),.083f);
            }
            var aim=ChooseSeat(fighting,lead,out var compact);
            previousEye=eye.position;
            if(compact>.65f)lastNarrow=Time.time;
            if(Time.time-lastNarrow<.35f)compact=Mathf.Max(compact,tuck);
            if(snap)
            {
                seat=aim;seatRate=Vector3.zero;
                tuck=compact;tuckRate=0;
            }
            else
            {
                // Keep screen velocity continuous when a collision changes the chosen channel.
                // A blocked ray can shorten depth along itself but cannot switch X/Y or hide the rig.
                float glide=compact>tuck || aim.x<0?.14f:.174f;
                seat.x=Mathf.SmoothDamp(seat.x,aim.x,ref seatRate.x,glide,.98f,dt);
                seat.y=Mathf.SmoothDamp(seat.y,aim.y,ref seatRate.y,glide,.85f,dt);
                seat.x=Mathf.Min(seat.x,.337f);
                seat.z=Mathf.SmoothDamp(seat.z,aim.z,ref seatRate.z,glide,4,dt);
                var ray=camera.ViewportToWorldPoint(seat)-eye.position;
                float clear=FreeFraction(ray,Mathf.Lerp(.44f,FoldedRadius,tuck));
                if(clear<1)
                {
                    compact=1;
                    lastNarrow=Time.time;
                    // Check the folded envelope before retreating. If a wall actually closes
                    // the last gap, let the scene occlude us as we glide to the frame edge.
                    float depth=seat.z*FreeFraction(ray,FoldedRadius);
                    if(depth<seat.z)
                    {
                        seat.z=Mathf.MoveTowards(seat.z,Mathf.Max(MinDepth,depth),dt*3.2f);
                        seatRate.z=Mathf.Min(seatRate.z,0);
                    }
                }
                tuck=Mathf.SmoothDamp(tuck,compact,ref tuckRate,compact>tuck?.084f:.29f,12,dt);
            }
            float t=Mathf.SmoothStep(0,1,flight);
            if(flightRig)flightRig.Tuck(Mathf.Lerp(1,tuck,t));
            if(!bot.gameObject.activeSelf)bot.gameObject.SetActive(true);
            // Respect the physical muzzle clearance even when the optical sight changes FOV.
            var position=camera.ViewportToWorldPoint(seat);
            float offset=Vector3.Dot(position-eye.position,eye.right);
            if(offset>-.405f)position-=eye.right*(offset+.405f);
            // 第一人称从左肩的画外位置起飞，弧线向外绕开枪口。第三人称使用角色肩位。
            var shoulder=hunter.ThirdPersonPreview && carrier
                ? hunter.transform.TransformPoint(-.42f,carrier.height-.24f,-.06f)
                : eye.TransformPoint(-.52f,-.22f,.14f);
            float arc=4*t*(1-t);
            bot.position=Vector3.Lerp(shoulder,position,t)+arc*(eye.up*.13f-eye.right*.21f);
            float lean=Mathf.Clamp(-64f*seatRate.x+gazeLag.x*97f,-16f,16f)+(speaking?1:-1)*arc*16;
            bank=Mathf.Lerp(bank,lean,1-Mathf.Exp(-dt*6.45f));
            var facing=Quaternion.LookRotation(eye.position-bot.position,eye.up)*
                Quaternion.Euler(3f*Mathf.Sin(1.94f*Time.time),0,bank);
            bot.rotation=snap?facing:Quaternion.Slerp(bot.rotation,facing,1-Mathf.Exp(-dt*12.5f));
            placed=true;
            if(paper.gameObject.activeSelf!=speaking)paper.gameObject.SetActive(speaking);
            if(speaking)PortCaption(snap,position);
        }

        void PortCaption(bool snap,Vector3 speakingPosition)
        {
            int previousPage=page;
            var view=camera.WorldToViewportPoint(speakingPosition);
            float x=view.z>.7f?Mathf.Clamp(view.x,.13f,.33f):.18f;
            float y=view.z>.7f?Mathf.Clamp(view.y,.62f,.76f):.69f;
            int next=line.At(Time.time-started,out _,out _);
            float half=Mathf.Min(412,line.PageLength(next)*18.6f+10);
            float margin=(half+42)/Width;
            var goal=new Vector2(Mathf.Clamp(x+(half+189)/Width,margin,1-margin),Mathf.Clamp(y+.074f,.718f,.786f));
            if(snap || page<0){textRate=Vector2.zero;textAnchor=goal;}
            else textAnchor=Vector2.SmoothDamp(textAnchor,goal,ref textRate,.117f);
            textAnchor.x=Mathf.Clamp(textAnchor.x,margin,1-margin);
            float z=Mathf.Max(.29f,camera.nearClipPlane+.1f);
            var center=camera.ViewportToWorldPoint(new Vector3(textAnchor.x,textAnchor.y,z));
            paper.SetPositionAndRotation(center,camera.transform.rotation);
            paper.localScale=Vector3.one*(Frustum(z)/Height);
            Type();
            if(previousPage!=page)
                shade.rectTransform.sizeDelta=new Vector2(Mathf.Min(935,speech.preferredWidth*1.12f+68),88);
            float fade=Mathf.SmoothStep(0,1,Mathf.Min(age/.18f,(span-age)/.22f));
            shade.color=new Color(1,1,1,fade);
        }
    }
}
