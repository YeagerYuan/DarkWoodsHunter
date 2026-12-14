using UnityEngine;

namespace DarkWoods
{
    // Periodic motor and road layers share clips between parked cars.
    sealed class VehicleSound
    {
        static AudioClip motor,road,horn,latch,thump;
        readonly AudioSource engine,skid,fx;
        float lastImpact;
        static AudioClip Make(string name,int kind,float seconds)
        {
            const int sr=24000;
            int n=Mathf.RoundToInt(sr*seconds);
            var data=new float[n];var rng=new System.Random(9281+kind);
            float filtered=0,coarse=0;
            for(int i=0;i<n;i++){
                float t=i/(float)sr,tau=t*Mathf.PI*2;
                filtered=Mathf.Lerp(filtered,(float)rng.NextDouble()*2-1,.28f);
                coarse=Mathf.Lerp(coarse,filtered,.2f);
                float gate=Mathf.Min(1,Mathf.Min(i,n-i-1)/200f);
                float s;
                switch(kind){
                    case 0:
                        s=Mathf.Sin(52*tau)*.32f+Mathf.Sin(104*tau+.7f*Mathf.Sin(tau*4))*.19f+
                            Mathf.Sin(207*tau)*.07f+Mathf.Sin(421*tau)*.022f+coarse*.25f;
                        break;
                    case 1:
                        s=(filtered-coarse)*.72f+Mathf.Sin(732*tau+filtered)*.035f;break;
                    case 2:
                        s=(Mathf.Sin(349*tau)+Mathf.Sin(441*tau)+.31f*Mathf.Sin(698*tau))*.27f*Mathf.Clamp01((seconds-t)*12);break;
                    default:
                        float x=t-(kind==3?.082f:.034f);
                        s=filtered*Mathf.Exp(-t*34)*.83f;
                        if(x>0)s+=(.58f*Mathf.Sin((kind==3?125:73)*x*6.28f)+filtered*.59f)*Mathf.Exp(-x*(kind==3?19:10));
                        break;
                }
                data[i]=s*gate;
            }
            var clip=AudioClip.Create(name,n,1,sr,false);clip.SetData(data,0);return clip;
        }
        public VehicleSound(GameObject g)
        {
            if(!motor){
                motor=Make("电驱 / 谐波",0,2);road=Make("轮胎 / 路噪",1,2);
                horn=Make("提示双音",2,.37f);latch=Make("门锁",3,.42f);thump=Make("悬挂冲击",4,.64f);
            }
            engine=Layer(g,motor);skid=Layer(g,road);fx=Layer(g,null);fx.volume=1;
        }
        static AudioSource Layer(GameObject g,AudioClip clip){
            var a=g.AddComponent<AudioSource>();a.playOnAwake=false;a.clip=clip;
            a.loop=clip;a.spatialBlend=.65f;a.minDistance=6;a.maxDistance=42;a.dopplerLevel=0;a.volume=0;return a;
        }
        public void Door(float volume)=>fx.PlayOneShot(latch,volume);
        public void Horn(float volume)=>fx.PlayOneShot(horn,volume*.76f);
        public void Impact(float speed,float volume){
            if(Time.time-lastImpact<.27f)return;
            lastImpact=Time.time;fx.PlayOneShot(thump,volume*Mathf.Clamp01(speed*.09f));
        }
        public void Silence(){if(engine)engine.Stop();if(skid)skid.Stop();}
        public void Run(bool on,float demand,float speed,bool slide,float volume){
            if(!on){if(engine.isPlaying)Silence();return;}
            if(!engine.isPlaying){engine.Play();skid.Play();}
            engine.pitch=Mathf.Lerp(engine.pitch,.81f+speed*.0152f+demand*.29f,1-Mathf.Exp(-9*Time.deltaTime));
            engine.volume=Mathf.MoveTowards(engine.volume,volume*(.26f+demand*.42f+speed*.0026f),Time.deltaTime*1.8f);
            skid.pitch=slide?1.13f:.48f;
            skid.volume=volume*Mathf.Clamp01(speed/42)*(slide?.72f:.19f);
        }
    }
}
