using UnityEngine;
namespace DarkWoods
{
    public class ResonanceWave : MonoBehaviour
    {
        MeshRenderer front;
        Color tint;
        Light[] spill;
        public void Configure(Color color)
        {
            tint=color;
            front=DeckPaint.Stamp(transform,DeckPaint.Pattern.Wave,Vector3.zero,1,1,color);
            spill=new Light[8];for(int i=0;i<spill.Length;i++)spill[i]=CombatVfx.Lamp(transform,color,4.5f,6);
        }
        public void Radius(float r)
        {
            front.transform.localScale=new Vector3(r,1,r);
            DeckPaint.Set(front,DeckPaint.Pattern.Wave,tint,0,Mathf.Min(.19f,.1875f/Mathf.Max(.01f,r)));
            for(int i=0;i<spill.Length;i++){float a=i*2*Mathf.PI/spill.Length;spill[i].transform.localPosition=new Vector3(Mathf.Sin(a)*r,.16f,Mathf.Cos(a)*r);}
        }
    }
}

