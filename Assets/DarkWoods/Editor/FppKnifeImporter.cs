using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace DarkWoods
{
    [ScriptedImporter(1, "fppknife")]
    public sealed class FppKnifeImporter : ScriptedImporter
    {
        const int ClipCount = 49;
        const float Rate = 30f;
        static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);

        static string Text(BinaryReader reader)
        {
            int count = reader.ReadInt32();
            if (count < 0 || count > 4096) throw new InvalidDataException("FK49 字符串长度无效");
            byte[] bytes = reader.ReadBytes(count);
            if (bytes.Length != count) throw new EndOfStreamException();
            string text = Utf8.GetString(bytes);
            if (text.Contains('\0')) throw new InvalidDataException("FK49 字符串包含空字符");
            return text;
        }

        static float Number(BinaryReader reader)
        {
            float value = reader.ReadSingle();
            if (!float.IsFinite(value)) throw new InvalidDataException("FK49 浮点数无效");
            return value;
        }

        static Vector3 Vector(BinaryReader r) => new Vector3(Number(r), Number(r), Number(r));

        static Quaternion Rotation(BinaryReader r)
        {
            var q = new Quaternion(Number(r), Number(r), Number(r), Number(r));
            if (Mathf.Abs(Quaternion.Dot(q, q) - 1f) > .001f)
                throw new InvalidDataException("FK49 四元数长度无效");
            return q;
        }

        // Adjacent keys share a slope on each segment, not across a change of direction.
        static AnimationCurve Curve(Vector4[] values, int axis, int frames)
        {
            if (values.Length == 1 && frames > 1)
            {
                float value = values[0][axis];
                return AnimationCurve.Constant(0f, (frames - 1) / Rate, value);
            }
            var keys = new Keyframe[values.Length];
            for (int i = 0; i < keys.Length; i++)
            {
                keys[i] = new Keyframe(i / Rate, values[i][axis]);
                if (i == 0) continue;
                float slope = (keys[i].value - keys[i - 1].value) / (keys[i].time - keys[i - 1].time);
                if (!float.IsFinite(slope)) throw new InvalidDataException("FK49 关键帧切线无效");
                keys[i - 1].outTangent = keys[i].inTangent = slope;
            }
            return new AnimationCurve(keys);
        }

        static void Track(BinaryReader reader, int frames, bool rotation, AnimationCurve[] curves, int offset)
        {
            int count = reader.ReadInt32();
            if (count != 1 && count != frames) throw new InvalidDataException("FK49 轨道长度不匹配");
            var values = new Vector4[count];
            for (int i = 0; i < count; i++)
            {
                if (!rotation)
                {
                    values[i] = Vector(reader);
                    continue;
                }
                var q = Rotation(reader);
                var v = new Vector4(q.x, q.y, q.z, q.w);
                values[i] = i > 0 && Vector4.Dot(values[i - 1], v) < 0f ? -v : v;
            }
            for (int axis = 0; axis < (rotation ? 4 : 3); axis++)
                curves[offset + axis] = Curve(values, axis, frames);
        }

        public override void OnImportAsset(AssetImportContext ctx)
        {
            using var r = new BinaryReader(File.OpenRead(ctx.assetPath));
            if (r.ReadUInt32() != 0x39344B46) throw new InvalidDataException("需要 FK49 动画文件");
            int paths = r.ReadInt32();
            if (paths < 1 || paths > 512 || r.ReadInt32() != ClipCount)
                throw new InvalidDataException("FK49 骨骼或动画数量无效");

            var set = ScriptableObject.CreateInstance<FppKnifeSet>();
            set.name = Path.GetFileNameWithoutExtension(ctx.assetPath);
            ctx.AddObjectToAsset("set", set);
            ctx.SetMainObject(set);
            set.knifePosition = Vector(r);
            set.knifeRotation = Rotation(r);
            set.knifeScale = Vector(r);
            if (set.knifeScale.x == 0 || set.knifeScale.y == 0 || set.knifeScale.z == 0)
                throw new InvalidDataException("FK49 刀具缩放不能为零");

            var bindings = new EditorCurveBinding[paths * 7];
            var unique = new HashSet<string>();
            for (int i = 0; i < paths; i++)
            {
                string path = Text(r);
                if (!unique.Add(path)) throw new InvalidDataException("FK49 重复骨骼路径 " + path);
                for (int axis = 0; axis < 7; axis++)
                {
                    string property = (axis < 3 ? "m_LocalPosition." : "m_LocalRotation.") + "xyzxyzw"[axis];
                    bindings[i * 7 + axis] = EditorCurveBinding.FloatCurve(path, typeof(Transform), property);
                }
            }

            set.clips = new AnimationClip[ClipCount];
            set.labels = new string[ClipCount];
            set.impactTimes = new float[ClipCount];
            unique.Clear();
            for (int i = 0; i < ClipCount; i++)
            {
                string name = Text(r);
                string label = Text(r);
                int frames = r.ReadInt32();
                float impact = Number(r);
                if (string.IsNullOrWhiteSpace(name) || !unique.Add(name) || string.IsNullOrWhiteSpace(label) ||
                    frames < 1 || frames > 4096 || (impact != -1f && (impact < 0f || impact > (frames - 1) / Rate + .0001f)))
                    throw new InvalidDataException("FK49 动画信息无效 " + name);

                var curves = new AnimationCurve[bindings.Length];
                for (int j = 0; j < paths; j++)
                {
                    Track(r, frames, false, curves, j * 7);
                    Track(r, frames, true, curves, j * 7 + 3);
                }
                var clip = new AnimationClip { name = name, frameRate = Rate };
                ctx.AddObjectToAsset("clip_" + name, clip);
                AnimationUtility.SetEditorCurves(clip, bindings, curves);
                set.clips[i] = clip;
                set.labels[i] = label;
                set.impactTimes[i] = impact;
            }
            if (r.BaseStream.Position != r.BaseStream.Length)
                throw new InvalidDataException("FK49 文件尾有未读取的数据");
        }
    }
}
