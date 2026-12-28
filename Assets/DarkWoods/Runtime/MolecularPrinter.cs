using UnityEngine;

namespace DarkWoods
{
    // 复活点是游戏坐标，打印机不能给狭窄的登船通道添加碰撞。
    internal sealed class MolecularPrinter : MonoBehaviour
    {
        DeviceRig rig;
        GameObject molecule;
        HunterBody occupant;
        float closing;
        bool waiting;

        public static MolecularPrinter Place(MemoryTerminal terminal)
        {
            var root = new GameObject("分子打印机 · " + terminal.name);
            var printer = root.AddComponent<MolecularPrinter>();
            var mark = terminal.复活位置;
            printer.Position(mark ? new Pose(mark.position, mark.rotation) :
                new Pose(terminal.transform.position + terminal.transform.forward * 1.25f, terminal.transform.rotation));
            // 港口型沿用同一套动作和铰点。调试原版与教程仍使用原设备。
            bool port = DeviceRig.IsPort(terminal.gameObject);
            printer.rig = DeviceRig.Create(root.transform, port ? "PortPrinter" : "Printer");
            if (printer.rig)
            {
                printer.molecule = printer.rig.transform.Find("Helix").gameObject;
                if (port) printer.MatchStation(terminal);
            }
            return printer;
        }

        // 取关卡已有的站点引用。改名或挪动终端不影响涂装，玻璃、灯和分子仍共用原图集。
        void MatchStation(MemoryTerminal terminal)
        {
            var hero = Hunter.Current;
            if (!hero || !hero.arena || !hero.arena.TryGetComponent<HypnosPort>(out var port)
                || port.gameObject.scene != terminal.gameObject.scene) return;
            // 同一终端只换静态机柜，扫描轨迹、屏幕与互动仍属于原预制体。
            if (port.记忆体机柜)
            {
                var console = terminal.GetComponentInChildren<DeviceRig>(true);
                var cabinet = console ? console.transform.Find("Console") : null;
                if (cabinet && cabinet.TryGetComponent<MeshFilter>(out var body))
                    body.sharedMesh = port.记忆体机柜;
            }
            int station = port.记忆体 == null ? -1 : System.Array.IndexOf(port.记忆体, terminal);
            // 铸造厂、巴贝奇和雨后遗城 01 号门保留橙色工业漆。
            if (station == 2 || port.bossTerminals[1] == terminal)
                rig.Coat(port.打印机海蓝漆 ? port.打印机海蓝漆 : rig.portHarbor);
            else if (station is 3 or 4 || port.bossTerminals[2] == terminal || (station == 0 && port.UsesWhale))
                rig.Coat(port.打印机灰绿漆 ? port.打印机灰绿漆 : rig.portSage);
            else if (port.打印机原漆)
                rig.Coat(port.打印机原漆);
        }

        public void Position(Pose pose) =>
            transform.SetPositionAndRotation(pose.position, Quaternion.Euler(0, pose.rotation.eulerAngles.y, 0));

        // Hunter 在淡入、开门和交还控制时驱动前半段，随后由舱体负责关门。
        public void Open(float amount)
        {
            if (!rig) return;
            waiting = amount >= 1;
            closing = 0;
            rig.gameObject.SetActive(true);
            rig.Frame(Mathf.Lerp(1, 31, amount));
            molecule.SetActive(false);
            if (!occupant && Hunter.Current && Hunter.Current.TryGetComponent(out occupant))
                occupant.StandOnPrinter(this);
        }

        // 脚底跟随打印托盘、斜台和踏板。碰撞体及第一人称视点沿用复活位置。
        internal float FootHeight(Vector3 world)
        {
            var p = transform.InverseTransformPoint(world);
            float distance = new Vector2(p.x, p.z).magnitude;
            float height = Mathf.Lerp(.46f, .08f, Mathf.SmoothStep(0, 1, (distance - .56f) / .38f));
            return Mathf.Clamp(height - p.y, 0, .51f) * Mathf.Clamp01((1.12f - distance) / .18f);
        }

        void LateUpdate()
        {
            var hunter = Hunter.Current;
            if (!hunter || !rig) return;
            Vector3 p = transform.InverseTransformPoint(hunter.transform.position);
            bool sameFloor = p.y > -1.8f && p.y < 2.5f;
            // 旧关的引桥允许从舱背穿行，镜头进入待机设备时让出视野。
            if (!waiting)
            {
                bool inside = sameFloor && p.x*p.x + p.z*p.z < .91f;
                bool visible = hunter.Reconstructing || !inside;
                if (rig.gameObject.activeSelf != visible) rig.gameObject.SetActive(visible);
                return;
            }
            if (hunter.Reconstructing) return;
            // 覆盖左开门扇的整个扫掠区域。回头走入时反向退回。
            bool occupied = sameFloor && Mathf.Abs(p.x) < 1.44f && p.z > -1.08f && p.z < 2.18f;
            if (occupied && closing == 0) return;
            closing = Mathf.MoveTowards(closing, occupied ? 0 : 1, Time.deltaTime * (occupied ? 3 : .91f));
            rig.Frame(Mathf.Lerp(47, 80, closing));
            molecule.SetActive(closing > .63f);
            if (closing >= 1)
            {
                waiting = false;
                occupant = null;
            }
        }
    }
}
