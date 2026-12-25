using System.Linq;
using UnityEngine;
namespace DarkWoods
{
    // The connection to the street stays fixed while the interior grows away from it.
    [DisallowMultipleComponent]
    public sealed class PortFoundry : MonoBehaviour
    {
        public Monster 炉体;
        public GameObject 待机外壳, 内闸;
        public P15RoomTemplate Shared {get;private set;}
        bool dressed;

        internal void Dress()
        {
            if(dressed)return;
            dressed=true;
            待机外壳.SetActive(false);
            炉体.gameObject.SetActive(false);
            var parts=transform.Cast<Transform>().Select(t=>t.gameObject).ToArray();
            if(gameObject.scene.name!="修普诺斯港")
            {
                gameObject.AddComponent<P15Foundry>().Interior(parts);
                return;
            }
            var source=P15RoomTemplate.Load();
            if(!source)throw new System.InvalidOperationException("缺少同步场地，请在编辑器保存巴贝奇独立关。");
            // 炉门门套 includes the entire old upper wall ring. Only the passage and shutter stay.
            foreach(var part in parts)
            {
                if(part==炉体.gameObject || part==内闸 || part.name=="P1_独立奖励点" ||
                    part.name.StartsWith("过渡段") || part.name.StartsWith("内闸"))continue;
                part.SetActive(false);
            }
            Shared=Instantiate(source,transform,false);
            Shared.name="巴贝奇 · 同步铸造场";
            Shared.transform.localPosition=Vector3.right*source.Offset(内闸.transform.localPosition.x);
            Shared.OpenEntrance(内闸.GetComponent<BoxCollider>().size.x*.5f);
            炉体.transform.SetParent(Shared.transform,false);
            炉体.transform.SetLocalPositionAndRotation(Shared.bossPosition,Shared.bossRotation);
            var geometry=Shared.transform.Cast<Transform>().Select(t=>t.gameObject).ToArray();
            Shared.gameObject.AddComponent<P15Foundry>().Interior(geometry);
        }

        internal void Wake(Arena arena)
        {
            内闸.SetActive(true);
            // The old whitebox may otherwise render for one frame before Monster.Start.
            foreach(var mesh in 炉体.GetComponentsInChildren<Renderer>(true))mesh.enabled=false;
            foreach(var collider in 炉体.GetComponentsInChildren<Collider>(true))collider.enabled=false;
            炉体.EnteringFurnace=true;
            炉体.gameObject.SetActive(true);
            arena.TrackResident(炉体);
        }
    }
}
