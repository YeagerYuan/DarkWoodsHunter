using System.Linq;
using UnityEngine;
namespace DarkWoods
{
    public class LamentVisuals : MonoBehaviour
    {
        Renderer[] marks,steam; Transform door; Vector3 doorHome; Vector3[] steamHome,steamScale;
        Renderer field,beacon; Light lamp;
        Transform[] wings;Quaternion[] rest;float ventUntil; bool vent; Monster unit;
        public void Bind(Monster owner,Renderer[] parts,Renderer signal){
            unit=owner;beacon=signal;
            wings=parts.Where(r=>r.name.StartsWith("BladeWing")).OrderBy(r=>r.name).Select(r=>r.transform).ToArray();rest=wings.Select(t=>t.localRotation).ToArray();
            marks=parts.Where(r=>r.name.StartsWith("GroundSignal")).Select((r,i)=>
            {
                var t=r.transform;
                r.gameObject.SetActive(false);
                return (Renderer)DeckPaint.Stamp(t.parent,DeckPaint.Pattern.Chevron,t.localPosition,
                    .3f,.17f,Color.white,t.localEulerAngles.y,i);
            }).ToArray();
            steam=parts.Where(r=>r.name.StartsWith("ExhaustSteam")).ToArray();
            steamHome=steam.Select(r=>r.transform.localPosition).ToArray();steamScale=steam.Select(r=>r.transform.localScale).ToArray();
            door=parts.FirstOrDefault(r=>r.name=="LowerBlastDoor")?.transform;if(door)doorHome=door.localPosition;
            field=parts.FirstOrDefault(r=>r.name=="DeflectionField"||r.name=="BroodBarrier");
            if(field){CombatVfx.Emission(field,owner.data.种类==Family.蜂王?new Color(1,.53f,.09f):Effects.Polar(2),2,true);field.gameObject.SetActive(owner.data.种类==Family.蜂王);}
            if(beacon){lamp=CombatVfx.Lamp(beacon.transform,Color.white,owner.Major?6:2,0);beacon.gameObject.SetActive(false);}
            foreach(var r in marks)r.gameObject.SetActive(false);foreach(var r in steam)r.gameObject.SetActive(false);
        }
        public void Warn(bool on,int color,bool surge){
            var tint=Effects.Polar(color);
            if(beacon){beacon.gameObject.SetActive(on);if(on){CombatVfx.Emission(beacon,tint,12);lamp.color=tint;lamp.intensity=unit.Major?9:2;}}
            if(field && unit.data.种类!=Family.蜂王){field.gameObject.SetActive(on&&surge);if(surge)CombatVfx.Emission(field,tint,1.5f,true);}
            if(on&&!surge){vent=true;ventUntil=float.PositiveInfinity;foreach(var r in marks){DeckPaint.Set(r,DeckPaint.Pattern.Chevron,tint,r.transform.localPosition.z*3);r.gameObject.SetActive(true);}foreach(var r in steam)r.gameObject.SetActive(true);}
            else if(vent)ventUntil=Time.time+.55f;
        }
        void Update(){
            for(int i=0;i<wings.Length;i++)wings[i].localRotation=rest[i]*Quaternion.Euler(0,0,(i%2==0?-1:1)*10*Mathf.Sin(Time.time*13));
            if(!vent)return;
            if(Time.time>=ventUntil){vent=false;if(door)door.localPosition=doorHome;foreach(var r in marks)r.gameObject.SetActive(false);foreach(var r in steam)r.gameObject.SetActive(false);return;}
            if(door)door.localPosition=doorHome+Vector3.right*.62f;
            for(int i=0;i<steam.Length;i++){float t=Mathf.Repeat(Time.time*2+i*.25f,1);steam[i].transform.localPosition=steamHome[i]+new Vector3(0,.29f,.68f)*t;steam[i].transform.localScale=steamScale[i]*(.7f+1.5f*t);}
        }
    }
}

