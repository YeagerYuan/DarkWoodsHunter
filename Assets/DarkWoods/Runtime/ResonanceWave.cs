using UnityEngine;
namespace DarkWoods
{
    public class ResonanceWave : MonoBehaviour
    {
        LineRenderer rim,halo,lower;
        Light[] spill;
        public void Configure(LineRenderer line,Color color)
        {
            rim=line;
            var hot=Color.Lerp(color,Color.white,.5f);hot.a=1;
            rim.startColor=rim.endColor=hot;rim.widthMultiplier=.14f;
            halo=Effects.Ring(transform,color,.39f);halo.startColor=halo.endColor=new Color(color.r,color.g,color.b,.55f);
            lower=Effects.Ring(transform,color,.07f);lower.transform.localPosition=Vector3.down*.13f;
            spill=new Light[8];for(int i=0;i<spill.Length;i++)spill[i]=CombatVfx.Lamp(transform,color,4.5f,6);
            var block=new MaterialPropertyBlock();block.SetColor("_Tint",new Color(5,5,5,1));
            rim.SetPropertyBlock(block);halo.SetPropertyBlock(block);lower.SetPropertyBlock(block);
        }
        public void Radius(float r)
        {
            Effects.Radius(rim,r);Effects.Radius(halo,r);Effects.Radius(lower,Mathf.Max(.01f,r-.16f));
            for(int i=0;i<spill.Length;i++){float a=i*2*Mathf.PI/spill.Length;spill[i].transform.localPosition=new Vector3(Mathf.Sin(a)*r,.16f,Mathf.Cos(a)*r);}
        }
    }
}

