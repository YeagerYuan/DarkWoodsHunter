using UnityEngine;
using static DarkWoods.Studio.KnifeClip;

namespace DarkWoods.Studio
{
    // BayonetMotion owns the cut sequence and hit clock. Previewing a take only
    // samples the foreground skeleton and never calls the player's attack code.
    internal sealed class StudioKnifeMotion : IStudioMotion
    {
        static readonly KnifeClip[] tests = { Left, Right, FastLeft, FastRight, HeavyLeft, HeavyRight, HeavyDown };
        readonly Hunter player;
        readonly StudioKnifeRig rig;
        readonly Pose[] previous;
        readonly Transform shoulder, wrist, elbow;
        readonly Transform[] digits = new Transform[20];
        readonly Vector4[] contacts = new Vector4[20];
        readonly MaterialPropertyBlock props = new MaterialPropertyBlock();
        readonly SkinnedMeshRenderer[] skins;
        StudioKnifeRig.Take current, preview;
        float origin, blend, previewStart, lastAttack;
        bool grounded;
        float Age => Time.time - origin;
        internal float InspectPhase { get; set; }
        internal float InspectDuration => rig.Find(Inspect).Length;
        internal float ContactDelay { get; private set; }

        internal int ClipCount => tests.Length;
        internal int ClipNumber(int index) => (int)tests[index];
        internal float ClipLength(int index) => rig.Find(tests[index]).Length;
        internal string ClipLabel(int index) => Name(tests[index]);
        public string Label => Name((preview ?? current).id);
        static string Name(KnifeClip id) => id switch
        {
            Left => "普通左挥", Right => "普通右挥", FastLeft => "快速左挥", FastRight => "快速右挥",
            HeavyLeft => "重击左挥", HeavyRight => "重击右挥", HeavyDown => "重击下劈",
            Draw => "拔刀", Inspect => "检视", Walk => "持刀慢走", Run => "持刀跑步",
            SprintIn or Sprint => "持刀疾跑", SprintOut => "收步", KnifeClip.Jump => "起跳",
            Air => "腾空", Land => "落地", _ => "持刀"
        };

        internal StudioKnifeMotion(Hunter owner, StudioKnifeRig model)
        {
            player = owner;
            rig = model;
            previous = new Pose[rig.joints.Length];
            skins = rig.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            shoulder = rig.transform.Find("upperarm_l");
            wrist = rig.transform.Find("hand_l");
            elbow = rig.transform.Find("lowerarm_l");
            string[] fingers = { "thumb", "index", "middle", "ring", "pinky" };
            for (int k = 0; k < 5; k++)
                for (int j = 0; j < 4; j++)
                    digits[k*4+j] = rig.transform.Find(fingers[k] + "_0" + Mathf.Min(j+1,3) + "_l");

            // The shared skin normally darkens near a gun receiver. Move that
            // profile out of range while retaining finger and bracer shading.
            props.SetMatrix("_KV2GunFromWorld", Matrix4x4.Translate(Vector3.up*10) * Matrix4x4.Scale(Vector3.zero));
            props.SetVectorArray("_KV2Contact", new Vector4[8]);
            // Use the flat-ground range's key light as the skin reference outside the studio.
            if (!owner.InStudio) props.SetFloat("_KnifeSunLimit", 1.25f);
        }

        public void Reset(bool draw)
        {
            preview = null;
            lastAttack = float.NegativeInfinity;
            ContactDelay = 0;
            InspectPhase = 1;
            grounded = player.Grounded;
            Begin(draw ? Draw : Idle, 0);
            rig.Sample(current, 0);
            Shade();
        }

        internal void PlayPreview(int index)
        {
            preview = rig.Find(tests[index]);
            previewStart = Time.unscaledTime;
        }

        internal void StopPreview()
        {
            if (rig) Reset(false);
        }

        void Begin(KnifeClip id, float fade)
        {
            if (fade > 0)
                for (int i = 0; i < previous.Length; i++)
                    rig.joints[i].GetLocalPositionAndRotation(out previous[i].position, out previous[i].rotation);
            current = rig.Find(id);
            origin = Time.time;
            blend = fade;
        }

        internal float Attack(bool reverse)
        {
            bool quick = Time.time - lastAttack < .8f;
            lastAttack = Time.time;
            var cut = quick ? (reverse ? FastRight : FastLeft) : (reverse ? Right : Left);
            Begin(cut, .045f);
            // Same authored contact times as the FPP set. Heavy takes are preview-only.
            ContactDelay = cut switch { Left => .2374276f, Right => .2273141f, FastLeft => .1066578f, _ => .1210757f };
            return current.Length;
        }

        KnifeClip Next(bool onGround)
        {
            var id = current.id;
            if (InspectPhase < 1) return Inspect;
            bool done = Age >= current.Length;
            if (!done && id is Draw or Left or Right or FastLeft or FastRight) return id;
            if (!onGround)
                return id == Air || (id == KnifeClip.Jump && Age >= 8f/30) ? Air : KnifeClip.Jump;
            if (!grounded || (id == Land && !done)) return Land;
            if (player.IsSprinting && !player.Sliding)
                return id == Sprint || (id == SprintIn && done) ? Sprint : SprintIn;
            if (id is SprintIn or Sprint || (id == SprintOut && !done)) return SprintOut;
            float speed = player.LocalMoveVelocity.sqrMagnitude;
            if (player.Sliding || speed <= .15f*.15f) return Idle;
            return speed < 9 ? Walk : Run;
        }

        public void Tick(float dt)
        {
            if (preview != null)
                rig.Sample(preview, Time.unscaledTime - previewStart);
            else
            {
                bool onGround = player.Grounded;
                var id = Next(onGround);
                grounded = onGround;
                if (id != current.id) Begin(id, .095f);
                float time = id == Inspect ? InspectPhase * current.Length : Age;
                if (id is Idle or Walk or Run or Sprint or Air) time = Mathf.Repeat(time, current.Length);
                rig.Sample(current, time, previous, Age >= blend ? 1 : Mathf.SmoothStep(0, 1, Age/blend));
            }
            Shade();
        }

        void Shade()
        {
            rig.armour.SetBlendShapeWeight(0, StudioArm06.SleeveTravel(shoulder, wrist));
            Vector3 axis = (wrist.localPosition - elbow.localPosition).normalized;
            Vector3 palm = Vector3.Lerp(digits[8].localPosition, digits[12].localPosition, .45f) - wrist.localPosition;
            Vector3 radial = digits[4].localPosition - digits[16].localPosition;
            Vector3 up = Quaternion.AngleAxis(-4, axis) * Vector3.Cross(palm, radial);
            var cuff = Matrix4x4.TRS(wrist.localPosition, Quaternion.LookRotation(axis, up), Vector3.one);
            Vector3 emitter = cuff.MultiplyPoint3x4(rig.emitter);
            props.SetVector("_GuardSource", new Vector4(emitter.x, emitter.y, emitter.z, 0));
            props.SetMatrix("_GLocal", cuff.inverse);
            KV2Guard.FingerOcclusion(props, digits, contacts);
            foreach (var skin in skins) skin.SetPropertyBlock(props);
        }

        // Jump uses actual ground contact. Only BayonetMotion supplies attack handedness.
        public void Jump() { }
        public void Shot() { }
        public float ReloadTime(bool empty) => 0f;
        public void Dispose() { }
    }
}
