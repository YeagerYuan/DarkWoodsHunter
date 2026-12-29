using System.Collections.Generic;
using UnityEngine;

namespace DarkWoods
{
    [AddComponentMenu("DarkWoods/记忆体电脑")]
    public class MemoryTerminal : MonoBehaviour
    {
        [Tooltip("绑定后依电脑朝向在旁边放置打印机，复活点跟随舱内。留空仅放电脑。")]
        public Transform 复活位置;
        [Min(.1f)] public float 交互距离 = 2.25f;
        public Renderer 屏幕;
        [Tooltip("可选。将固定光流的起点放在来路上，未设置时从电脑前方朝屏幕流动。")]
        public Transform 光流起点;
        static readonly List<MemoryTerminal> terminals = new();

        MolecularPrinter printer;
        internal MolecularPrinter Printer => printer ? printer : printer = MolecularPrinter.Place(this);
        DeviceRig crt;
        void Awake()
        {
            crt = GetComponentInChildren<DeviceRig>(true);
            if (!crt)
            {
                // 港区旧补给站与单独的物资预制体并存。只替换终端本身，保留补给台和复活点。
                crt = DeviceRig.Create(transform, "CRT");
                if (!crt) return;
                foreach (string part in new[] { "服务柱", "记忆屏", "读卡台", "壁灯", "底座", "支架", "终端机箱", "屏幕", "面板" })
                {
                    var old = transform.Find(part);
                    if (old) old.gameObject.SetActive(false);
                }
                if (!TryGetComponent<BoxCollider>(out _))
                {
                    var box = crt.gameObject.AddComponent<BoxCollider>();
                    box.size = new Vector3(.72f, 1.32f, .52f);
                    box.center = Vector3.up * .66f;
                }
            }
            屏幕 = crt.transform.Find("Phosphor").GetComponent<Renderer>();
            if (!TryGetComponent<MemorySignal>(out var signal)) signal = gameObject.AddComponent<MemorySignal>();
            signal.Bind(this, crt);
        }
        void Start()
        {
            // 等待教程、试战及场景实例完成绑定。
            if (复活位置 && !printer) printer = MolecularPrinter.Place(this);
        }

        internal void PlaceSpawn(Vector3 position, Quaternion facing)
        {
            // 外部标记也可能被剧情或其他关卡物体引用，保留它的世界坐标。
            if (复活位置 == transform || !复活位置.IsChildOf(transform))
            {
                复活位置 = new GameObject("打印机复活位置").transform;
                复活位置.SetParent(transform, false);
            }
            复活位置.SetPositionAndRotation(position + Vector3.up * .03f, facing);
        }

        System.Collections.IEnumerator Scan()
        {
            for (float t = 0; t < crt.motion.length; t += Time.deltaTime)
            {
                crt.Frame(1 + t * crt.motion.frameRate);
                yield return null;
            }
            crt.Frame(42);
        }
        void OnDestroy(){if(printer)Destroy(printer.gameObject);}
        void OnEnable()
        {
            terminals.Add(this);
            if(printer)printer.gameObject.SetActive(true);
        }
        void OnDisable()
        {
            terminals.Remove(this);
            if (crt && Uploaded) crt.Frame(42);
            if(printer)printer.gameObject.SetActive(false);
        }

        internal static MemoryTerminal AtCheckpoint(Hunter owner,Vector3 point)
        {
            foreach(var terminal in terminals)
                if(terminal && terminal.复活位置 && HarbourWorld.SameWorld(terminal.gameObject,owner.gameObject) &&
                   (terminal.复活位置.position-point).sqrMagnitude<.04f)return terminal;
            return null;
        }

        internal static MemoryTerminal Nearby(Hunter player)
        {
            MemoryTerminal best = null;
            float distance = float.PositiveInfinity;
            Vector3 probe = player.transform.position + Vector3.up * 1.35f;
            foreach (var terminal in terminals)
            {
                if (!terminal || !HarbourWorld.SameWorld(terminal.gameObject, player.gameObject)) continue;
                var point = terminal.屏幕 ? terminal.屏幕.bounds.center : terminal.transform.position + Vector3.up;
                var delta = point - probe;
                if (delta.sqrMagnitude > terminal.交互距离 * terminal.交互距离 || delta.sqrMagnitude >= distance) continue;
                if (Physics.Linecast(probe, point, out var hit, -1, QueryTriggerInteraction.Ignore)
                    && !hit.transform.IsChildOf(terminal.transform) && !hit.transform.IsChildOf(player.transform)) continue;
                best = terminal;
                distance = delta.sqrMagnitude;
            }
            return best;
        }

        public bool Uploaded {get;private set;}
        internal void Upload(Hunter player)
        {
            if(!SonnySignals.AllowTerminal(player,this))return;
            var marker = 复活位置;
            Vector3 point = marker ? marker.position : transform.position + transform.forward * 1.25f;
            if (Physics.Raycast(point + Vector3.up * .25f, Vector3.down, out var ground, 1.5f, -1, QueryTriggerInteraction.Ignore)
                && !ground.transform.IsChildOf(transform))
                point = ground.point + Vector3.up * .03f;
            Quaternion rotation = Quaternion.Euler(0, marker ? marker.eulerAngles.y : transform.eulerAngles.y, 0);
            player.health=player.balance.生命上限;
            Uploaded=true;
            bool topped = false;
            if (player.Prologue && player.pack != null)
            {
                for (int c = 0; c < 2; c++)
                {
                    if (player.pack.Equipped(c) == null) continue;
                    int total = player.magazine[c] + player.pack.Count((Item)c) + player.pack.CountStorage((Item)c);
                    if (total < 18 && player.pack.Add((Item)c, 18 - total, true) > 0) topped = true;
                }
            }
            player.SetCheckpoint(point,rotation,this);
            player.SaveSupplies();
            if (crt)
            {
                StopAllCoroutines();
                StartCoroutine(Scan());
            }
            player.Notice(topped ? "记忆体上传成功（已补充应急弹药）" : "记忆体上传成功");
        }
    }
}
