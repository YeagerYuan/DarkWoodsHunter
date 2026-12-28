using UnityEngine;

namespace DarkWoods
{
    // First-person offsets relative to the equipped grip. Positions are in metres, rotations in degrees.
    internal sealed class BayonetMotion
    {
        readonly struct Frame
        {
            public readonly float time;
            public readonly Vector3 p, r;
            public Frame(float t,float x,float y,float z,float pitch,float yaw,float roll)
            { time=t; p=new Vector3(x,y,z); r=new Vector3(pitch,yaw,roll); }
        }

        sealed class Track
        {
            readonly AnimationCurve[] curves=new AnimationCurve[6];
            public Track(params Frame[] frames)
            {
                for(int i=0;i<6;i++){
                    var keys=new Keyframe[frames.Length];
                    for(int j=0;j<keys.Length;j++){
                        var f=frames[j];keys[j]=new Keyframe(f.time,i<3?f.p[i]:f.r[i-3]);
                    }
                    var c=new AnimationCurve(keys);
                    for(int j=1;j<keys.Length-1;j++) c.SmoothTangents(j,0);
                    curves[i]=c;
                }
            }
            public void Sample(float t,out Vector3 p,out Vector3 r)
            {
                p=new Vector3(curves[0].Evaluate(t),curves[1].Evaluate(t),curves[2].Evaluate(t));
                r=new Vector3(curves[3].Evaluate(t),curves[4].Evaluate(t),curves[5].Evaluate(t));
            }
        }

        static readonly Frame rest=new Frame(1,0,0,0,0,0,0);
        static readonly Frame start=new Frame(0,0,0,0,0,0,0);
        static readonly Track draw=new Track(
            new Frame(0,.12f,-.44f,-.07f,66,26,-46),
            new Frame(.14f,.11f,-.32f,-.05f,55,15,-56),
            new Frame(.40f,.02f,.015f,.034f,-16,-29,-76),
            new Frame(.57f,-.038f,.055f,.082f,-24,-14,-38),
            new Frame(.78f,-.012f,.014f,.025f,-7,5,9),rest);
        static readonly Track cross=new Track(start,
            new Frame(.11f,.018f,.014f,-.022f,-11,17,-12),
            new Frame(.36f,-.135f,.032f,.12f,2,-49,-61),
            new Frame(.53f,-.17f,-.018f,.08f,15,-62,-72),
            new Frame(.79f,-.05f,-.032f,-.012f,9,-15,-18),rest);
        static readonly Track back=new Track(start,
            new Frame(.13f,-.08f,-.014f,-.018f,8,-32,-40),
            new Frame(.38f,.055f,.06f,.12f,-12,28,34),
            new Frame(.56f,.09f,.058f,.069f,-19,47,50),
            new Frame(.80f,.036f,-.01f,-.012f,4,16,13),rest);
        static readonly Track stab=new Track(start,
            new Frame(.20f,.032f,-.034f,-.068f,13,12,-21),
            new Frame(.38f,-.055f,.022f,.215f,-4,-12,-36),
            new Frame(.53f,-.045f,.02f,.193f,-3,-10,-32),
            new Frame(.79f,.012f,-.021f,-.022f,8,4,-9),rest);

        Studio.StudioKnifeMotion studio;
        UTLView character;
        SciFiHandsView original;
        public bool UsesCharacter => studio != null || original || character;
        public bool UsesClips => studio != null || original || (character && character.UsesClips);
        public float InspectDuration => original ? original.InspectDuration : studio?.InspectDuration ?? 1.4f;
        public float ContactDelay => original ? original.ContactDelay : studio?.ContactDelay ?? 0;
        Transform support;
        Mesh glove;
        Vector3[] bindPositions,bindNormals,positions,normals;
        float[] wristWeights;

        public void Bind(Studio.StudioKnifeMotion view)
        {
            Release();
            studio = view;
        }

