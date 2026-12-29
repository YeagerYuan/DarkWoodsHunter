using UnityEngine;

namespace DarkWoods
{
    [RequireComponent(typeof(Arena))]
    public sealed class BattleScore : MonoBehaviour
    {
        public const string Credit = "配乐  Scott Buckley • www.scottbuckley.com.au\nCC BY 4.0 • creativecommons.org/licenses/by/4.0/\nHorizons / Catalyst / Terminus / Simulacra / Uprising / Goliath / Eyes In The Void / Into The Unknown / Monomyth – The Fury";
        public static float Volume
        {
            get=>PlayerPrefs.GetFloat("DarkWoods.Music",.23f);
            set=>PlayerPrefs.SetFloat("DarkWoods.Music",Mathf.Clamp01(value));
        }
        Arena arena;
        HypnosPort port;
        AudioSource current, previous;
        string selected;
        float check,combatUntil,volume;
        AudioSource Channel()
        {
            var a=gameObject.AddComponent<AudioSource>();
            a.playOnAwake=false;a.loop=true;a.spatialBlend=0;a.volume=0;
            return a;
        }
        void Start()
        {
            arena=GetComponent<Arena>();
            port=FindFirstObjectByType<HypnosPort>();
            current=Channel();previous=Channel();
        }
        // 两路都可能正在播放，选择回答或观看教学投影时保留切歌的交叉淡化。
        internal void AllowDuringReply(bool allow)
        {
            if(!current || current.ignoreListenerPause==allow)return;
            current.ignoreListenerPause=previous.ignoreListenerPause=allow;
        }
        string Pick()
        {
            if(arena.Nyx && !arena.Nyx.Cleared)return arena.Nyx.Phase>=3?"goliath":"eyes-in-the-void";
            if(arena.Whale && arena.Whale.Alive)return "monomyth-the-fury";
            if(TrafficNexus.Instance && TrafficNexus.Instance.Active)return "simulacra";
            if(port && port.ShipBattle)return "terminus";
            foreach(var unit in arena.Monsters)
            {
                if(!unit || !unit.data || !unit.isActiveAndEnabled || unit.dummy || unit.health<=0 || unit.StandingDown)continue;
                switch(unit.data.种类)
                {
                    case Family.叹息之柱:return unit.P15Final ? "goliath" : "uprising";
                    case Family.叹息之塔:return "eyes-in-the-void";
                    case Family.蜂王:return "into-the-unknown";
                }
                if(unit.InCombat || unit.data.种类==Family.叹息之石)
                    combatUntil=Time.time+4;
            }
            return Time.time<combatUntil?"catalyst":"horizons";
        }
        void Update()
        {
            if(Time.time>=check)
            {
                check=Time.time+.25f;
                volume=Volume;
                string next=Pick();
                if(next!=selected)
                {
                    selected=next;
                    var clip=Resources.Load<AudioClip>("Score/"+next);
                    if(clip)
                    {
                        (previous,current)=(current,previous);
                        current.Stop();
                        current.clip=clip;
                        current.volume=0;
                        current.Play();
                    }
                }
            }
            float step=.22f*Time.unscaledDeltaTime;
            current.volume=Mathf.MoveTowards(current.volume,volume,step);
            previous.volume=Mathf.MoveTowards(previous.volume,0,step);
            if(previous.volume<=0 && previous.clip){previous.Stop();previous.clip=null;}
        }
    }
}
