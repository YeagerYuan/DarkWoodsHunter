using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace DarkWoods.EditorTools
{
    [InitializeOnLoad]
    public static class LanPresetBuilder
    {
        const string CharDir = "Assets/Art/Characters/兰";
        const string SourceFbxPath = CharDir + "/tripo_convert_c2d1bfab-8ade-4666-b52b-c45df72e007a.fbx";
        const string TexturePath = CharDir + "/tripo_convert_c2d1bfab-8ade-4666-b52b-c45df72e007a.fbm/tripo_rgb_e75ecd84-b5b0-488f-854c-a9b6bbe26bd4.jpg";
        const string ClipsOutDir = "Assets/DarkWoods/Game/Animations/LanPreset";
        const string ControllerPath = ClipsOutDir + "/ABP_LanPreset.controller";
        const string UpperMaskPath = ClipsOutDir + "/LanUpperBodyMask.mask";
        const string ToonMatDir = "Assets/DarkWoods/Game/Materials/Toon";
        const string ToonMatPath = ToonMatDir + "/M_ToonLan.mat";
        const string ResourcesDir = "Assets/DarkWoods/Game/Resources";
        const string PrefabPath = ResourcesDir + "/PlayerThirdPersonBody.prefab";

        const string BuildVersionKey = "DarkWoods.LanPreset.Version";
        const int CurrentBuildVersion = 2;
        const float TargetHeight = 1.68f;

        static LanPresetBuilder()
        {
            EditorApplication.delayCall += () =>
            {
                if (Application.isPlaying || EditorApplication.isUpdating || EditorApplication.isCompiling) return;
                if (!File.Exists(SourceFbxPath)) return;
                bool missing = !File.Exists(PrefabPath) || !File.Exists(ControllerPath) || !File.Exists(ToonMatPath);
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
        public static void BuildAll()
        {
            if (!File.Exists(SourceFbxPath))
            {
                Debug.LogError($"[LanPresetBuilder] 未找到角色 FBX：{SourceFbxPath}");
                return;
            }

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            EnsureFolder(ClipsOutDir);
            EnsureFolder(ToonMatDir);
            EnsureFolder(ResourcesDir);

            // 1. Build cel-shaded character material using the .fbm RGB texture
            var toonMat = BuildToonMaterial();

            // 2. Configure the user's FBX cleanly as Generic with its own Avatar (leave original mesh/rig untouched)
            var importer = AssetImporter.GetAtPath(SourceFbxPath) as ModelImporter;
            if (!importer)
            {
                Debug.LogError($"[LanPresetBuilder] 无法读取导入器：{SourceFbxPath}");
                return;
            }

            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = true;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "tripo_mat_c2d1bfab"), toonMat);
            importer.SaveAndReimport();

            var fbxRoot = AssetDatabase.LoadAssetAtPath<GameObject>(SourceFbxPath);
            var avatar = AssetDatabase.LoadAllAssetsAtPath(SourceFbxPath).OfType<Avatar>().FirstOrDefault(a => a && a.isValid);
            var embeddedClips = AssetDatabase.LoadAllAssetsAtPath(SourceFbxPath)
                .OfType<AnimationClip>()
                .Where(c => c && !c.name.StartsWith("__preview__"))
                .ToList();

            if (!fbxRoot || !avatar || embeddedClips.Count == 0)
            {
                Debug.LogError($"[LanPresetBuilder] 角色或动画加载失败：fbx={fbxRoot != null}, avatar={avatar != null}, clips={embeddedClips.Count}");
                return;
            }

            // Instantiate temporarily to measure exact bind-pose Hip localPosition, facing axis, and height
            var probe = Object.Instantiate(fbxRoot);
            probe.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            probe.transform.localScale = Vector3.one;

            var hipBone = FindChild(probe.transform, "Hip");
            var lUpper = FindChild(probe.transform, "L_Upperarm");
            var rUpper = FindChild(probe.transform, "R_Upperarm");
            Vector3 hipRestLocal = hipBone ? hipBone.localPosition : Vector3.zero;
            int hipUpAxis = FindVerticalLocalAxis(hipBone);

            // Measure auto-facing rotation so character always faces Unity +Z
            Quaternion facingFix = Quaternion.identity;
            if (lUpper && rUpper)
            {
                Vector3 rightVec = rUpper.position - lUpper.position;
                rightVec.y = 0f;
                if (rightVec.sqrMagnitude > 1e-5f)
                {
                    Vector3 curFwd = Vector3.Cross(rightVec.normalized, Vector3.up).normalized;
                    float yawDelta = Vector3.SignedAngle(curFwd, Vector3.forward, Vector3.up);
                    facingFix = Quaternion.Euler(0f, yawDelta, 0f);
                }
            }

            // Measure exact height and ground offset
            float scale = TargetHeight;
            float groundYOffset = 0f;
            var smrProbe = probe.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (smrProbe)
            {
                var b = smrProbe.bounds;
                if (b.size.y > 0.05f)
                {
                    scale = TargetHeight / b.size.y;
                    groundYOffset = -b.min.y * scale;
                }
            }

            // Collect transform paths for UpperBody AvatarMask (Spine01/Spine02/Neck/Head/Both Arms)
            var upperMask = BuildUpperBodyMask(probe.transform);

            Object.DestroyImmediate(probe);

            // 3. Find each of the 5 embedded preset clips by name keyword and extract in-place normalized .anim copies
            AnimationClip FindRaw(string keyword, string exclude = null)
            {
                return embeddedClips.FirstOrDefault(c =>
                {
                    string n = c.name.ToLowerInvariant();
                    return n.Contains(keyword) && (string.IsNullOrEmpty(exclude) || !n.Contains(exclude));
                });
            }

            var rawWalk = FindRaw("walk");
            var rawRun = FindRaw("run", "upstairs");
            var rawUpstairs = FindRaw("upstairs");
            var rawJump = FindRaw("jump");
            var rawFire = FindRaw("fire");

            var clipWalk = SaveNormalizedClip(rawWalk, "Lan_Walk", loop: true, hipRestLocal, hipUpAxis, stripHorizontalDrift: true, stripVerticalDrift: false);
            var clipRun = SaveNormalizedClip(rawRun, "Lan_Run", loop: true, hipRestLocal, hipUpAxis, stripHorizontalDrift: true, stripVerticalDrift: false);
            var clipUpstairs = SaveNormalizedClip(rawUpstairs, "Lan_RunUpstairs", loop: true, hipRestLocal, hipUpAxis, stripHorizontalDrift: true, stripVerticalDrift: true);
            var clipJump = SaveNormalizedClip(rawJump, "Lan_Jump", loop: false, hipRestLocal, hipUpAxis, stripHorizontalDrift: true, stripVerticalDrift: false);
            var clipFire = SaveNormalizedClip(rawFire, "Lan_Fire", loop: false, hipRestLocal, hipUpAxis, stripHorizontalDrift: true, stripVerticalDrift: false);

            // Synthesize a clean standing Idle pose from the grounded relaxed stance inside Jump (t ~ 45%) or Walk
            var idleSource = clipJump ? clipJump : clipWalk;
            var clipIdle = BuildIdleFromPose(idleSource, "Lan_Idle", sampleNormalizedTime: clipJump ? 0.46f : 0.0f);

            // 4. Build AnimatorController matching player controls (WASD / Shift / Stairs / Jump / Fire)
            var controller = BuildAnimatorController(clipIdle, clipWalk, clipRun, clipUpstairs, clipJump, clipFire, upperMask);

            // 5. Build runtime Prefab with clean +Z facing, 1.68m height, feet on y=0, Toon material, and Animator
            BuildBodyPrefab(fbxRoot, avatar, controller, toonMat, facingFix, scale, groundYOffset);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[LanPresetBuilder] 「兰」角色与预制动画构建完成：Walk={clipWalk != null}, Run={clipRun != null}, Upstairs={clipUpstairs != null}, Jump={clipJump != null}, Fire={clipFire != null}, Idle={clipIdle != null} -> {PrefabPath}");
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

        static int FindVerticalLocalAxis(Transform bone)
        {
            if (!bone || !bone.parent) return 1;
            var p = bone.parent;
            float dx = Mathf.Abs(Vector3.Dot(p.TransformDirection(Vector3.right).normalized, Vector3.up));
            float dy = Mathf.Abs(Vector3.Dot(p.TransformDirection(Vector3.up).normalized, Vector3.up));
            float dz = Mathf.Abs(Vector3.Dot(p.TransformDirection(Vector3.forward).normalized, Vector3.up));
            if (dx >= dy && dx >= dz) return 0;
            if (dz >= dy && dz >= dx) return 2;
            return 1;
        }

        static Material BuildToonMaterial()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(ToonMatPath);
            if (!mat)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, ToonMatPath);
            }
            else
            {
                mat.shader = shader;
            }

            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
            if (!tex)
            {
                foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { CharDir }))
                {
                    tex = AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDatabase.GUIDToAssetPath(guid));
                    if (tex) break;
                }
            }
            if (tex)
            {
                mat.SetTexture("_BaseMap", tex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            }
            else
            {
                Debug.LogWarning($"[LanPresetBuilder] 未在 {CharDir} 下找到角色贴图。");
            }

            mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.05f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.30f);
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.black);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static AvatarMask BuildUpperBodyMask(Transform root)
        {
            var allPaths = new List<string>();
            void Collect(Transform t, string prefix)
            {
                string path = string.IsNullOrEmpty(prefix) ? t.name : prefix + "/" + t.name;
                allPaths.Add(path);
                for (int i = 0; i < t.childCount; i++) Collect(t.GetChild(i), path);
            }
            for (int i = 0; i < root.childCount; i++) Collect(root.GetChild(i), "");

            if (File.Exists(UpperMaskPath)) AssetDatabase.DeleteAsset(UpperMaskPath);
            var mask = new AvatarMask { transformCount = allPaths.Count };
            for (int i = 0; i < allPaths.Count; i++)
            {
                string p = allPaths[i];
                mask.SetTransformPath(i, p);
                // Enable upper body (Spine01 and everything under it: Spine02, Neck, Head, Both Arms)
                bool isUpper = p.Contains("/Spine01") || p.EndsWith("Spine01");
                mask.SetTransformActive(i, isUpper);
            }

            AssetDatabase.CreateAsset(mask, UpperMaskPath);
            EditorUtility.SetDirty(mask);
            return mask;
        }

        static AnimationClip SaveNormalizedClip(
            AnimationClip src,
            string outName,
            bool loop,
            Vector3 hipRestLocal,
            int hipUpAxis,
            bool stripHorizontalDrift,
            bool stripVerticalDrift)
        {
            if (!src) return null;
            string outPath = $"{ClipsOutDir}/{outName}.anim";
            if (File.Exists(outPath)) AssetDatabase.DeleteAsset(outPath);

            var dst = new AnimationClip
            {
                name = outName,
                frameRate = src.frameRate > 1f ? src.frameRate : 30f
            };

            float len = Mathf.Max(0.01f, src.length);
            var bindings = AnimationUtility.GetCurveBindings(src);
            foreach (var b in bindings)
            {
                var curve = AnimationUtility.GetEditorCurve(src, b);
                if (curve == null) continue;

                bool isHipPos = (b.path == "Hip" || b.path.EndsWith("/Hip")) && b.propertyName.StartsWith("m_LocalPosition.");
                if (isHipPos && curve.length >= 2)
                {
                    int axis = b.propertyName.EndsWith(".x") ? 0 : b.propertyName.EndsWith(".y") ? 1 : 2;
                    float restVal = axis == 0 ? hipRestLocal.x : axis == 1 ? hipRestLocal.y : hipRestLocal.z;
                    bool isUp = axis == hipUpAxis;

                    if ((!isUp && stripHorizontalDrift) || (isUp && stripVerticalDrift))
                    {
                        var keys = curve.keys;
                        float t0 = keys[0].time;
                        float t1 = keys[keys.Length - 1].time;
                        float span = Mathf.Max(1e-4f, t1 - t0);
                        float v0 = keys[0].value;
                        float v1 = keys[keys.Length - 1].value;
                        float swayScale = isUp ? 1.0f : 0.25f;

                        var newKeys = new Keyframe[keys.Length];
                        for (int i = 0; i < keys.Length; i++)
                        {
                            float u = (keys[i].time - t0) / span;
                            float linear = Mathf.Lerp(v0, v1, u);
                            float residual = (keys[i].value - linear) * swayScale;
                            newKeys[i] = new Keyframe(keys[i].time, restVal + residual);
                        }
                        curve = new AnimationCurve(newKeys);
                        for (int i = 0; i < curve.length; i++)
                        {
                            AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.Auto);
                            AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.Auto);
                        }
                    }
                }

                dst.SetCurve(b.path, b.type, b.propertyName, curve);
            }

            var settings = AnimationUtility.GetAnimationClipSettings(dst);
            settings.loopTime = loop;
            settings.loopBlend = loop;
            settings.startTime = 0f;
            settings.stopTime = len;
            AnimationUtility.SetAnimationClipSettings(dst, settings);

            AssetDatabase.CreateAsset(dst, outPath);
            EditorUtility.SetDirty(dst);
            return dst;
        }

        static AnimationClip BuildIdleFromPose(AnimationClip sourceClip, string outName, float sampleNormalizedTime)
        {
            if (!sourceClip) return null;
            string outPath = $"{ClipsOutDir}/{outName}.anim";
            if (File.Exists(outPath)) AssetDatabase.DeleteAsset(outPath);

            var dst = new AnimationClip { name = outName, frameRate = 30f };
            float sampleT = Mathf.Clamp(sourceClip.length * sampleNormalizedTime, 0f, sourceClip.length);
            const float idleDuration = 1.8f;

            foreach (var b in AnimationUtility.GetCurveBindings(sourceClip))
            {
                var srcCurve = AnimationUtility.GetEditorCurve(sourceClip, b);
                if (srcCurve == null) continue;
                float v = srcCurve.Evaluate(sampleT);

                // Add ultra-subtle breathing motion on Spine02 rotation so Idle feels alive
                bool breathCurve = (b.path.EndsWith("/Spine02") || b.path == "Spine02") && b.propertyName == "m_LocalRotation.z";
                AnimationCurve c;
                if (breathCurve)
                {
                    c = new AnimationCurve(
                        new Keyframe(0f, v),
                        new Keyframe(idleDuration * 0.5f, v + 0.012f),
                        new Keyframe(idleDuration, v));
                }
                else
                {
                    c = new AnimationCurve(new Keyframe(0f, v), new Keyframe(idleDuration, v));
                }
                dst.SetCurve(b.path, b.type, b.propertyName, c);
            }

            var settings = AnimationUtility.GetAnimationClipSettings(dst);
            settings.loopTime = true;
            settings.loopBlend = true;
            settings.startTime = 0f;
            settings.stopTime = idleDuration;
            AnimationUtility.SetAnimationClipSettings(dst, settings);

            AssetDatabase.CreateAsset(dst, outPath);
            EditorUtility.SetDirty(dst);
            return dst;
        }

        static AnimatorController BuildAnimatorController(
            AnimationClip idle,
            AnimationClip walk,
            AnimationClip run,
            AnimationClip upstairs,
            AnimationClip jump,
            AnimationClip fire,
            AvatarMask upperMask)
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

            // --- Base Layer: Idle / Walk / Run / RunUpstairs / Jump ---
            var sm = controller.layers[0].stateMachine;
            var stIdle = sm.AddState("Idle", new Vector3(240, 20, 0));
            stIdle.motion = idle;
            sm.defaultState = stIdle;

            var stWalk = sm.AddState("Walk", new Vector3(240, 140, 0));
            stWalk.motion = walk;
            stWalk.speedParameterActive = true;
            stWalk.speedParameter = "MoveScale";

            var stRun = sm.AddState("Run", new Vector3(500, 140, 0));
            stRun.motion = run;

            var stUpstairs = sm.AddState("RunUpstairs", new Vector3(500, 20, 0));
            stUpstairs.motion = upstairs ? upstairs : run;

            var stJump = sm.AddState("Jump", new Vector3(360, -100, 0));
            stJump.motion = jump;
            stJump.speed = 1.25f;

            AnimatorStateTransition Wire(AnimatorState from, AnimatorState to, float duration, bool hasExitTime = false, float exitTime = 0.85f)
            {
                var tr = from.AddTransition(to);
                tr.duration = duration;
                tr.hasExitTime = hasExitTime;
                tr.exitTime = exitTime;
                tr.hasFixedDuration = true;
                return tr;
            }

            // Idle <-> Walk
            var tIdleWalk = Wire(stIdle, stWalk, 0.12f);
            tIdleWalk.AddCondition(AnimatorConditionMode.Greater, 0.15f, "Speed");
            tIdleWalk.AddCondition(AnimatorConditionMode.IfNot, 0, "Sprinting");
            tIdleWalk.AddCondition(AnimatorConditionMode.IfNot, 0, "Upstairs");

            var tIdleRun = Wire(stIdle, stRun, 0.10f);
            tIdleRun.AddCondition(AnimatorConditionMode.Greater, 0.15f, "Speed");
            tIdleRun.AddCondition(AnimatorConditionMode.If, 0, "Sprinting");
            tIdleRun.AddCondition(AnimatorConditionMode.IfNot, 0, "Upstairs");

            var tIdleUp = Wire(stIdle, stUpstairs, 0.10f);
            tIdleUp.AddCondition(AnimatorConditionMode.Greater, 0.15f, "Speed");
            tIdleUp.AddCondition(AnimatorConditionMode.If, 0, "Upstairs");

            var tWalkIdle = Wire(stWalk, stIdle, 0.14f);
            tWalkIdle.AddCondition(AnimatorConditionMode.Less, 0.12f, "Speed");

            var tWalkRun = Wire(stWalk, stRun, 0.12f);
            tWalkRun.AddCondition(AnimatorConditionMode.If, 0, "Sprinting");
            tWalkRun.AddCondition(AnimatorConditionMode.IfNot, 0, "Upstairs");

            var tWalkUp = Wire(stWalk, stUpstairs, 0.10f);
            tWalkUp.AddCondition(AnimatorConditionMode.If, 0, "Upstairs");

            var tRunIdle = Wire(stRun, stIdle, 0.16f);
            tRunIdle.AddCondition(AnimatorConditionMode.Less, 0.12f, "Speed");

            var tRunWalk = Wire(stRun, stWalk, 0.14f);
            tRunWalk.AddCondition(AnimatorConditionMode.IfNot, 0, "Sprinting");
            tRunWalk.AddCondition(AnimatorConditionMode.Greater, 0.12f, "Speed");
            tRunWalk.AddCondition(AnimatorConditionMode.IfNot, 0, "Upstairs");

            var tRunUp = Wire(stRun, stUpstairs, 0.10f);
            tRunUp.AddCondition(AnimatorConditionMode.If, 0, "Upstairs");

            var tUpIdle = Wire(stUpstairs, stIdle, 0.14f);
            tUpIdle.AddCondition(AnimatorConditionMode.Less, 0.12f, "Speed");

            var tUpRun = Wire(stUpstairs, stRun, 0.12f);
            tUpRun.AddCondition(AnimatorConditionMode.IfNot, 0, "Upstairs");
            tUpRun.AddCondition(AnimatorConditionMode.If, 0, "Sprinting");

            var tUpWalk = Wire(stUpstairs, stWalk, 0.12f);
            tUpWalk.AddCondition(AnimatorConditionMode.IfNot, 0, "Upstairs");
            tUpWalk.AddCondition(AnimatorConditionMode.IfNot, 0, "Sprinting");
            tUpWalk.AddCondition(AnimatorConditionMode.Greater, 0.12f, "Speed");

            // AnyState -> Jump
            var tAnyJump = sm.AddAnyStateTransition(stJump);
            tAnyJump.duration = 0.06f;
            tAnyJump.hasExitTime = false;
            tAnyJump.hasFixedDuration = true;
            tAnyJump.canTransitionToSelf = true;
            tAnyJump.AddCondition(AnimatorConditionMode.If, 0, "Jump");

            // Jump exits back to locomotion once landed or finished
            var tJumpRun = Wire(stJump, stRun, 0.12f, hasExitTime: true, exitTime: 0.45f);
            tJumpRun.AddCondition(AnimatorConditionMode.If, 0, "Grounded");
            tJumpRun.AddCondition(AnimatorConditionMode.If, 0, "Sprinting");
            tJumpRun.AddCondition(AnimatorConditionMode.Greater, 0.15f, "Speed");

            var tJumpWalk = Wire(stJump, stWalk, 0.12f, hasExitTime: true, exitTime: 0.45f);
            tJumpWalk.AddCondition(AnimatorConditionMode.If, 0, "Grounded");
            tJumpWalk.AddCondition(AnimatorConditionMode.IfNot, 0, "Sprinting");
            tJumpWalk.AddCondition(AnimatorConditionMode.Greater, 0.15f, "Speed");

            var tJumpIdle = Wire(stJump, stIdle, 0.14f, hasExitTime: true, exitTime: 0.55f);
            tJumpIdle.AddCondition(AnimatorConditionMode.If, 0, "Grounded");
            tJumpIdle.AddCondition(AnimatorConditionMode.Less, 0.15f, "Speed");

            Wire(stJump, stIdle, 0.14f, hasExitTime: true, exitTime: 0.95f);

            // --- UpperBody Layer: Fire (blends seamlessly on top of Idle/Walk/Run/Jump!) ---
            if (fire)
            {
                var upperSm = new AnimatorStateMachine { name = "UpperBodyFire" };
                AssetDatabase.AddObjectToAsset(upperSm, controller);
                var upperLayer = new AnimatorControllerLayer
                {
                    name = "UpperBodyFire",
                    stateMachine = upperSm,
                    avatarMask = upperMask,
                    blendingMode = AnimatorLayerBlendingMode.Override,
                    defaultWeight = 1f
                };
                controller.AddLayer(upperLayer);

                var stEmpty = upperSm.AddState("Empty", new Vector3(240, 40, 0));
                upperSm.defaultState = stEmpty;

                var stFire = upperSm.AddState("Fire", new Vector3(240, 160, 0));
                stFire.motion = fire;
                stFire.speed = 1.6f;

                var tAnyFire = upperSm.AddAnyStateTransition(stFire);
                tAnyFire.duration = 0.05f;
                tAnyFire.hasExitTime = false;
                tAnyFire.hasFixedDuration = true;
                tAnyFire.canTransitionToSelf = true;
                tAnyFire.AddCondition(AnimatorConditionMode.If, 0, "Fire");

                var tFireDone = stFire.AddTransition(stEmpty);
                tFireDone.duration = 0.16f;
                tFireDone.hasExitTime = true;
                tFireDone.exitTime = 0.85f;
                tFireDone.hasFixedDuration = true;
            }

            EditorUtility.SetDirty(controller);
            return controller;
        }

        static void BuildBodyPrefab(
            GameObject fbxRoot,
            Avatar avatar,
            AnimatorController controller,
            Material toonMat,
            Quaternion facingFix,
            float scale,
            float groundYOffset)
        {
            var outer = new GameObject("PlayerThirdPersonBody");
            var model = Object.Instantiate(fbxRoot, outer.transform);
            model.name = "LanModel";
            model.transform.localPosition = new Vector3(0f, groundYOffset, 0f);
            model.transform.localRotation = facingFix;
            model.transform.localScale = Vector3.one * scale;

            foreach (var col in model.GetComponentsInChildren<Collider>(true))
                Object.DestroyImmediate(col);

            foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                smr.sharedMaterial = toonMat;
                smr.updateWhenOffscreen = true;
            }

            var animator = model.GetComponent<Animator>();
            if (!animator) animator = model.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.avatar = avatar;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            PrefabUtility.SaveAsPrefabAsset(outer, PrefabPath);
            Object.DestroyImmediate(outer);
        }
    }
}
