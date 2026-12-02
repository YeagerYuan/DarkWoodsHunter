using UnityEngine;
namespace DarkWoods
{
    // NS_JumpPad has three emitters: Glow_Base, Bands and Spores.
    public class SampleJumpBands : MonoBehaviour
    {
        LineRenderer[] bands=new LineRenderer[3];
        static readonly Color signal=new(.19f,.72f,1f);
        void Start(){
            var basis=Effects.Ring(transform,signal,.18f);basis.transform.localPosition=Vector3.up*.04f;Effects.Radius(basis,.66f);
            for(int i=0;i<bands.Length;i++)bands[i]=Effects.Ring(transform,signal,.045f);
        }
        void Update(){
            for(int i=0;i<bands.Length;i++){
                float age=Mathf.Repeat(Time.time*.8f+i/3f,1);
                bands[i].transform.localPosition=Vector3.up*(.06f+.9f*age);
                var c=signal;c.a=(1-age)*.75f;bands[i].startColor=bands[i].endColor=c;
                Effects.Radius(bands[i],.52f+.19f*age);
            }
        }
    }
}

