using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DarkWoods.Studio.Editor
{
    [ScriptedImporter(1, "dwknife06", 400)]
    public sealed class StudioKnifeImporter : ScriptedImporter
    {
        static T Orchid<T>(AssetImportContext ctx, string file) where T : Object
        {
            string path = "Assets/DarkWoods/Breakwater/Orchid/" + file;
            ctx.DependsOnArtifact(path);
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (!asset) throw new InvalidDataException("找不到刀具资源 " + path);
            return asset;
        }

        static Pose ReadPose(BinaryReader r)
        {
            var p = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            var q = new Quaternion(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            if (!(p.sqrMagnitude < 16 && Mathf.Abs(Quaternion.Dot(q,q) - 1) < .001f))
                throw new InvalidDataException("战斗刀关节变换无效");
            return new Pose(p, q);
        }

        public override void OnImportAsset(AssetImportContext ctx)
        {
            var source = StudioGun.Read<GameObject>(ctx, "KV2/Resources/StudioKV2.dwkv2").GetComponent<KV2Rig>();
            var suit = StudioGun.Read<StudioArm06>(ctx, "KV2/Resources/StudioArm06.dwarm06");
            using var file = File.OpenRead(ctx.assetPath);
            using var gzip = new GZipStream(file, CompressionMode.Decompress);
            using var r = new BinaryReader(gzip);
            if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "K061") throw new InvalidDataException("战斗刀动作格式不符");
            var grip = ReadPose(r);
            float scale = r.ReadSingle();
            int count = r.ReadInt32();
            if (count != source.nodes.Length - KV2Rig.FirstBone || !(scale > 0 && scale < 2))
                throw new InvalidDataException("战斗刀与 06 骨架不匹配");

            var root = StudioGun.Child("归零之刃 · 06");
            var rig = root.AddComponent<StudioKnifeRig>();
            rig.emitter = source.emitter;
            var bones = new Transform[count];
            var animated = new List<Transform>();
            var byName = new Dictionary<string, Transform>();
            var fixedGrip = new bool[count];
            for (int i = 0; i < count; i++)
            {
                string name = r.ReadString();
                if (name != source.nodes[KV2Rig.FirstBone + i].name)
                    throw new InvalidDataException("战斗刀骨序不符 " + name);
                var bone = bones[i] = StudioGun.Child(name, root.transform).transform;
                byName.Add(name, bone);
                fixedGrip[i] = name.EndsWith("_r", StringComparison.Ordinal) &&
                    (name.Split('_')[0] is "thumb" or "index" or "middle" or "ring" or "pinky");
                if (!fixedGrip[i]) animated.Add(bone);
            }
            rig.joints = animated.ToArray();
            int clips = r.ReadInt32();
            if (clips is < 1 or > 49) throw new InvalidDataException("战斗刀动作数量无效");
            rig.takes = new StudioKnifeRig.Take[clips];
            var ids = new HashSet<int>();
            for (int i = 0; i < clips; i++)
            {
                int id = r.ReadInt32(), frames = r.ReadInt32();
                if (id is < 1 or > 49 || !ids.Add(id) || frames is < 2 or > 4096)
                    throw new InvalidDataException("战斗刀动作编号或帧数无效");
                var keys = new Pose[frames * animated.Count];
                int index = 0;
                for (int frame = 0; frame < frames; frame++)
                    for (int b = 0; b < bones.Length; b++)
                    {
                        var pose = ReadPose(r);
                        if (i == 0 && frame == 0) bones[b].SetLocalPositionAndRotation(pose.position, pose.rotation);
                        if (!fixedGrip[b]) keys[index++] = pose;
                    }
                rig.takes[i] = new StudioKnifeRig.Take { id = (KnifeClip)id, frames = frames, keys = keys };
            }
            if (gzip.ReadByte() != -1) throw new InvalidDataException("战斗刀动作数据长度无效");
            foreach (KnifeClip id in Enum.GetValues(typeof(KnifeClip)))
                if (!ids.Contains((int)id)) throw new InvalidDataException("缺少战斗刀动作 " + id);

            var wrist = byName["hand_r"];
            for (int b = 0; b < bones.Length; b++)
                if (fixedGrip[b]) bones[b].SetParent(wrist, true);
            StudioGun.Arms(root.transform, bones, source);
            var armour = rig.armour = StudioGun.Child("06 左臂外骨骼与右手半指手套", root.transform)
                .AddComponent<SkinnedMeshRenderer>();
            armour.sharedMesh = suit.mesh;
            armour.bones = Array.ConvertAll(suit.boneNames, name => byName[name]);
            armour.rootBone = root.transform;
            armour.quality = SkinQuality.Bone4;
            armour.localBounds = root.GetComponentInChildren<SkinnedMeshRenderer>().localBounds;
            armour.updateWhenOffscreen = true;
            StudioGun.Finish(armour, suit.surface);

            var blade = StudioGun.Child("UTL", wrist);
            blade.transform.SetLocalPositionAndRotation(grip.position, grip.rotation);
            blade.transform.localScale = Vector3.one * scale;
            blade.AddComponent<MeshFilter>().sharedMesh = Orchid<Mesh>(ctx, "UTLDisplay.asset");
            // UTLFinish uses the weapon camera directly. UTLCharacterFinish would project the knife a second time.
            var finish = Orchid<Material>(ctx, "UTLFinish.mat");
            if (finish.IsKeywordEnabled("_UTL_VIEW")) throw new InvalidDataException("刀与手臂必须使用相同的投影");
            StudioGun.Finish(blade.AddComponent<MeshRenderer>(), finish);
            ctx.AddObjectToAsset("Knife06", root);
            ctx.SetMainObject(root);
        }
    }
}
