using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace DarkWoods
{
    // 前段为 Blender 的分件脱扣和抛出，末帧速度交给巡逻机的地面探测和弹跳。
    internal sealed class MechanicalBreak : MonoBehaviour
    {
        static Dictionary<string, Pose[]> clips;
        static int fps;
        readonly Dictionary<string, Part> parts = new();
        StudioRange range;
        float started;
        bool landed;

        static void Load()
        {
            if (clips != null) return;
            using var input = new BinaryReader(new MemoryStream(Resources.Load<TextAsset>("MechanicalBreak").bytes));
            if (input.ReadUInt32() != 0x314B5242) throw new InvalidDataException("MechanicalBreak");
            int count = input.ReadInt32(), frames = input.ReadInt32();
            fps = input.ReadInt32();
            clips = new Dictionary<string, Pose[]>(count);
            for (int i = 0; i < count; i++)
            {
                var poses = clips[input.ReadString()] = new Pose[frames];
                float F() => input.ReadSingle();
                for (int j = 0; j < frames; j++)
                    poses[j] = new Pose(new Vector3(F(), F(), F()), new Quaternion(F(), F(), F(), F()));
            }
        }

        static string Group(string model, Transform t)
        {
            string n = t.name;
            switch (model)
            {
                case "Bike":
                    if (t.parent && t.parent.name is "WheelFront" or "WheelRear") return t.parent.name;
                    return n == "前车筐" ? "Basket" : "Body";
                case "Ray":
                    if (n.StartsWith("Port")) return "Port";
                    if (n.StartsWith("Starboard")) return "Starboard";
                    return n.StartsWith("Caudal") ? "Caudal" : "Body";
                case "Mill":
                    if (n is "Lens0" or "Lens1") return "Rotor";
                    return n;
                case "Rat": return n is "Drive" or "Steer" ? n : "Body";
                case "Sweeper": return n is "BrushL" or "BrushR" ? n : "Body";
                default: return n;
            }
        }

        internal static void Play(StudioRange range, Transform model, string name)
        {
            if (!model) return;
            Load();
            var wreck = new GameObject("残骸 · " + name).AddComponent<MechanicalBreak>();
            wreck.transform.SetParent(range.transform, true);
            wreck.transform.SetPositionAndRotation(model.position, model.rotation);
            wreck.range = range;
            wreck.started = Time.time;
            var block = new MaterialPropertyBlock();
            foreach (var source in model.GetComponentsInChildren<MeshRenderer>())
            {
                if (!source.enabled || !source.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh) continue;
                string group = Group(name, source.transform);
                if (!clips.TryGetValue(name + "." + group, out var keys)) continue;
                if (!wreck.parts.TryGetValue(group, out var part))
                {
                    part = new Part(group, keys, wreck.transform);
                    wreck.parts.Add(group, part);
                }
                part.Copy(source, filter.sharedMesh, block);
            }
            foreach (var part in wreck.parts.Values) part.Center();
        }

        void Update()
        {
            float time = Time.time - started;
            if (!range || time >= 2.08f) { Destroy(gameObject); return; }
            foreach (var part in parts.Values)
            {
                if (!part.Step(time) || landed) continue;
                landed = true;
                range.LandPart(part.flight.Contact);
            }
        }

        sealed class Part
        {
            readonly Transform pivot;
            readonly Pose[] keys;
            readonly Quaternion basis;
            readonly bool fixedBase;
            Vector3 start;
            Bounds bounds;
            internal RangeWreck.Piece flight;

            internal Part(string group, Pose[] keys, Transform parent)
            {
                this.keys = keys;
                fixedBase = group == "Base";
                basis = parent.rotation;
                pivot = new GameObject(group).transform;
                pivot.SetParent(parent, false);
            }

            internal void Copy(MeshRenderer source, Mesh mesh, MaterialPropertyBlock block)
            {
                if (pivot.childCount == 0) bounds = source.bounds;
                else bounds.Encapsulate(source.bounds);
                var obj = new GameObject(source.name);
                var t = source.transform;
                obj.transform.SetPositionAndRotation(t.position, t.rotation);
                obj.transform.localScale = t.lossyScale;
                obj.transform.SetParent(pivot, true);
                obj.AddComponent<MeshFilter>().sharedMesh = mesh;
                var copy = obj.AddComponent<MeshRenderer>();
                copy.shadowCastingMode = source.shadowCastingMode;
                var materials = source.sharedMaterials;
                copy.sharedMaterials = materials;
                if (!source.HasPropertyBlock()) return;
                source.GetPropertyBlock(block);
                copy.SetPropertyBlock(block);
                for (int i = 0; i < materials.Length; i++)
                {
                    source.GetPropertyBlock(block, i);
                    if (!block.isEmpty) copy.SetPropertyBlock(block, i);
                }
            }

            internal void Center()
            {
                start = bounds.center;
                Vector3 offset = pivot.InverseTransformPoint(start);
                foreach (Transform mesh in pivot) mesh.localPosition -= offset;
                pivot.position = start;
            }

            internal bool Step(float time)
            {
                if (fixedBase)
                {
                    pivot.localScale = Vector3.one * (1 - Mathf.SmoothStep(0, 1, (time - 1.72f) / .35f));
                    return false;
                }
                float release = (keys.Length - 1f) / fps;
                if (flight == null)
                {
                    float f = Mathf.Min(keys.Length - 1, time * fps);
                    int i = Mathf.Min(keys.Length - 2, (int)f);
                    Pose a = keys[i], b = keys[i + 1];
                    pivot.SetPositionAndRotation(start + basis * Vector3.Lerp(a.position, b.position, f - i),
                        basis * Quaternion.Slerp(a.rotation, b.rotation, f - i));
                    if (time < release) return false;
                    Vector3 velocity = basis * (b.position - a.position) * fps;
                    (b.rotation * Quaternion.Inverse(a.rotation)).ToAngleAxis(out float angle, out Vector3 axis);
                    Vector3 spin = basis * axis * (Mathf.DeltaAngle(0, angle) * fps);
                    float radius = Mathf.Max(.035f, bounds.extents.magnitude * .38f);
                    flight = new RangeWreck.Piece(pivot, pivot.position, velocity, spin, radius, true, release);
                }
                return flight.Step(time);
            }
        }
    }
}
