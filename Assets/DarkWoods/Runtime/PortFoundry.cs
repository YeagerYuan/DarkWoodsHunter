using UnityEngine;
namespace DarkWoods
{
    // One copy of the pit. The player, HUD and the city remain in the same scene.
    [DisallowMultipleComponent]
    public sealed class PortFoundry : MonoBehaviour
    {
        public Monster 炉体;
        public GameObject 待机外壳, 内闸;
        bool dressed;
        internal void Dress()
        {
            if(dressed)return;
            dressed=true;
            var parts=new GameObject[transform.childCount];
            for(int i=0;i<parts.Length;i++)parts[i]=transform.GetChild(i).gameObject;
            gameObject.AddComponent<P15Foundry>().Interior(parts);
        }
        internal void Wake(Arena arena)
        {
            待机外壳.SetActive(false);
            内闸.SetActive(true);
            炉体.gameObject.SetActive(true);
            arena.TrackResident(炉体);
        }
    }
}
