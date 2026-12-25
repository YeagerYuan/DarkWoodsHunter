using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkWoods.EditorTools
{
    public partial class DarkWoodsWorkshop
    {
        internal static (MonsterGate gate, HypnosPort.Room room)[] GateLocationsIn(Scene scene)
        {
            var port=Object.FindObjectsByType<HypnosPort>(FindObjectsInactive.Include,FindObjectsSortMode.None)
                .FirstOrDefault(x=>x.gameObject.scene==scene);
            return Object.FindObjectsByType<MonsterGate>(FindObjectsInactive.Include,FindObjectsSortMode.None)
                .Where(g=>g.gameObject.scene==scene && g.IsPrimary)
                .Select(g=>(gate:g, room:port ? port.DevRoom(g) : null))
                .OrderBy(entry=>HypnosPort.DevRouteOrder(entry.room))
                .ThenBy(entry=>entry.gate.name).ThenBy(entry=>entry.gate.transform.position.x).ToArray();
        }

        static void GateLocations()
        {
            var scene=SceneManager.GetActiveScene();
            var gates=GateLocationsIn(scene);
            EditorGUILayout.LabelField(scene.name+"  /  主门定位",EditorStyles.boldLabel);
            if(gates.Length==0)
            {
                EditorGUILayout.HelpBox("当前关卡没有主门。放置怪物门后可在检查器中配置。",MessageType.Info);
                return;
            }
            for(int i=0;i<gates.Length;i++)
            {
                var (gate,room)=gates[i];
                string title=room==null ? $"{gate.transform.parent?.name} / {gate.name}   {gate.transform.position:F0}" :
                    $"{HypnosPort.DevRoomLabel(room)}  /  {gate.name}";
                if(GUILayout.Button($"定位  {i+1:00}    {title}"))
                {
                    Selection.activeGameObject=gate.gameObject;
                    EditorGUIUtility.PingObject(gate.gameObject);
                    if(SceneView.lastActiveSceneView)
                        SceneView.lastActiveSceneView.Frame(new Bounds(gate.transform.position,Vector3.one*10f),false);
                }
            }
        }
    }
}
