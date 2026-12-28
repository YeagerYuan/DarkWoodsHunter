using UnityEngine;
using UnityEngine.UIElements;

namespace DarkWoods
{
    public partial class Hunter
    {
        Vector3 nexusPush;
        internal void DeployAtCrossing(Vector3 point, Quaternion heading)
        {
            if (Driving) ResumeWalking(point, heading);
            RestoreFlight();
            motor.enabled = false;
            transform.SetPositionAndRotation(point, heading);
            motor.enabled = true;
            falling = false; peak = point.y;
            nexusPush = Vector3.zero;
            pitch = -7; vertical = 0; guard = false; flightEnd = 0; Scope = 0;
            if (pack.Count(Item.红弹) + magazine[0] < 12) pack.Add(Item.红弹, 12, true, true);
            Notice("已进入 4 区　沿箭头前往 1 区");
        }
        int lastNexusBodyFrame = -1;
        internal void RecordNexusHit(float dealt, bool core, Vector3 point, Transform target, bool killed)
        {
            ReportDamage(target, point, dealt, core, killed);
            contactPoint = point; attackTime = Time.time; critical = core; confirmed = true;
            // 一次融合爆炸可能击中多台车。同帧只响一次车体命中，保留核心音。
            if (dealt > 0 && (core || lastNexusBodyFrame != Time.frameCount))
            {
                FieldSound(core ? "Head" : "Body", core ? .82f : .68f);
                if (!core) lastNexusBodyFrame = Time.frameCount;
            }
            hits++; damageDealt += dealt; recent.Enqueue((Time.time, dealt));
            Feedback(core ? "红灯核心命中" : "命中", core ? Effects.Polar(0) : Color.white);
        }
        internal bool ParryCar(int color, TrafficNexusSettings s, out string failReason, out Color failColor)
        {
            failReason = null; failColor = Effects.Polar(color);
            if (IsMarksman(slot)) { failReason = "远望狙击无法举盾，请切换手枪/冲锋枪/步枪等武器"; failColor = new Color(1f, .72f, .24f); return false; }
            if (slot > 1) { failReason = "持刀无法举盾，请按 1/2 切枪"; failColor = new Color(1f, .52f, .24f); return false; }
            if (Broken) { failReason = $"护盾过载恢复中（{broken - Time.time:0.0}s），暂无法反弹"; failColor = new Color(1f, .52f, .24f); return false; }
            if (!guard) { failReason = $"需按住右键举{(color == 0 ? "红" : "蓝")}盾反弹车辆"; return false; }
            if (slot != color) { failReason = $"护盾颜色不匹配（需{(color == 0 ? "红盾 1" : "蓝盾 2")}）"; return false; }
            stamina = Mathf.Max(0, stamina - s.格挡消耗体力);
            if (stamina <= 0) { broken = Time.time + balance.破盾时长; guard = false; }
            incoming++; blocks++; absorbed = true; defenseTime = Time.time; defenseColor = Effects.Polar(color);
            Feedback("车辆反弹", defenseColor); ShieldParryAudio();
            return true;
        }
        internal void NexusPush(Vector3 direction, float meters)
        {
            if (meters <= 0) return;
            nexusPush = direction * meters; vertical = Mathf.Max(vertical, 3.2f); ResetSlide();
        }
        Vector3 PushStep()
        {
            if (nexusPush.sqrMagnitude < .00001f) return Vector3.zero;
            var delta = Vector3.ClampMagnitude(nexusPush, 10 * Time.deltaTime);
            nexusPush -= delta; return delta;
        }
    }

    public partial class HunterHUD
    {
        readonly Label[] corners = new Label[4];
        void CrosswalkDisplay()
        {
            var n = TrafficNexus.Instance;
            if (!n || !n.Active)
            {
                foreach (var badge in corners) if (badge != null) Show(badge, false);
                return;
            }
            var panel = battle.contentRect;
            if (panel.width < 160 || panel.height < 250) return;
            for (int i = 0; i < 4; i++)
            {
                if (corners[i] == null)
                {
                    var label = corners[i] = new Label { pickingMode = PickingMode.Ignore };
                    label.style.position = Position.Absolute; label.style.width = 86; label.style.height = 26;
                    label.style.unityTextAlign = TextAnchor.MiddleCenter;
                    label.style.unityFontStyleAndWeight = FontStyle.Bold;
                    label.style.fontSize = 13;
                    Frame(label, EndflowerUI.HairlineStrong, 0);
                    battle.Insert(0, label);
                }
                var b = corners[i]; bool target = i == n.Destination;
                b.style.opacity = n.FlashOff && (target || i == n.Safe) ? .2f : 1f;
                var world = n.Corner(i);
                var v = h.eye.WorldToViewportPoint(world + Vector3.up * 2.42f);
                bool near = (world - h.transform.position).sqrMagnitude < 9;
                bool visible = !near && v.z > 0 && v.x > 0 && v.x < 1 && v.y > 0 && v.y < 1;
                Show(b, !near && (visible || target));
                if (near || (!visible && !target)) continue;
                b.style.left = Mathf.Clamp((v.z > 0 ? v.x : 1 - v.x) * panel.width - 43, 18, panel.width - 104);
                b.style.top = visible ? Mathf.Clamp((1 - v.y) * panel.height - 13, 98, panel.height - 124) : panel.height * .48f;
                b.style.backgroundColor = target ? EndflowerUI.Ivory : i == n.Safe ? new Color(0.18f, 0.17f, 0.14f, 0.92f) : EndflowerUI.ObsidianSoft;
                b.style.color = target ? EndflowerUI.Ink : EndflowerUI.Ivory;
                Frame(b, target ? EndflowerUI.Ivory : i == n.Safe ? EndflowerUI.WarnAmber : EndflowerUI.Hairline, 0);
                var text = (i + 1) + " 区";
                b.text = !target ? text : visible ? "◆  " + text : b.style.left.value.value < panel.width * .5f ? "<  " + text : text + "  >";
            }
        }
        void CrosswalkReadout(TrafficNexus n, bool showEncounter)
        {
            string timer = n.Disabled ? $"停火 {n.Remaining:0.0}s" : $"{(n.Green ? "通行" : "黄灯准备")} {n.Remaining:0.0}s";
            string route = n.Disabled || !n.Green ? $"前往 {n.Destination + 1} 区" : $"{n.Safe + 1} 区 → {n.Target + 1} 区";
            if (showEncounter)
            {
                Write("title", "行动目标 / 交通中枢");
                Write("scenario", $"{route}  ·  {timer}");
            }
            else timer = $"{route}  ·  {timer}";
            string shield = n.Shielded ? $"  ·  护罩 {n.Reflected}/{n.Required}" : "";
            Write("bossTitle", "赫尔墨斯");
            Write("bossSub", "神使");
            Write("bossAction", timer + shield);
            float frac = (n.Health - n.配置.Remaining(n.PhaseIndex + 1)) / Mathf.Max(1, n.配置.阶段[n.PhaseIndex].阶段生命);
            UpdateBossTrack(n.GetInstanceID(), frac);
        }
    }
}
