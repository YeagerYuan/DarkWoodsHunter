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
            var mark = terminal.复活位置;
            if (!mark) return null;
            var root = new GameObject("分子打印机 · " + terminal.name);
            if (root.scene != terminal.gameObject.scene)
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, terminal.gameObject.scene);
            var printer = root.AddComponent<MolecularPrinter>();
            // 港口型沿用同一套动作和铰点。调试原版与教程仍使用原设备。
            bool port = DeviceRig.IsPort(terminal.gameObject);
            printer.rig = DeviceRig.Create(root.transform, port ? "PortPrinter" : "Printer");
            if (printer.rig)
            {
                printer.molecule = printer.rig.transform.Find("Helix").gameObject;
                if (port) printer.MatchStation(terminal);
                // 两件设备都朝本地 +Z。玩家从正面看时，画面左侧是设备的 +X。
                var facing = Quaternion.Euler(0, terminal.transform.eulerAngles.y, 0);
                var floor = FindSpace(terminal.transform, facing, mark.position);
                terminal.PlaceSpawn(floor, facing);
                var cabinet = printer.rig.transform.Find("Cabinet").GetComponent<MeshFilter>().sharedMesh;
                root.transform.SetPositionAndRotation(floor - Vector3.up * cabinet.bounds.min.y, facing);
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

        static Vector3 FindSpace(Transform desk, Quaternion facing, Vector3 fallback)
        {
            // 检查舱底四角和开门通道。两侧都受阻时沿正面再试一排。
            bool Fits(Vector3 offset, out Vector3 floor, float depth = .85f)
            {
                floor = Ground(desk.position + facing * offset, desk, out var support, depth);
                if (!support) return false;
                for (int corner = 0; corner < 4; corner++)
                {
                    var p = floor + facing * new Vector3((corner & 1) == 0 ? -.61f : .61f, 0,
                        (corner & 2) == 0 ? -.61f : .61f);
                    var foot = Ground(p, desk, out var below);
                    if (!below || Mathf.Abs(foot.y - floor.y) > .13f) return false;
                }
                var center = floor + facing * new Vector3(0, 1.32f, .22f);
                foreach (var c in Physics.OverlapBox(center, new Vector3(.89f, 1.21f, 1.11f),
                    facing, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    if (c == support || c.transform.IsChildOf(desk) || c.attachedRigidbody ||
                        c.GetComponentInParent<Hunter>() || c.GetComponentInParent<Monster>()) continue;
                    return false;
                }
                return true;
            }
            foreach (float forward in new[] { 0f, 1.1f, 2.1f })
            {
                if (Fits(new(-1.55f, 0, forward), out var right)) return right;
                if (Fits(new(1.55f, 0, forward), out var left)) return left;
            }
            // 窄台只能容纳电脑。打印机放在台侧的地面，不移动台上的任何物体。
            foreach (float width in new[] { 2.35f, 2.65f, 2.95f })
            {
                if (Fits(new(-width, 0, 0), out var right, 1.8f)) return right;
                if (Fits(new(width, 0, 0), out var left, 1.8f)) return left;
            }
            return Ground(fallback, desk, out _);
        }

        static Vector3 Ground(Vector3 point, Transform terminal, out Collider support, float depth = .85f)
        {
            // 复活点通常略高于地面。跳过玩家、设备和触发区，避免把舱体架在角色或交互碰撞上。
            var hits = Physics.RaycastAll(point + Vector3.up * .3f, Vector3.down, depth,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            support = null;
            float closest = float.PositiveInfinity;
            foreach (var hit in hits)
            {
                if (hit.distance >= closest || hit.normal.y < .8f || hit.transform.IsChildOf(terminal)
                    || hit.rigidbody || hit.collider.GetComponentInParent<Hunter>()) continue;
                support = hit.collider;
                point = hit.point;
                closest = hit.distance;
            }
            return point;
        }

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
