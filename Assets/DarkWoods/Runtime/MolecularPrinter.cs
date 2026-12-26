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
            printer.rig = DeviceRig.Create(root.transform, "Printer");
            if (printer.rig) printer.molecule = printer.rig.transform.Find("Helix").gameObject;
            return printer;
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
