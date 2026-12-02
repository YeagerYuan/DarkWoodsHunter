using System;
using UnityEngine;
namespace DarkWoods
{
    [Serializable] public struct SoundEntry { public string name; public AudioClip clip; }
    public class GameLibrary : ScriptableObject
    {
        public PlayerBalance 玩家;
        public MonsterData[] 怪物;
        public GameObject[] 手持模型, 示例武器;
        public GameObject 浮台,补给台,回血包;
        public SoundEntry[] 声音;
        public string[] 关卡; public string[] 自建关卡路径=Array.Empty<string>();
        public MonsterData Get(string key)
        {
            return Array.Find(怪物,m=>m && (m.name==key || m.名称==key));
        }
        public void Sound(string key,AudioSource source,float pitch=1)
        {
            if(!source)return;
            foreach(var s in 声音) if(s.name==key && s.clip){source.pitch=pitch;source.PlayOneShot(s.clip);return;}
        }
    }
}