        public void Bind(GameObject view)
        {
            Release();
            if(!view)return;
            if(view.TryGetComponent(out original)){
                original.Bind();
                return;
            }
            if(view.TryGetComponent(out character)){
                character.Bind();
                return;
            }
            var blade=view.transform.Find("SM_M9");
            if(blade)blade.localPosition+=new Vector3(.025f,-.050f,-.038f);
            support=view.transform.Find("SM_KnifeSupport");
            var right=view.transform.Find("SM_RightGlove");
            var filter=right?right.GetComponent<MeshFilter>():null;
            if(!filter || !filter.sharedMesh || !filter.sharedMesh.isReadable)return;
            glove=filter.mesh;
            glove.MarkDynamic();
            bindPositions=glove.vertices;bindNormals=glove.normals;
            positions=new Vector3[bindPositions.Length];normals=new Vector3[bindNormals.Length];
            wristWeights=new float[positions.Length];
            for(int i=0;i<positions.Length;i++)
                wristWeights[i]=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.205f,-.07f,bindPositions[i].z));
        }
        public void Release(){
            if(glove)Object.Destroy(glove);
            glove=null;support=null;character=null;original=null;studio=null;
        }

        void PoseArms(Vector3 p,Vector3 r)
        {
            // Hand and blade travel together; the forearm stretches back toward the camera-side elbow.
            var rot=Quaternion.Euler(r);var inv=Quaternion.Inverse(rot);
            if(support){
                support.localPosition=inv*(new Vector3(p.x*.12f,p.y*.37f,p.z*.10f)-p);
                support.localRotation=inv*Quaternion.Euler(r*.09f);
            }
            if(!glove)return;
            for(int i=0;i<positions.Length;i++){
                float weight=wristWeights[i];
                positions[i]=Vector3.Lerp(inv*(bindPositions[i]-p),bindPositions[i],weight);
                if(normals.Length==positions.Length)normals[i]=Vector3.Lerp(inv*bindNormals[i],bindNormals[i],weight).normalized;
            }
            glove.vertices=positions;if(normals.Length==positions.Length)glove.normals=normals;
            glove.RecalculateBounds();
        }

        Track swing;
        float began,duration,carryUntil;
        Vector3 carryPosition,carryAngles,lastP,lastR;
        int cutIndex;
        public float CutAngle { get; private set; }
        public void Reset(){swing=null;cutIndex=0;lastP=lastR=Vector3.zero;}
        public string Attack(bool heavy)
        {
            // 落刀方向与本次动作一起确定，延迟命中和慢速点按也保持次序。
            swing=heavy?stab:(cutIndex&1)==0?cross:back;
            CutAngle=heavy?78f:cutIndex switch {0=>0f,1=>90f,2=>-40f,_=>40f};
            if(character)character.Gesture(heavy,swing==back);
            if(!heavy)cutIndex=(cutIndex+1)%4;
            carryPosition=lastP;carryAngles=lastR;
            began=Time.time;duration=heavy?.64f:.39f;carryUntil=began+.085f;
            if(studio!=null)duration=studio.Attack(swing==back);
            if(original)duration=original.Gesture(heavy,swing==back);
            return heavy?"S_Stab":swing==cross?"S_Swing":"S_SwingBack";
        }
        public void Apply(Hunter player, Transform grip, float drawRemaining, float inspectPhase)
        {
            if (studio != null)
            {
                // StudioKV2 samples camera-space poses in LateUpdate.
                studio.InspectPhase = inspectPhase;
                return;
            }
            if (original)
            {
                original.Sample(player, inspectPhase);
                return;
            }
            if (UsesClips)
            {
                if (Time.time >= began + duration) swing = null;
                character.Sample(player, Vector3.zero, Vector3.zero, drawRemaining, inspectPhase);
                return;
            }
            Vector3 p=Vector3.zero,r=Vector3.zero;
            if(drawRemaining>0)draw.Sample(1-drawRemaining,out p,out r);
            else if(swing!=null){
                float t=(Time.time-began)/duration;
                swing.Sample(Mathf.Clamp01(t),out p,out r);
                float carry=Mathf.SmoothStep(0,1,Mathf.Clamp01((carryUntil-Time.time)/.085f));
                p+=carryPosition*carry;r+=carryAngles*carry;
                if(t>=1)swing=null;
            }
            if (character)
            {
                character.Sample(player, p, r, drawRemaining, inspectPhase);
                lastP=p;lastR=r;
                return;
            }
            if(p!=lastP || r!=lastR)PoseArms(p,r);
            lastP=p;lastR=r;grip.localPosition+=p;grip.localRotation*=Quaternion.Euler(r);
        }
    }
}
