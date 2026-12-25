using System;
using UnityEngine;
namespace DarkWoods
{
    [Serializable] public struct SoundEntry { public string name; public AudioClip clip; }
    public class GameLibrary : ScriptableObject
    {
        public PlayerBalance 玩家;
        public LeviathanSettings 港区利维坦;
        public Material 利维坦白模;
        public MonsterData[] 怪物;
        public GameObject[] 手持模型, 示例武器;
        public GameObject 浮台,补给台,回血包;
        public SoundEntry[] 声音;
        public string[] 关卡; public string[] 自建关卡路径=Array.Empty<string>();
        public MonsterData Get(string key)
        {
            var match=Array.Find(怪物,m=>m && (m.name==key || m.名称==key));
            if(match)return match;
            string alias=key switch {
                "Grunt_Drone" or "DA_Drone_Standard"=>"标准巡逻机器人",
                "DA_Drone_Striker"=>"中等巡逻机器人",
                "DA_Drone_Tanker"=>"重装巡逻机器人",
                _=>null
            };
            return alias==null?null:Array.Find(怪物,m=>m && m.名称==alias);
        }
        public void Sound(string key,AudioSource source,float pitch=1)
        {
            if(!source)return;
            foreach (var entry in 声音)
            {
                if (entry.name != key || !entry.clip) continue;
                var clip = entry.clip;
                if ((key == "S_Rifle" || key == "S_PillarAlarm") &&
                    source.TryGetComponent<Hunter>(out var player) && player.isActiveAndEnabled &&
                    player.arena && player.arena.library == this)
                    clip = player.CombatVariant(key, pitch, clip);
                source.pitch = pitch;
                source.PlayOneShot(clip);
                return;
            }
        }
    }
}
