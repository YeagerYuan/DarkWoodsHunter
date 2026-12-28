#if UNITY_EDITOR
using System;
using System.Collections;

using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using Object=UnityEngine.Object;

namespace DarkWoods.EditorTools
{
    // 路线观察和隔离 PlayMode 的阶段台词检查。
    public static class SonnyChecks
    {
        const string LogFile="Library/SonnyPlay.txt";
        const BindingFlags Fields=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;

        static T Read<T>(object owner,string member)
        {
            if(owner==null)throw new InvalidOperationException("No owner for "+member);
            var type=owner.GetType();
            var f=type.GetField(member,Fields);
            object value=f!=null?f.GetValue(owner):type.GetProperty(member,Fields)?.GetValue(owner);
            if(value is T result)return result;
            throw new InvalidOperationException(type.Name+"."+member+" missing/null");
        }

        internal static IEnumerable WhaleDialogue(Hunter hero,Leviathan whale,Action<bool,string> check)
        {
            var hud=hero.GetComponent<HunterHUD>();
            var root=Read<VisualElement>(hud,"root");
            // 即便用户把第一阶段也留空，仍用临时对白检查切段打断。
            hud.SpeakSonny("切段前测试");
            yield return null;
            var speaker=Read<object>(hud,"sonny");
            var bot=Read<Transform>(speaker,"bot");
            var paper=Read<RectTransform>(speaker,"paper");
            var bank=BossSpeech.Load();
            var saved=bank.利维坦;
            check(saved.各阶段.Length==3,"three editable Leviathan lines");
            // 只替换内存中的脚本，以便台词栏在用户填词后仍可回归测试。
            var script=new BossSpeech.Script{各阶段=new[]{saved.各阶段[0],new BossSpeech.Line(),new BossSpeech.Line()}};
            IEnumerable Select(int phase,bool bossTab=false)
            {
                hero.tuning=true;
                yield return null;
                if(bossTab)
                {
                    var tab=root.Q("tabs").Query<Button>().ToList().Single(b=>b.text=="极性与 Boss 调试");
                    using var open=NavigationSubmitEvent.GetPooled();
                    open.target=tab;
                    tab.SendEvent(open);
                    check(tab.ClassListContains("selected"),"standalone switcher on boss debug tab");
                }
                var area=root.Q<ScrollView>("options");
                var button=area.Q<Button>("leviathan-phase-"+phase);
                check(Time.timeScale==0 && button!=null && button.enabledInHierarchy &&
                    area.Query<Button>().ToList().Count(b=>b.name?.StartsWith("leviathan-phase-")==true)==3,
                    "three standalone phase buttons, selecting "+phase);
                using(var submit=NavigationSubmitEvent.GetPooled()){submit.target=button;button.SendEvent(submit);}
                yield return null;
                check(!hero.tuning && Time.timeScale>0 && whale.PhaseIndex==phase-1 && whale.Life==whale.CurrentPhase.核心生命 &&
                    whale.Shield==whale.CurrentPhase.破盾所需累计反射秒数,"phase button resets combat "+phase);
            }
            try
            {
                bank.利维坦=script;
                foreach(var step in Select(3))yield return step;
                for(int i=0;i<10;i++)yield return null;
                check(!bot.gameObject.activeSelf && !paper.gameObject.activeInHierarchy && !Read<bool>(speaker,"Speaking"),
                    "empty stage silences previous line and stows Sonny");
                script.各阶段[1].台词="二阶段测试";
                script.各阶段[2].台词="三阶段测试";
                foreach(var step in Select(2))yield return step;
                float startDepth=hero.eye.WorldToViewportPoint(bot.position).z;
                check(bot.gameObject.activeSelf && paper.gameObject.activeInHierarchy && Read<string>(hud,"spokenText")==script.各阶段[1].台词,
                    "new phase two line launches Sonny");
                for(int i=0;i<4;i++)yield return null;
                LeviathanCheck.CaptureFrame(hero.eye,"SonnyLift");
                for(int i=0;i<6;i++)yield return null;
                var view=hero.eye.WorldToViewportPoint(bot.position);
                check(view.z>startDepth+.4f && view.x>0 && view.x<.35f && view.y>0 && view.y<1,"shoulder to clear speaking position");
                LeviathanCheck.CaptureFrame(hero.eye,"SonnyTalk");
                while(Read<bool>(speaker,"Speaking"))yield return null;
                for(int i=0;i<2;i++)yield return null;
                check(!paper.gameObject.activeInHierarchy && bot.gameObject.activeSelf &&
                    hero.eye.WorldToViewportPoint(bot.position).z<view.z,"return flight after final subtitle");
                LeviathanCheck.CaptureFrame(hero.eye,"SonnyReturn");
                for(int i=0;i<8;i++)yield return null;
                check(!bot.gameObject.activeSelf,"speaker hidden after return");
                LeviathanCheck.CaptureFrame(hero.eye,"SonnyIdle");
                foreach(var step in Select(2))yield return step;
                check(Read<bool>(speaker,"Speaking"),"restart replays phase line");
                foreach(var step in Select(3))yield return step;
                check(Read<string>(hud,"spokenText")==script.各阶段[2].台词,"phase three uses its own words");
                foreach(var step in Select(1,true))yield return step;
            }
            finally{bank.利维坦=saved;}
        }

