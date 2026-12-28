using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using DarkWoods.Opening;

namespace DarkWoods
{
    [DefaultExecutionOrder(180),AddComponentMenu("")]
    public sealed partial class NyxFinale:MonoBehaviour
    {
        enum Beat { Proposal, Choice, Refusal, Flight, Battle, Farewell, ToPort, City, Wave, Aftermath, Return }
        Beat beat;
        float time, speechTime, orbit;
        Hunter hero;
        Camera lens;
        NyxEncounter nyx;
        Transform head, bird;
        SonnyFlightVisual servo;
        SonnyDialogue dialogue;
        AudioSource voice;
        SonnyLine line;
        bool generated;
        int index,page;
        BossSpeech.Line[] words;
        Volume grade;
        DepthOfField focus;
        Light key,fill;
        VolumeProfile profile;
        FinaleCity city;
        FinaleVault vault;
        GameObject[] harbour,tower;
        Scene port;
        const string PortScene="Assets/DarkWoods/Game/Scenes/修普诺斯港.unity";
        static NyxFinale loading;
        internal static bool IsBackdrop(Scene scene)=>loading && scene.path==PortScene;
        public bool Choosing=>beat==Beat.Choice;

        public static void Begin(NyxEncounter n,bool last)
        {
            var film=FindFirstObjectByType<NyxFinale>();
            if(!film)
            {
                film=new GameObject("终幕 · 修普诺斯").AddComponent<NyxFinale>();
                film.Setup(n);
            }
            film.StartFilm(last);
        }
        static float Smooth(float from,float to,float t)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(from,to,t));
        void Setup(NyxEncounter n)
        {
            nyx=n;head=n.头;hero=Hunter.Current;lens=hero.eye;
            dialogue=SonnyDialogue.Load();
            bird=new GameObject("Sonny · 终局").transform;
            SonnyFlightVisual.Attach(bird);
            servo=bird.GetComponentInChildren<SonnyFlightVisual>();
            voice=gameObject.AddComponent<AudioSource>();
            voice.playOnAwake=false;voice.spatialBlend=0;voice.ignoreListenerVolume=true;
            Frame();
            grade=gameObject.AddComponent<Volume>();grade.priority=1500;grade.isGlobal=true;
            grade.sharedProfile=profile=ScriptableObject.CreateInstance<VolumeProfile>();
            profile.Add<Tonemapping>().mode.Override(TonemappingMode.ACES);
            var vignette=profile.Add<Vignette>();
            vignette.intensity.Override(.28f);vignette.smoothness.Override(.56f);
            var bloom=profile.Add<Bloom>();
            bloom.intensity.Override(.18f);bloom.threshold.Override(1.1f);bloom.clamp.Override(6);
            focus=profile.Add<DepthOfField>();
            focus.mode.Override(DepthOfFieldMode.Bokeh);focus.aperture.Override(2.5f);
            focus.focalLength.Override(65);focus.bladeCount.Override(7);
            Light Source(string title)
            {
                var l=new GameObject(title).AddComponent<Light>();
                l.transform.SetParent(transform);l.type=LightType.Point;return l;
            }
            key=Source("主光");fill=Source("轮廓光");
        }
        void StartFilm(bool last)
        {
            enabled=true;
            hero.FurnaceView(true);hero.Lock(true);
            Hud(false);
            matte.enabled=grade.enabled=key.enabled=fill.enabled=true;
            if(last)
            {
                if(servo)servo.enabled=false;
                Set(Beat.Farewell);
            }
            else
            {
                Set(Beat.Proposal);
                Speak(dialogue.终局提议);
            }
            Fade(1);
        }
        void Hud(bool show)
        {
            var panel=hero.GetComponentInChildren<UnityEngine.UIElements.UIDocument>();
            if(panel)panel.rootVisualElement.style.display=show?UnityEngine.UIElements.DisplayStyle.Flex:UnityEngine.UIElements.DisplayStyle.None;
        }
        void Set(Beat next){beat=next;time=0;}
        void Speak(BossSpeech.Line[] source)
        {
            words=source;index=0;
            Next();
        }
        void StopVoice()
        {
            voice.Stop();
            if(generated && voice.clip)Destroy(voice.clip);
            generated=false;voice.clip=null;line=null;
        }
        void Next()
        {
            StopVoice();caption.text="";
            while(words!=null && index<words.Length)
            {
                var item=words[index++];
                if(string.IsNullOrWhiteSpace(item?.台词))continue;
                line=SonnyDialogue.Voice(item,voice,out generated);
                if(line.Count==0){StopVoice();continue;}
                speechTime=0;page=-1;
                subtitle.SetActive(true);
                if(voice.clip)voice.Play();
                return;
            }
            subtitle.SetActive(false);
            if(beat==Beat.Proposal)
            {
                Set(Beat.Choice);ballot.SetActive(true);hero.Lock(false);
            }
            else
            {
                launch=head.InverseTransformPoint(bird.position);
                launchAngle=Quaternion.Inverse(head.rotation)*bird.rotation;
                Set(Beat.Flight);
            }
        }
        void Read(float dt)
        {
            speechTime+=dt;
            if(speechTime>=line.Duration){Next();return;}
            int p=line.At(speechTime,out _,out _);
            if(p!=page){page=p;caption.text=line.Page(p);}
        }
        public void Choose(bool destroy)
        {
            if(!Choosing)return;
            ballot.SetActive(false);hero.Lock(true);
            if(destroy)Set(Beat.ToPort);
            else{Set(Beat.Refusal);Speak(dialogue.拒绝回应);}
        }
        void LateUpdate()
        {
            if(!hero || !lens)return;
            float dt=Mathf.Clamp(Time.deltaTime,0,.08f);
            time+=dt;
            switch(beat)
            {
                case Beat.Proposal:
                case Beat.Refusal:
                case Beat.Choice:
                    orbit+=dt;
                    Converse(orbit,beat==Beat.Refusal);
                    Fade(1-Smooth(0,.65f,orbit));
                    if(Choosing)Listen();else Read(dt);
                    break;
                case Beat.Flight: Possess(time);break;
                case Beat.ToPort:
                    Converse(orbit+=dt,false);
                    Fade(Smooth(0,.62f,time));
                    if(time>=.64f && !loading)
                    {
                        loading=this;
                        SceneManager.sceneLoaded+=Loaded;
                        SceneManager.LoadSceneAsync(PortScene,LoadSceneMode.Additive);
                    }
                    break;
                case Beat.City:
                case Beat.Aftermath:
                    float offset=beat==Beat.Aftermath?FinaleCity.CutInside:0;
                    float tick=offset+time;
                    city.Sample(tick);
                    Fade(offset==0?1-Smooth(0,.72f,time):Smooth(city.Duration-.78f,city.Duration,tick));
                    if(offset==0 && tick>=FinaleCity.CutInside)
                    {
                        Outdoors(false);
                        Set(Beat.Wave);
                        vault=new FinaleVault(gameObject.scene,true);
                        hero.Sound("S_FieldOverload",.54f);
                        vault.Sample(0,lens,key,fill,focus);
                    }
                    else if(tick>=city.Duration)End(true);
                    break;
                case Beat.Wave:
                    vault.Sample(time,lens,key,fill,focus);
                    if(time>=FinaleVault.Duration)
                    {
                        Outdoors(true);
                        Set(Beat.Aftermath);
                        city.Sample(FinaleCity.CutInside);
                    }
                    break;
                case Beat.Farewell:
                    Farewell(time);
                    break;
            }
        }
        static GameObject[] Roots(Scene scene)=>scene.GetRootGameObjects().Where(g=>g.activeSelf).ToArray();
        void Loaded(Scene scene,LoadSceneMode mode)
        {
            if(!IsBackdrop(scene))return;
            SceneManager.sceneLoaded-=Loaded;
            loading=null;port=scene;
            harbour=Roots(port);
            foreach(var root in harbour)
            {
                foreach(var behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
                    if(behaviour && behaviour.GetType().Namespace=="DarkWoods")behaviour.enabled=false;
                foreach(var c in root.GetComponentsInChildren<Camera>(true))c.enabled=false;
                foreach(var listener in root.GetComponentsInChildren<AudioListener>(true))listener.enabled=false;
                foreach(var audio in root.GetComponentsInChildren<AudioSource>(true))audio.enabled=false;
            }
            tower=Roots(gameObject.scene).Where(g=>g!=gameObject && g!=matte.gameObject && g!=hero.transform.root.gameObject).ToArray();
            Outdoors(true);
            city=new FinaleCity(port,lens);
            Set(Beat.City);
            city.Sample(0);
        }
        void Outdoors(bool on)
        {
            if(!on)city.SetVisible(false);
            foreach(var g in tower)if(g)g.SetActive(!on);
            foreach(var g in harbour)if(g)g.SetActive(on);
            SceneManager.SetActiveScene(on?port:gameObject.scene);
            grade.enabled=key.enabled=fill.enabled=!on;
            if(on)city?.SetVisible(true);
        }
        void End(bool destroy)
        {
            Set(Beat.Return);
            Fade(1);
            OpeningMenu.EnterEnding(destroy);
        }
        void OnDestroy()
        {
            SceneManager.sceneLoaded-=Loaded;
            if(loading==this)loading=null;
            if(voice)StopVoice();
            if(matte)Destroy(matte.gameObject);
            if(shadow)Destroy(shadow);
            city?.Dispose();vault?.Dispose();
            if(profile)
            {
                foreach(var entry in profile.components)Destroy(entry);
                Destroy(profile);
            }
        }
    }
}
