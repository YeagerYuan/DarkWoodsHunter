#if UNITY_EDITOR
using System;
using System.Collections.Generic;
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
    // Read-only observations inside HypnosRouteCheck, after the frame's normal HUD update.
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
                Require(port || encounter=="P1" || encounter=="P3","unknown QA checkpoint");
                if(port)Require(scene.name=="修普诺斯港" && Object.FindFirstObjectByType<HypnosPort>(),"wrong port scene");
                if(encounter=="P1")Require(hero.arena.Boss && hero.arena.Boss.P15,"expected the live P15 hoist/furnace version");
                if(encounter=="P3")Require(TrafficNexus.Instance && TrafficNexus.Instance.gameObject.scene==scene,"missing nexus");

                var hud=hero.GetComponent<HunterHUD>();
                Require(hud && Read<HunterHUD>(hero,"portHUD")==hud,"port channel not bound to this player");
                Require(!Read<bool>(hud,"modal"),"modal took over input");
                var speaker=Read<object>(hud,"sonny");
                var bot=Read<Transform>(speaker,"bot");
                Require(bot && bot.gameObject.scene==scene && bot.gameObject.activeInHierarchy,"no scene-local Sonny");
                var rigs=bot.GetComponentsInChildren<SonnyFlightVisual>(true);
                Require(rigs.Length==1 && rigs[0].isActiveAndEnabled && rigs[0].name=="Sonny01B","wrong flight visual");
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
                bool speaking=Read<bool>(speaker,"Speaking");
                Require(!Read<bool>(hud,"introPending"),"arrival repeated");
                var arrival=script==SonnyVoiceBank.Load().入港台词.Replace("**","");
                var approved=(string[])typeof(HunterHUD).GetField("PortWords",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null);
                Require(arrival || (encounter!="start" && System.Array.IndexOf(approved,script)>=0),"unexpected route advice: "+script);
                if(encounter=="start")
                    Require(speaking && paper.gameObject.activeInHierarchy && speech.isActiveAndEnabled,"no arrival line: "+script);
                if(encounter=="end")Require(!speaking,"unexpected advice at vault");
                if(speaking)Require(!string.IsNullOrWhiteSpace(speech.text) && script.Contains(speech.text),"page differs from active utterance");
                var labels=Read<Dictionary<string,Label>>(hud,"labels");
                foreach(var name in new[]{"notice","nearby","shieldHint","bindings","shortcuts"})
                    Require(string.IsNullOrEmpty(labels[name].text),"duplicate HUD line "+name+"="+labels[name].text);
                string cue=labels["bossCue"].text??"";
                Require(!cue.Contains("用红枪") && !cue.Contains("同色盾") && !cue.Contains("举蓝盾") &&
                    !cue.Contains("斑马线") && !cue.Contains("升降台"),"duplicate tactical instructions: "+cue);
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