        public static void Check(string encounter,Hunter hero)
        {
            var scene=SceneManager.GetActiveScene();
            string tag=$"{encounter} scene={scene.name} frame={Time.frameCount} t={Time.time:F2}";
            void Require(bool ok,string why)
            {
                if(!ok)throw new InvalidOperationException("Sonny "+encounter+" | "+why);
            }
            try
            {
                Require(Application.isPlaying && hero && hero==Hunter.Current && hero.gameObject.scene==scene,"no local live player");
                Require(hero.eye && hero.health>0 && !hero.Frozen && Time.timeScale>0,"guide must not freeze the player");
                bool port=encounter=="start" || encounter=="port" || encounter=="end";
                Require(port || encounter=="P1" || encounter=="P1Field" || encounter=="P3","unknown QA checkpoint");
                if(port)Require(scene.name=="修普诺斯港" && Object.FindFirstObjectByType<HypnosPort>(),"wrong port scene");
                if(encounter=="P1" || encounter=="P1Field")Require(hero.arena.Boss && hero.arena.Boss.P15,"expected the live P15 hoist/furnace version");
                if(encounter=="P3")Require(TrafficNexus.Instance && TrafficNexus.Instance.gameObject.scene==scene,"missing nexus");

                var hud=hero.GetComponent<HunterHUD>();
                Require(hud && Read<HunterHUD>(hero,"portHUD")==hud,"port channel not bound to this player");
                Require(!Read<bool>(hud,"modal"),"modal took over input");
                var speaker=Read<object>(hud,"sonny");
                var bot=Read<Transform>(speaker,"bot");
                bool speaking=Read<bool>(speaker,"Speaking");
                bool airborne=speaking || Read<float>(speaker,"flight")>0;
                Require(bot && bot.gameObject.scene==scene && bot.gameObject.activeInHierarchy==airborne,"Sonny flight lifetime");
                var rigs=bot.GetComponentsInChildren<SonnyFlightVisual>(true);
                Require(rigs.Length==1 && rigs[0].isActiveAndEnabled==airborne && rigs[0].name=="Sonny01B","wrong flight visual");
                var rig=rigs[0];
                var nodes=rig.GetComponentsInChildren<Transform>(true);
                Transform Part(string name)=>nodes.FirstOrDefault(n=>n.name==name);
                var pendant=Part("Pendant");
                Require(Part("Head") && Part("Wing_L") && Part("Wing_R") && Part("Tip_L") && Part("Tip_R"),"missing wing rig");
                Require(pendant && Part("Vial") && Part("Orchid") && Part("Vial").IsChildOf(pendant) &&
                    Part("Orchid").IsChildOf(pendant),"bottle or orchid detached");
                Require(!rig.GetComponentsInChildren<Collider>(true).Any(c=>c.enabled && !c.isTrigger),"companion blocks shots");
                var renderers=rig.GetComponentsInChildren<MeshRenderer>(true);
                Require(renderers.Length>0 && renderers.All(m=>m.GetComponent<MeshFilter>() && m.GetComponent<MeshFilter>().sharedMesh),
                    "mesh missing");
                int shown=renderers.Count(m=>m.enabled && !m.forceRenderingOff && m.gameObject.activeInHierarchy);
                var at=hero.eye.WorldToViewportPoint(bot.position);
                if(shown>0 && at.z>0)Require(at.x<.35f || at.x>.65f,"pilot overlaps the reticle");
                if(encounter=="start")Require(shown>0 && at.z>0 && at.x>0 && at.x<1 && at.y>0 && at.y<1,
                    "entrance should have a clear shoulder, shown="+shown+" view="+at);

                var script=Read<string>(hud,"spokenText");
                var paper=Read<RectTransform>(speaker,"paper");
                var speech=Read<TMP_Text>(speaker,"speech");
                var canvas=paper.GetComponent<Canvas>();
                var line=Read<object>(speaker,"line");
                string plain=Read<string>(line,"Plain");
                var clip=Read<AudioSource>(hud,"voice").clip;
                var voice=Read<AudioSource>(hud,"voice");
                Require(!string.IsNullOrWhiteSpace(script) && script==plain,"empty or different speech");
                Require(clip && clip.samples>0 && voice && voice.clip==clip && voice.volume>0,"syllable track missing");
                Require(!Read<bool>(speaker,"Choosing") && paper.IsChildOf(bot) && canvas &&
                    canvas.renderMode==RenderMode.WorldSpace && canvas.worldCamera==hero.eye,"not a world-space companion line");
                Require(paper.gameObject.activeInHierarchy==speaking,"caption lifetime");
                Require(!Read<bool>(hud,"introPending"),"arrival repeated");
                bool Match(string text)=>script==new SonnyLine(text??"").Plain;
                var arrival=Match(SonnyVoiceBank.Load().入港台词);
                var other=SonnyDialogue.Load();
                var approved=new[]{other.机关开门,other.初见障碍石,other.旧港运输船,other.首次轰炸};
                var bank=BossSpeech.Load();
                bool configured=false;
                if(bank)
                {
                    foreach(var sceneScript in new[]{bank.巴贝奇,bank.利维坦,bank.交通中枢})
                        configured|=Match(sceneScript.击败.台词) || System.Array.Exists(sceneScript.各阶段,l=>Match(l.台词));
                    configured|=Match(bank.逻辑强力场.台词) || Match(bank.出舱.台词);
                }
                Require(arrival || (encounter!="start" && (configured || System.Array.Exists(approved,l=>Match(l.台词)))),"unexpected route advice: "+script);
                if(encounter=="P1Field")
                    Require(hero.arena.Boss.Pulsing && speaking && Match(bank.逻辑强力场.台词),"missing first field warning");
                if(encounter=="start")
                    Require(speaking && paper.gameObject.activeInHierarchy && speech.isActiveAndEnabled,"no arrival line: "+script);
                if(encounter=="end")Require(!airborne && shown==0,"Sonny must return to shoulder at vault");
                if(speaking)Require(!string.IsNullOrWhiteSpace(speech.text) && script.Contains(speech.text),"page differs from active utterance");
                var battle=Read<VisualElement>(hud,"battle");
                foreach(var name in new[]{"feedback","healTrack","notice","nearby","shieldHint","hints","bindings","shortcuts","bossCue"})
                    Require(battle.Q(name)==null,"obsolete HUD element "+name);
                File.AppendAllText(LogFile,$"PASS {tag} model={rig.name} visibleParts={shown}/{renderers.Length} view={at} "+
                    $"speaking={speaking} source={voice.clip.name} samples={clip.samples} page={speech.text} line={script}\n");
            }
            catch(Exception e)
            {
                File.AppendAllText(LogFile,"FAIL "+tag+" "+e.Message+"\n");
                throw;
            }
        }
    }
}
#endif
