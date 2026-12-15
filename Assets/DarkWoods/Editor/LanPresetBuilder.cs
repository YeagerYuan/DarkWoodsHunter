using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkWoods.EditorTools
{
    // 将精修版「兰」（Lan_Game.fbx + Lan_Color.png）配置为 Unity Humanoid 角色，
    // 通过 Humanoid 动画重定向复用原 5 套预制动作（Walk / Run / RunUpstairs / Jump / Fire + Idle），
    // 并应用 URP Lit 双面写实材质生成 Resources/PlayerThirdPersonBody.prefab。
    [InitializeOnLoad]
    public static class LanPresetBuilder
    {
        const string RefinedDir = "Assets/Art/Characters/兰_Refined";
        const string RefinedFbxPath = RefinedDir + "/Lan_Game.fbx";
        const string RefinedTexPath = RefinedDir + "/Lan_Color.png";

        const string AnimSourceFbxPath = "Assets/Art/Characters/兰/tripo_convert_c2d1bfab-8ade-4666-b52b-c45df72e007a.fbx";

        const string ClipsOutDir = "Assets/DarkWoods/Game/Animations/LanPreset";
        const string ControllerPath = ClipsOutDir + "/ABP_LanPreset.controller";
        const string UpperMaskPath = ClipsOutDir + "/LanUpperBodyMask.mask";
        const string MatDir = "Assets/DarkWoods/Game/Materials/Toon";
        const string MatPath = MatDir + "/M_ToonLan.mat";
        const string ResourcesDir = "Assets/DarkWoods/Game/Resources";
        const string PrefabPath = ResourcesDir + "/PlayerThirdPersonBody.prefab";

        const string BuildVersionKey = "DarkWoods.LanPreset.Version";
        const int CurrentBuildVersion = 4;
        const float TargetHeight = 1.65f;

        static LanPresetBuilder()
        {
            EditorApplication.delayCall += () =>
            {
                if (Application.isPlaying || EditorApplication.isUpdating || EditorApplication.isCompiling) return;
                if (!File.Exists(RefinedFbxPath)) return;
                bool missing = !File.Exists(PrefabPath) || !File.Exists(ControllerPath) || !File.Exists(MatPath);
                bool outdated = EditorPrefs.GetInt(BuildVersionKey, 0) < CurrentBuildVersion;
                if (missing || outdated)
                {
                    BuildAll();
                    EditorPrefs.SetInt(BuildVersionKey, CurrentBuildVersion);
                }
            };
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace("\\", "/");
            string leaf = Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }

        [MenuItem("工具/角色资产/构建「兰」角色与预制动画")]
        public static string BuildAll()
        {
            if (!File.Exists(RefinedFbxPath))
            {
                string err = $"[LanPresetBuilder] 未找到精修版角色 FBX：{RefinedFbxPath}";
                Debug.LogError(err);
                return err;
            }
            if (!File.Exists(AnimSourceFbxPath))
            {
                string err = $"[LanPresetBuilder] 未找到动作源 FBX：{AnimSourceFbxPath}";
                Debug.LogError(err);
                return err;
            }

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            EnsureFolder(ClipsOutDir);
            EnsureFolder(MatDir);
            EnsureFolder(ResourcesDir);

            // 1. 构建 URP Lit 双面写实材质（使用 Lan_Color.png 4K 贴图，单层裙摆/披肩双面渲染）
            var mat = BuildRefinedMaterial();

            // 2. 配置精修版 Lan_Game.fbx 的 Humanoid Avatar（精确骨骼映射 + 数学 T-Pose 校正）
            ConfigureRefinedLanHumanoid(mat);

            // 3. 配置原动画源 FBX 为 Humanoid Avatar 并配置 5 条原地烘焙动画片段
            ConfigureAnimSourceHumanoid();

            var fbxRoot = AssetDatabase.LoadAssetAtPath<GameObject>(RefinedFbxPath);
            var avatar = AssetDatabase.LoadAllAssetsAtPath(RefinedFbxPath).OfType<Avatar>().FirstOrDefault(a => a && a.isValid && a.isHuman);
            var animClips = AssetDatabase.LoadAllAssetsAtPath(AnimSourceFbxPath)
                .OfType<AnimationClip>()
                .Where(c => c && !c.name.StartsWith("__preview__"))
                .ToList();

            if (!fbxRoot || !avatar)
            {
                string err = $"[LanPresetBuilder] 精修版「兰」Humanoid Avatar 构建失败：fbx={fbxRoot != null}, avatar={avatar != null}";
                Debug.LogError(err);
                return err;
            }

            AnimationClip FindClip(string keyword, string exclude = null)
            {
                return animClips.FirstOrDefault(c =>
                {
                    string n = c.name.ToLowerInvariant();
                    return n.Contains(keyword) && (string.IsNullOrEmpty(exclude) || !n.Contains(exclude));
                });
            }

            var rawWalk = FindClip("walk");
            var rawRun = FindClip("run", "upstairs");
            var rawUpstairs = FindClip("upstairs");
            var rawJump = FindClip("jump");
            var rawFire = FindClip("fire");

            // 4. 提取干净的 Humanoid Muscle 独立 .anim 资产，并用干净站姿肌肉曲线构建 Idle
            var clipWalk = CopyHumanoidClip(rawWalk, "Lan_Walk", loop: true);
            var clipRun = CopyHumanoidClip(rawRun, "Lan_Run", loop: true);
            var clipUpstairs = CopyHumanoidClip(rawUpstairs, "Lan_RunUpstairs", loop: true);
            var clipJump = CopyHumanoidClip(rawJump, "Lan_Jump", loop: false);
            var clipFire = CopyHumanoidClip(rawFire, "Lan_Fire", loop: false);
            var clipIdle = BuildCleanHumanoidIdle("Lan_Idle");

            // 5. 构建标准 Humanoid 上半身 AvatarMask（用于边跑边开火叠层）
            var upperMask = BuildHumanoidUpperBodyMask();

            // 6. 构建 AnimatorController
            var controller = BuildAnimatorController(clipIdle, clipWalk, clipRun, clipUpstairs, clipJump, clipFire, upperMask);

            // 7. 测量精确身高、接地偏移与朝向，生成 Resources/PlayerThirdPersonBody.prefab
            var probe = Object.Instantiate(fbxRoot);
            probe.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            probe.transform.localScale = Vector3.one;

            var lArm = FindChild(probe.transform, "UpperArm.L");
            var rArm = FindChild(probe.transform, "UpperArm.R");
            Quaternion facingFix = Quaternion.identity;
            if (lArm && rArm)
            {
                Vector3 rightVec = rArm.position - lArm.position;
                rightVec.y = 0f;
                if (rightVec.sqrMagnitude > 1e-5f)
                {
                    Vector3 curFwd = Vector3.Cross(rightVec.normalized, Vector3.up).normalized;
                    float yawDelta = Vector3.SignedAngle(curFwd, Vector3.forward, Vector3.up);
                    facingFix = Quaternion.Euler(0f, yawDelta, 0f);
                }
            }

            float scale = 1f, groundYOffset = 0f;
            var smrs = probe.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (smrs.Length > 0)
            {
                var b = smrs[0].bounds;
                for (int i = 1; i < smrs.Length; i++) b.Encapsulate(smrs[i].bounds);
                if (b.size.y > 0.05f)
                {
                    scale = TargetHeight / b.size.y;
                    groundYOffset = -b.min.y * scale;
                }
            }
            Object.DestroyImmediate(probe);

            BuildBodyPrefab(fbxRoot, avatar, controller, mat, facingFix, scale, groundYOffset);

            EditorPrefs.SetInt(BuildVersionKey, CurrentBuildVersion);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            string ok = $"[LanPresetBuilder] 新版精修「兰」替换完成（Humanoid 重定向 + URP Lit 双面材质）：Walk={clipWalk != null}, Run={clipRun != null}, Upstairs={clipUpstairs != null}, Jump={clipJump != null}, Fire={clipFire != null}, Idle={clipIdle != null}, Scale={scale:F3}, GroundY={groundYOffset:F3} -> {PrefabPath}";
            Debug.Log(ok);
            return ok;
        }

        static Material BuildRefinedMaterial()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
            if (!mat) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, MatPath); }
            else mat.shader = shader;

            // 配置 4K 贴图导入为 sRGB 高质量
            var texImp = AssetImporter.GetAtPath(RefinedTexPath) as TextureImporter;
            if (texImp)
            {
                texImp.sRGBTexture = true;
                texImp.maxTextureSize = 4096;
                texImp.SaveAndReimport();
            }
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(RefinedTexPath);
            if (tex)
            {
                mat.SetTexture("_BaseMap", tex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            }
            mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.04f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.26f);
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.black);
            // 双面渲染（单层裙摆与披肩从低视角不穿帮）
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", (float)CullMode.Off);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void ConfigureRefinedLanHumanoid(Material mat)
        {
            var imp = AssetImporter.GetAtPath(RefinedFbxPath) as ModelImporter;
            if (!imp) return;

            // 先确保读取到原始骨架变换以计算精确 T-Pose
            var srcGo = AssetDatabase.LoadAssetAtPath<GameObject>(RefinedFbxPath);
            var probe = srcGo ? Object.Instantiate(srcGo) : null;
            var skeletonList = new List<SkeletonBone>();

            if (probe)
            {
                probe.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                probe.transform.localScale = Vector3.one;

                // 计算自然垂臂到标准 T-Pose 的世界旋转修正量（手臂、前臂、手掌全部拉平指向左/右，避免扭转）
                void AlignChain(string upperName, string lowerName, string handName, Vector3 targetWorldDir)
                {
                    var u = FindChild(probe.transform, upperName);
                    var l = FindChild(probe.transform, lowerName);
                    var h = FindChild(probe.transform, handName);
                    if (u && l)
                    {
                        Vector3 d = (l.position - u.position).normalized;
                        u.rotation = Quaternion.FromToRotation(d, targetWorldDir) * u.rotation;
                    }
                    if (l && h)
                    {
                        Vector3 d = (h.position - l.position).normalized;
                        l.rotation = Quaternion.FromToRotation(d, targetWorldDir) * l.rotation;
                    }
                }
                AlignChain("UpperArm.L", "LowerArm.L", "Hand.L", Vector3.left);
                AlignChain("UpperArm.R", "LowerArm.R", "Hand.R", Vector3.right);

                void CollectSkel(Transform t)
                {
                    skeletonList.Add(new SkeletonBone
                    {
                        name = t.name,
                        position = t.localPosition,
                        rotation = t.localRotation,
                        scale = t.localScale
                    });
                    for (int i = 0; i < t.childCount; i++) CollectSkel(t.GetChild(i));
                }
                CollectSkel(probe.transform);
                Object.DestroyImmediate(probe);
            }

            var bonePairs = new (string human, string bone)[]
            {
                ("Hips", "Hips"), ("Spine", "Spine"), ("Chest", "Chest"), ("Neck", "Neck"), ("Head", "Head"),
                ("LeftShoulder", "Shoulder.L"), ("LeftUpperArm", "UpperArm.L"), ("LeftLowerArm", "LowerArm.L"), ("LeftHand", "Hand.L"),
                ("RightShoulder", "Shoulder.R"), ("RightUpperArm", "UpperArm.R"), ("RightLowerArm", "LowerArm.R"), ("RightHand", "Hand.R"),
                ("LeftUpperLeg", "Thigh.L"), ("LeftLowerLeg", "Shin.L"), ("LeftFoot", "Foot.L"), ("LeftToes", "Toes.L"),
                ("RightUpperLeg", "Thigh.R"), ("RightLowerLeg", "Shin.R"), ("RightFoot", "Foot.R"), ("RightToes", "Toes.R"),
                ("Left Thumb Proximal", "Thumb.01.L"), ("Left Thumb Intermediate", "Thumb.02.L"), ("Left Thumb Distal", "Thumb.03.L"),
                ("Left Index Proximal", "Index.01.L"), ("Left Index Intermediate", "Index.02.L"), ("Left Index Distal", "Index.03.L"),
                ("Left Middle Proximal", "Middle.01.L"), ("Left Middle Intermediate", "Middle.02.L"), ("Left Middle Distal", "Middle.03.L"),
                ("Left Ring Proximal", "Ring.01.L"), ("Left Ring Intermediate", "Ring.02.L"), ("Left Ring Distal", "Ring.03.L"),
                ("Left Little Proximal", "Little.01.L"), ("Left Little Intermediate", "Little.02.L"), ("Left Little Distal", "Little.03.L"),
                ("Right Thumb Proximal", "Thumb.01.R"), ("Right Thumb Intermediate", "Thumb.02.R"), ("Right Thumb Distal", "Thumb.03.R"),
                ("Right Index Proximal", "Index.01.R"), ("Right Index Intermediate", "Index.02.R"), ("Right Index Distal", "Index.03.R"),
                ("Right Middle Proximal", "Middle.01.R"), ("Right Middle Intermediate", "Middle.02.R"), ("Right Middle Distal", "Middle.03.R"),
                ("Right Ring Proximal", "Ring.01.R"), ("Right Ring Intermediate", "Ring.02.R"), ("Right Ring Distal", "Ring.03.R"),
                ("Right Little Proximal", "Little.01.R"), ("Right Little Intermediate", "Little.02.R"), ("Right Little Distal", "Little.03.R")
            };

            var hd = new HumanDescription
            {
                human = bonePairs.Select(p => new HumanBone { humanName = p.human, boneName = p.bone, limit = new HumanLimit { useDefaultValues = true } }).ToArray(),
                skeleton = skeletonList.ToArray(),
                upperArmTwist = 0.5f, lowerArmTwist = 0.5f, upperLegTwist = 0.5f, lowerLegTwist = 0.5f,
                armStretch = 0.05f, legStretch = 0.05f, feetSpacing = 0f, hasTranslationDoF = false
            };

            imp.animationType = ModelImporterAnimationType.Human;
            imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            imp.importBlendShapes = true;
            imp.importAnimation = false;
            imp.humanDescription = hd;
            imp.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Lan_Atlas"), mat);
            imp.SaveAndReimport();
        }

        static void ConfigureAnimSourceHumanoid()
        {
            var imp = AssetImporter.GetAtPath(AnimSourceFbxPath) as ModelImporter;
            if (!imp) return;

            var srcGo = AssetDatabase.LoadAssetAtPath<GameObject>(AnimSourceFbxPath);
            var probe = srcGo ? Object.Instantiate(srcGo) : null;
            var skeletonList = new List<SkeletonBone>();
            if (probe)
            {
                probe.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                probe.transform.localScale = Vector3.one;

                // 原 Tripo FBX 的绑定姿势处于奔跑帧且朝 -X，这里先把骨架摆正到标准 T-Pose，
                // 让 Unity Humanoid 准确解算四肢与脊柱肌肉角（彻底解决手举过头或腿抬偏问题）！
                var lu = FindChild(probe.transform, "L_Upperarm");
                var ru = FindChild(probe.transform, "R_Upperarm");
                Vector3 rightAxis = (lu && ru) ? Vector3.ProjectOnPlane(ru.position - lu.position, Vector3.up).normalized : Vector3.right;
                Vector3 leftAxis = -rightAxis;

                void AlignBone(string aName, string bName, Vector3 targetDir)
                {
                    var a = FindChild(probe.transform, aName);
                    var b = FindChild(probe.transform, bName);
                    if (!a || !b) return;
                    Vector3 d = (b.position - a.position).normalized;
                    if (d.sqrMagnitude > 1e-5f) a.rotation = Quaternion.FromToRotation(d, targetDir) * a.rotation;
                }
                AlignBone("Spine01", "Spine02", Vector3.up);
                AlignBone("Spine02", "NeckTwist01", Vector3.up);
                AlignBone("L_Upperarm", "L_Forearm", leftAxis);
                AlignBone("L_Forearm", "L_Hand", leftAxis);
                AlignBone("R_Upperarm", "R_Forearm", rightAxis);
                AlignBone("R_Forearm", "R_Hand", rightAxis);
                AlignBone("L_Thigh", "L_Calf", Vector3.down);
                AlignBone("L_Calf", "L_Foot", Vector3.down);
                AlignBone("R_Thigh", "R_Calf", Vector3.down);
                AlignBone("R_Calf", "R_Foot", Vector3.down);

                void CollectSkel(Transform t)
                {
                    skeletonList.Add(new SkeletonBone
                    {
                        name = t.name,
                        position = t.localPosition,
                        rotation = t.localRotation,
                        scale = t.localScale
                    });
                    for (int i = 0; i < t.childCount; i++) CollectSkel(t.GetChild(i));
                }
                CollectSkel(probe.transform);
                Object.DestroyImmediate(probe);
            }

            var bonePairs = new (string human, string bone)[]
            {
                ("Hips", "Hip"), ("Spine", "Spine01"), ("Chest", "Spine02"), ("Neck", "NeckTwist01"), ("Head", "Head"),
                ("LeftShoulder", "L_Clavicle"), ("LeftUpperArm", "L_Upperarm"), ("LeftLowerArm", "L_Forearm"), ("LeftHand", "L_Hand"),
                ("RightShoulder", "R_Clavicle"), ("RightUpperArm", "R_Upperarm"), ("RightLowerArm", "R_Forearm"), ("RightHand", "R_Hand"),
                ("LeftUpperLeg", "L_Thigh"), ("LeftLowerLeg", "L_Calf"), ("LeftFoot", "L_Foot"), ("LeftToes", "L_ToeBase"),
                ("RightUpperLeg", "R_Thigh"), ("RightLowerLeg", "R_Calf"), ("RightFoot", "R_Foot"), ("RightToes", "R_ToeBase")
            };

            var hd = new HumanDescription
            {
                human = bonePairs.Select(p => new HumanBone { humanName = p.human, boneName = p.bone, limit = new HumanLimit { useDefaultValues = true } }).ToArray(),
                skeleton = skeletonList.ToArray(),
                upperArmTwist = 0.5f, lowerArmTwist = 0.5f, upperLegTwist = 0.5f, lowerLegTwist = 0.5f,
                armStretch = 0.05f, legStretch = 0.05f, feetSpacing = 0f, hasTranslationDoF = false
            };

            imp.animationType = ModelImporterAnimationType.Human;
            imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            imp.importAnimation = true;
            imp.humanDescription = hd;

            // 开启 Humanoid 原地根动作锁定（防止跑步/上楼梯位移漂移）
            var defs = imp.defaultClipAnimations;
            for (int i = 0; i < defs.Length; i++)
            {
                string n = defs[i].name.ToLowerInvariant();
                bool loop = n.Contains("walk") || n.Contains("run") || n.Contains("upstairs");
                defs[i].loopTime = loop;
                defs[i].loopPose = loop;
                defs[i].lockRootRotation = true;
                defs[i].keepOriginalOrientation = true;
                defs[i].lockRootPositionXZ = true;
                defs[i].keepOriginalPositionXZ = false;
                defs[i].lockRootHeightY = !n.Contains("jump");
                defs[i].keepOriginalPositionY = true;
            }
            imp.clipAnimations = defs;
            imp.SaveAndReimport();
        }

        static AnimationClip CopyHumanoidClip(AnimationClip src, string outName, bool loop)
        {
            if (!src) return null;
            string outPath = $"{ClipsOutDir}/{outName}.anim";
            if (File.Exists(outPath)) AssetDatabase.DeleteAsset(outPath);

            var dst = new AnimationClip { name = outName, frameRate = src.frameRate > 1f ? src.frameRate : 30f };
            EditorUtility.CopySerialized(src, dst);
            dst.name = outName;
            var settings = AnimationUtility.GetAnimationClipSettings(dst);
            settings.loopTime = loop;
            settings.loopBlend = loop;
            settings.loopBlendPositionXZ = true;
            settings.keepOriginalPositionXZ = false;
            settings.loopBlendOrientation = true;
            settings.keepOriginalOrientation = true;
            settings.loopBlendPositionY = !outName.Contains("Jump");
            AnimationUtility.SetAnimationClipSettings(dst, settings);

            AssetDatabase.CreateAsset(dst, outPath);
            EditorUtility.SetDirty(dst);
            return dst;
        }

        // 用标准 Humanoid 肌肉角构建自然挺拔、双臂自然下垂的站立呼吸待机动画
        static AnimationClip BuildCleanHumanoidIdle(string outName)
        {
            string outPath = $"{ClipsOutDir}/{outName}.anim";
            if (File.Exists(outPath)) AssetDatabase.DeleteAsset(outPath);

            var dst = new AnimationClip { name = outName, frameRate = 30f };
            const float dur = 2.4f;

            void Const(string prop, float val) =>
                dst.SetCurve("", typeof(Animator), prop, new AnimationCurve(new Keyframe(0f, val), new Keyframe(dur, val)));
            void Breath(string prop, float a, float b) =>
                dst.SetCurve("", typeof(Animator), prop, new AnimationCurve(new Keyframe(0f, a), new Keyframe(dur * 0.5f, b), new Keyframe(dur, a)));

            // 骨盆保持在自然站立高度（不偏移）
            Const("RootT.x", 0f); Const("RootT.y", 0.90f); Const("RootT.z", 0f);
            Const("RootQ.x", 0f); Const("RootQ.y", 0f); Const("RootQ.z", 0f); Const("RootQ.w", 1f);

            // 脊柱与胸腔轻柔呼吸
            Const("Spine Front-Back", 0.02f);
            Breath("Chest Front-Back", 0.02f, 0.07f);
            Const("Neck Nod Down-Up", 0.02f);
            Const("Head Nod Down-Up", 0.0f);

            // 双肩与双臂自然垂放于体侧（-0.78 约垂下 72°）
            Const("Left Shoulder Down-Up", -0.08f);
            Const("Right Shoulder Down-Up", -0.08f);
            Breath("Left Arm Down-Up", -0.78f, -0.74f);
            Breath("Right Arm Down-Up", -0.78f, -0.74f);
            Const("Left Arm Front-Back", 0.06f);
            Const("Right Arm Front-Back", 0.06f);
            Const("Left Arm Twist In-Out", -0.05f);
            Const("Right Arm Twist In-Out", -0.05f);
            Const("Left Forearm Stretch", 0.84f);
            Const("Right Forearm Stretch", 0.84f);
            Const("Left Hand Down-Up", 0.0f);
            Const("Right Hand Down-Up", 0.0f);

            // 双腿自然直立着地
            Const("Left Upper Leg Front-Back", 0.0f);
            Const("Right Upper Leg Front-Back", 0.0f);
            Const("Left Upper Leg In-Out", 0.04f);
            Const("Right Upper Leg In-Out", 0.04f);
            Const("Left Lower Leg Stretch", 0.98f);
            Const("Right Lower Leg Stretch", 0.98f);
            Const("Left Foot Up-Down", 0.0f);
            Const("Right Foot Up-Down", 0.0f);

            var settings = AnimationUtility.GetAnimationClipSettings(dst);
            settings.loopTime = true;
            settings.loopBlend = true;
            settings.loopBlendPositionXZ = true;
            settings.loopBlendOrientation = true;
            settings.loopBlendPositionY = true;
            settings.startTime = 0f;
            settings.stopTime = dur;
            AnimationUtility.SetAnimationClipSettings(dst, settings);

            AssetDatabase.CreateAsset(dst, outPath);
            EditorUtility.SetDirty(dst);
            return dst;
        }

        static AvatarMask BuildHumanoidUpperBodyMask()
        {
            if (File.Exists(UpperMaskPath)) AssetDatabase.DeleteAsset(UpperMaskPath);
            var mask = new AvatarMask();
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Root, false);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftLeg, false);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightLeg, false);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftFootIK, false);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightFootIK, false);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Body, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Head, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftArm, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightArm, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftFingers, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightFingers, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftHandIK, true);
            mask.SetHumanoidBodyPartActive(AvatarMaskBodyPart.RightHandIK, true);
            AssetDatabase.CreateAsset(mask, UpperMaskPath);
            EditorUtility.SetDirty(mask);
            return mask;
        }

        static AnimatorController BuildAnimatorController(
            AnimationClip idle, AnimationClip walk, AnimationClip run,
            AnimationClip upstairs, AnimationClip jump, AnimationClip fire, AvatarMask upperMask)
        {
            if (File.Exists(ControllerPath)) AssetDatabase.DeleteAsset(ControllerPath);
            var controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);

            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Sprinting", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Upstairs", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Grounded", AnimatorControllerParameterType.Bool);
            controller.AddParameter("MoveScale", AnimatorControllerParameterType.Float);
            controller.AddParameter("Jump", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Fire", AnimatorControllerParameterType.Trigger);

            var ps = controller.parameters;
            for (int i = 0; i < ps.Length; i++)
            {
                if (ps[i].name == "Grounded") ps[i].defaultBool = true;
                if (ps[i].name == "MoveScale") ps[i].defaultFloat = 1f;
            }
            controller.parameters = ps;

            var sm = controller.layers[0].stateMachine;
            var stIdle = sm.AddState("Idle", new Vector3(240, 20, 0)); stIdle.motion = idle; sm.defaultState = stIdle;
            var stWalk = sm.AddState("Walk", new Vector3(240, 140, 0)); stWalk.motion = walk; stWalk.speedParameterActive = true; stWalk.speedParameter = "MoveScale";
            var stRun = sm.AddState("Run", new Vector3(500, 140, 0)); stRun.motion = run;
            var stUpstairs = sm.AddState("RunUpstairs", new Vector3(500, 20, 0)); stUpstairs.motion = upstairs ? upstairs : run;
            var stJump = sm.AddState("Jump", new Vector3(360, -100, 0)); stJump.motion = jump; stJump.speed = 1.25f;

            AnimatorStateTransition Wire(AnimatorState from, AnimatorState to, float duration, bool hasExitTime = false, float exitTime = 0.85f)
            {
                var tr = from.AddTransition(to);
                tr.duration = duration; tr.hasExitTime = hasExitTime; tr.exitTime = exitTime; tr.hasFixedDuration = true;
                return tr;
            }

            var tIdleWalk = Wire(stIdle, stWalk, 0.12f); tIdleWalk.AddCondition(AnimatorConditionMode.Greater, 0.15f, "Speed"); tIdleWalk.AddCondition(AnimatorConditionMode.IfNot, 0, "Sprinting"); tIdleWalk.AddCondition(AnimatorConditionMode.IfNot, 0, "Upstairs");
            var tIdleRun = Wire(stIdle, stRun, 0.10f); tIdleRun.AddCondition(AnimatorConditionMode.Greater, 0.15f, "Speed"); tIdleRun.AddCondition(AnimatorConditionMode.If, 0, "Sprinting"); tIdleRun.AddCondition(AnimatorConditionMode.IfNot, 0, "Upstairs");
            var tIdleUp = Wire(stIdle, stUpstairs, 0.10f); tIdleUp.AddCondition(AnimatorConditionMode.Greater, 0.15f, "Speed"); tIdleUp.AddCondition(AnimatorConditionMode.If, 0, "Upstairs");
            var tWalkIdle = Wire(stWalk, stIdle, 0.14f); tWalkIdle.AddCondition(AnimatorConditionMode.Less, 0.12f, "Speed");
            var tWalkRun = Wire(stWalk, stRun, 0.12f); tWalkRun.AddCondition(AnimatorConditionMode.If, 0, "Sprinting"); tWalkRun.AddCondition(AnimatorConditionMode.IfNot, 0, "Upstairs");
            var tWalkUp = Wire(stWalk, stUpstairs, 0.10f); tWalkUp.AddCondition(AnimatorConditionMode.If, 0, "Upstairs");
            var tRunIdle = Wire(stRun, stIdle, 0.16f); tRunIdle.AddCondition(AnimatorConditionMode.Less, 0.12f, "Speed");
            var tRunWalk = Wire(stRun, stWalk, 0.14f); tRunWalk.AddCondition(AnimatorConditionMode.IfNot, 0, "Sprinting"); tRunWalk.AddCondition(AnimatorConditionMode.Greater, 0.12f, "Speed"); tRunWalk.AddCondition(AnimatorConditionMode.IfNot, 0, "Upstairs");
            var tRunUp = Wire(stRun, stUpstairs, 0.10f); tRunUp.AddCondition(AnimatorConditionMode.If, 0, "Upstairs");
            var tUpIdle = Wire(stUpstairs, stIdle, 0.14f); tUpIdle.AddCondition(AnimatorConditionMode.Less, 0.12f, "Speed");
            var tUpRun = Wire(stUpstairs, stRun, 0.12f); tUpRun.AddCondition(AnimatorConditionMode.IfNot, 0, "Upstairs"); tUpRun.AddCondition(AnimatorConditionMode.If, 0, "Sprinting");
            var tUpWalk = Wire(stUpstairs, stWalk, 0.12f); tUpWalk.AddCondition(AnimatorConditionMode.IfNot, 0, "Upstairs"); tUpWalk.AddCondition(AnimatorConditionMode.IfNot, 0, "Sprinting"); tUpWalk.AddCondition(AnimatorConditionMode.Greater, 0.12f, "Speed");

            var tAnyJump = sm.AddAnyStateTransition(stJump);
            tAnyJump.duration = 0.06f; tAnyJump.hasExitTime = false; tAnyJump.hasFixedDuration = true; tAnyJump.canTransitionToSelf = true;
            tAnyJump.AddCondition(AnimatorConditionMode.If, 0, "Jump");

            var tJumpRun = Wire(stJump, stRun, 0.12f, true, 0.45f); tJumpRun.AddCondition(AnimatorConditionMode.If, 0, "Grounded"); tJumpRun.AddCondition(AnimatorConditionMode.If, 0, "Sprinting"); tJumpRun.AddCondition(AnimatorConditionMode.Greater, 0.15f, "Speed");
            var tJumpWalk = Wire(stJump, stWalk, 0.12f, true, 0.45f); tJumpWalk.AddCondition(AnimatorConditionMode.If, 0, "Grounded"); tJumpWalk.AddCondition(AnimatorConditionMode.IfNot, 0, "Sprinting"); tJumpWalk.AddCondition(AnimatorConditionMode.Greater, 0.15f, "Speed");
            var tJumpIdle = Wire(stJump, stIdle, 0.14f, true, 0.55f); tJumpIdle.AddCondition(AnimatorConditionMode.If, 0, "Grounded"); tJumpIdle.AddCondition(AnimatorConditionMode.Less, 0.15f, "Speed");
            Wire(stJump, stIdle, 0.14f, true, 0.95f);

            if (fire)
            {
                var upperSm = new AnimatorStateMachine { name = "UpperBodyFire" };
                AssetDatabase.AddObjectToAsset(upperSm, controller);
                controller.AddLayer(new AnimatorControllerLayer
                {
                    name = "UpperBodyFire",
                    stateMachine = upperSm,
                    avatarMask = upperMask,
                    blendingMode = AnimatorLayerBlendingMode.Override,
                    defaultWeight = 1f
                });
                var stEmpty = upperSm.AddState("Empty", new Vector3(240, 40, 0)); upperSm.defaultState = stEmpty;
                var stFire = upperSm.AddState("Fire", new Vector3(240, 160, 0)); stFire.motion = fire; stFire.speed = 1.6f;
                var tAnyFire = upperSm.AddAnyStateTransition(stFire);
                tAnyFire.duration = 0.05f; tAnyFire.hasExitTime = false; tAnyFire.hasFixedDuration = true; tAnyFire.canTransitionToSelf = true;
                tAnyFire.AddCondition(AnimatorConditionMode.If, 0, "Fire");
                var tFireDone = stFire.AddTransition(stEmpty);
                tFireDone.duration = 0.16f; tFireDone.hasExitTime = true; tFireDone.exitTime = 0.85f; tFireDone.hasFixedDuration = true;
            }

            EditorUtility.SetDirty(controller);
            return controller;
        }

        static void BuildBodyPrefab(GameObject fbxRoot, Avatar avatar, AnimatorController controller, Material mat, Quaternion facingFix, float scale, float groundYOffset)
        {
            var outer = new GameObject("PlayerThirdPersonBody");
            var model = Object.Instantiate(fbxRoot, outer.transform);
            model.name = "LanModel";
            model.transform.localPosition = new Vector3(0f, groundYOffset, 0f);
            model.transform.localRotation = facingFix;
            model.transform.localScale = Vector3.one * scale;

            foreach (var col in model.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(col);
            foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                smr.sharedMaterial = mat;
                smr.updateWhenOffscreen = true;
                smr.shadowCastingMode = ShadowCastingMode.On;
                smr.receiveShadows = true;
            }

            var animator = model.GetComponent<Animator>();
            if (!animator) animator = model.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.avatar = avatar;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            model.AddComponent<LanExpressionDriver>();

            PrefabUtility.SaveAsPrefabAsset(outer, PrefabPath);
            Object.DestroyImmediate(outer);
        }

        static Transform FindChild(Transform root, string targetName)
        {
            if (!root) return null;
            if (root.name == targetName) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var found = FindChild(root.GetChild(i), targetName);
                if (found) return found;
            }
            return null;
        }
    }
}
