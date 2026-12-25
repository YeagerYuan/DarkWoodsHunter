using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace DarkWoods.EditorTools
{
    internal static class PortSwitchAudit
    {
        public static void Run()
        {
            if (!Application.isBatchMode) return;
            using var report = new StreamWriter("Logs/PortSwitchAudit.txt");
            int count = 0;
            foreach (string path in Directory.GetFiles("Assets/DarkWoods", "*.unity", SearchOption.AllDirectories))
            {
                count++;
                var scene = EditorSceneManager.OpenScene(path.Replace('\\','/'), OpenSceneMode.Single);
                T[] All<T>() where T : Component => scene.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<T>(true)).ToArray();
                var buttons = All<ColorSwitch>();
                var doors = All<ColorGate>();
                var lifts = All<Elevator>();
                if (buttons.Length + doors.Length + lifts.Length == 0) continue;
                report.WriteLine($"{path} 红{buttons.Count(b=>b.颜色==GateColor.红色)} 蓝{buttons.Count(b=>b.颜色==GateColor.蓝色)} 门{doors.Length} 梯{lifts.Length}");
                foreach (var g in doors)
                    if (!buttons.Any(b=>b.颜色==g.颜色 && b.绑定门.Contains(g)))
                        report.WriteLine($"缺按钮 {g.name} {g.颜色} {g.transform.position} active={g.isActiveAndEnabled}");
                Physics.SyncTransforms();
                foreach (var b in buttons)
                {
                    var center=b.transform.position;
                    bool clear=false;
                    for(int i=0;i<16 && !clear;i++)
                    {
                        Vector3 from=center+Quaternion.Euler(0,22.5f*i,0)*Vector3.forward*3;
                        if(Physics.Linecast(from,center,out var hit,-1,QueryTriggerInteraction.Ignore) &&
                            hit.collider.GetComponentInParent<ColorSwitch>()==b)clear=true;
                    }
                    if(!clear || !b.GetComponentsInChildren<MeshFilter>().Any(f=>f.sharedMesh))
                        report.WriteLine($"遮挡或缺模型 {b.name} {center}");
                    if (!b.isActiveAndEnabled || !b.GetComponentsInChildren<Collider>().Any(c=>c.enabled&&!c.isTrigger) ||
                        !b.GetComponentsInChildren<Renderer>().Any(r=>r.enabled) ||
                        b.绑定门.Any(g=>!g || g.颜色!=b.颜色) || b.绑定升降梯.Any(e=>!e) ||
                        !(b.绑定门.Any() || b.绑定升降梯.Any() || lifts.Any(e=>e.IsBoundTo(b))))
                        report.WriteLine($"检查 {b.name} {b.颜色} {b.transform.position} active={b.isActiveAndEnabled}");
                }
                foreach(var e in lifts) if(e.绑定按钮.Any(b=>!b)) report.WriteLine($"空引用 {e.name} {e.transform.position}");
                report.Flush();
            }
            report.WriteLine($"扫描完成 {count}");
        }
    }
}
