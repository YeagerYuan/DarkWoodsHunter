using UnityEngine;

namespace DarkWoods
{
    public sealed partial class NyxEncounter
    {
        readonly LineRenderer[] marks=new LineRenderer[20];
        bool laneHit;
        LineRenderer Stroke(string name,Color tint,float width,bool loop=false)
        {
            var obj=new GameObject(name);
            obj.transform.SetParent(transform,false);
            var line=obj.AddComponent<LineRenderer>();
            line.useWorldSpace=true;line.loop=loop;
            line.numCornerVertices=4;line.numCapVertices=4;
            line.widthMultiplier=width;
            CombatVfx.Emission(line,tint,1.9f);
            return line;
        }
        void BuildMarks()
        {
            for(int i=0;i<marks.Length;i++)marks[i]=Stroke("攻击预警 "+i,Gold,.08f);
        }
        void HideMarks()
        {
            foreach(var line in marks)line.enabled=false;
            laneHit=false;
        }
        void Symbol(LineRenderer line,Vector3 pos,int color,float fraction)
        {
            int sides=color==0?3:4;
            line.positionCount=sides;
            Vector3 x=hero.eye.transform.right,y=hero.eye.transform.up;
            for(int j=0;j<sides;j++)
            {
                float a=2*Mathf.PI*j/sides;
                line.SetPosition(j,pos+(x*Mathf.Sin(a)+y*Mathf.Cos(a))*(.34f+.31f*fraction));
            }
        }
        void Trace(int index,Vector3 p,Vector3 q,Color tint,float width)
        {
            var line=marks[index];line.enabled=true;line.loop=false;line.positionCount=2;
            line.SetPosition(0,p);line.SetPosition(1,q);line.widthMultiplier=width;
            CombatVfx.Emission(line,tint,1.8f);
        }
        void Ring(int index,Vector3 center,float radius,Color tint,float width)
        {
            var line=marks[index];line.enabled=true;line.loop=true;line.positionCount=96;
            for(int i=0;i<96;i++)
            {
                float a=2*Mathf.PI*i/96;
                line.SetPosition(i,center+new Vector3(Mathf.Sin(a),0,Mathf.Cos(a))*radius);
            }
            line.widthMultiplier=width;CombatVfx.Emission(line,tint,1.8f);
        }
        void Lane()
        {
            if(elapsed>impact+.62f && elapsed-Time.deltaTime>=impact+.55f){if(marks[0].enabled)HideMarks();return;}
            var side=Vector3.Cross(Vector3.up,laneDirection);
            float left=Mathf.Clamp01(elapsed/impact);
            for(int i=0;i<2;i++)
            {
                var origin=laneOrigin+side*(i==0?-2.8f:2.8f);
                Trace(i,origin,origin+laneDirection*BiteReach,Gold,.09f+left*.09f);
            }
            for(int i=0;i<5;i++)
            {
                var mid=laneOrigin+laneDirection*BiteReach*((i+left)/5f);
                Trace(2+i*2,mid-1.6f*side,mid+laneDirection*.55f,Gold,.07f);
                Trace(3+i*2,mid+1.6f*side,mid+laneDirection*.55f,Gold,.07f);
            }
            if(elapsed<impact || laneHit)return;
            var rel=hero.transform.position-laneOrigin;
            float along=Vector3.Dot(rel,laneDirection);
            float nose=5+(BiteReach-5)*BiteDrive;
            float previous=5+(BiteReach-5)*DriveAt(elapsed-Time.deltaTime);
            if(Mathf.Abs(Vector3.Dot(rel,side))<=2.8f && along>=Mathf.Max(-.1f,Mathf.Min(previous,nose-6))&& along<=nose)
            {
                laneHit=true;Hurt(35,laneDirection);hero.NexusPush(laneDirection,2.3f);
            }
        }
        void TailWave()
        {
            if(!resolved)
            {
                source=脊节[^1].position;source.y=.1f;
                Ring(0,source,2+2.5f*(1-elapsed/impact),Gold,.13f);
                if(elapsed<impact)return;
                resolved=true;hero.Sound("S_FieldOverload",.75f);
                CombatVfx.Burst(source,Gold,36,.23f);
            }
            float r=1.8f+(elapsed-impact)*12;
            Ring(0,source,r,Gold,.24f);
            Ring(1,source,r-.64f,Gold,.07f);
            var delta=hero.transform.position-source;
            delta.y=0;
            if(!waveHit && delta.magnitude<=r+.7f && delta.magnitude>=Mathf.Max(0,r-12*Time.deltaTime-1.8f) && hero.transform.position.y<.64f)
            {
                waveHit=true;Hurt(26,delta.normalized);
            }
        }
        void Cross()
        {
            if(elapsed>=2*impact)
            {
                if(volley<2){CrossHit(1);volley=2;HideMarks();}
                return;
            }
            int beat=elapsed>=impact?1:0;
            if(beat==1 && volley==0){CrossHit(0);volley=1;}
            float p=elapsed/impact-beat;
            var side=Vector3.Cross(Vector3.up,laneDirection);
            int n=0;
            for(int i=-4;i<=4;i++)
            {
                float a=6*i;
                var c=laneDirection*a+Vector3.up*.105f;
                bool safe=((i+signal+beat)&1)!=0;
                if(Mathf.Abs(a)>22 && (safe || Mathf.Abs(a)>25))continue;
                var span=side*Mathf.Sqrt(Mathf.Max(100,22*22-a*a));
                if(safe)
                {
                    Trace(n++,c-span,c+span,Color.white,.055f);
                }
                else
                {
                    var tint=Effects.Polar((beat+signal)%2);
                    for(int j=-1;j<=1;j++)
                        Trace(n++,c-span+laneDirection*3*j,c+span+laneDirection*3*j,tint,j==0?.06f+p*.52f:.12f);
                }
            }
            for(;n<marks.Length;n++)marks[n].enabled=false;
        }
        void CrossHit(int beat)
        {
            hero.Sound("S_FieldOverload",1.12f);
            int i=Mathf.RoundToInt(Vector3.Dot(hero.transform.position,laneDirection)/6);
            if(((i+beat+signal)&1)==0)Hurt(26,laneDirection);
            for(int j=-4;j<=4;j++)
                if(((j+beat+signal)&1)==0)CombatVfx.Burst(laneDirection*(j*6)+Vector3.up*.2f,Effects.Polar((beat+signal)%2),18,.21f);
        }
        void Echo()
        {
            if(!echo)return;
            var color=Effects.Polar(signal);
            var origin=zones[signal+3].position;
            var chest=hero.transform.position+Vector3.up*hero.BodyCenterHeight;
            if(!resolved)
            {
                Trace(0,origin,chest-Vector3.up*.36f,color,.025f+.04f*elapsed/impact);
                Ring(1,new Vector3(chest.x,.08f,chest.z),3.2f*(1-elapsed/impact)+.45f,color,.08f);
                var spot=origin+(hero.eye.transform.position-origin).normalized*.87f;
                Symbol(marks[2],spot,signal,1+eyeLife/蓄能眼耐久);
                marks[2].loop=true;marks[2].enabled=true;CombatVfx.Emission(marks[2],color,2.3f);
                if(elapsed<impact)return;
                resolved=true;HideMarks();
                Vector3 ray=(chest-origin).normalized;
                if(hero.ReflectNyx(signal,ray,反射体力比例))
                {
                    CombatVfx.Shot(chest,origin,color,true);
                    CombatVfx.Burst(origin,color,38,.16f);BreakEcho(signal);
                }
                else
                {
                    Hurt(27,ray);hero.Notice("面向亮眼，提前切换"+Hue(signal)+"盾并留足体力");
                    Trace(0,origin,chest,color,.28f);
                }
            }
            else if(elapsed>impact+.16f)HideMarks();
        }
    }
}
