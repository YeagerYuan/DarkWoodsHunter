using UnityEngine;
using UnityEngine.AI;
namespace DarkWoods
{
    [DefaultExecutionOrder(-100)]
    public class ArenaNavigation : MonoBehaviour
    {
        public NavMeshData 地面导航;
        NavMeshDataInstance instance;
        void OnEnable(){if(地面导航)instance=NavMesh.AddNavMeshData(地面导航);}
        void OnDisable(){if(instance.valid)instance.Remove();}
    }
}
