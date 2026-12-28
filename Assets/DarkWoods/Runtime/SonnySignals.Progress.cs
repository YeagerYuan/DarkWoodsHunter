using System.Linq;
using UnityEngine;
namespace DarkWoods
{
    internal sealed partial class SonnySignals
    {
        string waiting;
        SonnyRegions regions;
        ArenaObject[] guns;
        BreakableBarrier threshold;
        Vector3? doorway;
        bool searched, readyForGuards;
        readonly RaycastHit[] sight=new RaycastHit[16];
        internal bool ReadyToBoard;
        internal bool Done(string name)=>seen.Contains(name);
        static SonnySignals For(Hunter p)=>active!=null && active.h && active.h==p && p.Prologue?active:null;
        void PrepareTutorial()
        {
            regions=h.arena.GetComponent<SonnyRegions>();
            var scene=h.gameObject.scene;
            guns=Object.FindObjectsByType<ArenaObject>(FindObjectsSortMode.None)
                .Where(a=>a.gameObject.scene==scene && a.类型==Role.散落物资 && a.LooseKind is Item.红枪 or Item.蓝枪).ToArray();
            var black=Object.FindObjectsByType<BreakableBarrier>(FindObjectsSortMode.None)
                .Where(b=>b.gameObject.scene==scene && b.颜色==BarrierColor.黑色)
                .OrderBy(b=>b.transform.position.z).ToArray();
            threshold=black.FirstOrDefault();
            if(black.Length>0)doorway=black[black.Length-1].transform.position;
        }
        bool InZone(string name)
        {
            // 直接检查当前位置，避免先进入、后轮到这一步时错过 Entered。
            var point=regions ? regions.Find(name) : null;
            if(point) return point.isActiveAndEnabled && point.ContainsPlayer(h.transform.position);
            foreach(var z in data.触发区)
                if(z.事件==name && z.范围.Contains(h.transform.position))return true;
            // 旧关卡的额外位置判定仅在未绑定场景点时生效。
            return name switch {
                "风道"=>h.transform.position.z>39,
                "密室"=>doorway.HasValue && (doorway.Value-h.eye.transform.position).sqrMagnitude<8,
                _=>false
            };
        }
        bool InsideLastRoom()
        {
            if(!last || !last.HasOpened)return false;
            // 门前通道在局部 +Z 一侧。保留足够纵深，快跑穿过后仍能触发。
            var p=last.transform.InverseTransformPoint(h.transform.position);
            return p.z<-.65f && p.z>-24f && Mathf.Abs(p.x)<5.3f && p.y>-.5f && p.y<3.5f;
        }
        bool LandedBelowTerminal()
        {
            // 井口下方是弹幕走廊。上层及途中经过的楼板均不能触发。
            var p=h.transform.position;
            return h.Grounded && p.y< -18 && p.y> -26 && p.x>90 && p.x<122 && p.z>106 && p.z<136;
        }
        bool GunsVisible()
        {
            if(!h.Grounded || !InZone("双枪"))return false;
            foreach(var gun in guns)
            {
                if(!gun || !gun.isActiveAndEnabled)continue;
                var point=gun.transform.position+Vector3.up*.07f;
                var v=h.eye.WorldToViewportPoint(point);
                if(v.z<=0 || v.x<0 || v.x>1 || v.y<0 || v.y>1)continue;
                var delta=point-h.eye.transform.position;
                int count=Physics.RaycastNonAlloc(h.eye.transform.position,delta.normalized,sight,delta.magnitude,-1,QueryTriggerInteraction.Ignore);
                bool clear=count<sight.Length;
                for(int i=0;i<count;i++)
                {
                    var t=sight[i].transform;
                    if(t.IsChildOf(h.transform) || t.IsChildOf(gun.transform))continue;
                    clear=false;break;
                }
                if(clear)return true;
            }
            return false;
        }

        // Only the current script wait can advance the lesson.
        internal bool Complete(string id)
        {
            if(waiting!=id)
            {
                waiting=id;
                if(id=="换弹")h.Reloaded=false;
                if(id=="治疗")h.PracticedKit=false;
                if(id=="守卫")readyForGuards=true;
            }
            if(id is "急救包" or "治疗")RestorePracticeKit();
            bool ok=id switch {
                "终端一"=>first && first.Uploaded,
                "风道"=>!threshold && InZone(id),
                "双枪"=>GunsVisible(),
                "取枪"=>h.pack.Equipped(0)!=null && h.pack.Equipped(1)!=null,
                "首门"=>door && door.HasOpened,
                "尾门"=>InsideLastRoom(),
                "备弹"=>searched && h.pack.Count(Item.红弹)+h.pack.Count(Item.蓝弹)>0,
                "换弹"=>h.Reloaded,
                "守卫"=>gate && gate.Unlocked && gate.WavesStarted>0 && guardDoor.FullyOpen,
                "终端二"=>LandedBelowTerminal(),
                "红盾"=>h.guard && h.slot<2,
                "急救包"=>h.pack.Count(Item.急救包)>0,
                "治疗"=>h.PracticedKit,
                "通过怪物门"=>CrossedMachineRoom(),
                "塔顶"=>ReachRoof(),
                "直升机"=>RoofCleared(),
                _=>InZone(id)
            };
            if(!ok)return false;
            seen.Add(id);waiting=null;
            return true;
        }
        bool Permit(bool condition)
        {
            if(!condition && h.TryGetComponent<HunterHUD>(out var hud))hud.ShowPreviousStep();
            return condition;
        }
        internal static bool AllowTerminal(Hunter p,MemoryTerminal terminal)
        {
            var s=For(p);
            if(s==null || terminal.Uploaded)return true;
            if(terminal==s.first)return s.Permit(s.waiting=="终端一");
            // 直接跳下后若在上层重生，仍可补存一次。
            return s.Permit(s.waiting=="终端二" || (terminal==s.second && (s.Done("守卫") || s.Done("终端二"))));
        }
        internal static bool AllowLoot(Hunter p,ArenaObject loot)
        {
            var s=For(p);
            if(s==null)return true;
            if(loot.类型 is Role.弹药桌 or Role.搜索容器){
                if(!s.Permit(s.waiting=="备弹" || s.Done("备弹")))return false;
                s.searched=true;
            }
            if(loot.类型==Role.急救包 || loot.类型==Role.散落物资 && loot.LooseKind==Item.急救包)
                return s.Permit(s.waiting=="急救包" || s.Done("急救包"));
            if(loot.类型==Role.散落物资 && loot.LooseKind is Item.红弹 or Item.蓝弹)
                return s.Permit(s.waiting=="备弹" || s.Done("备弹"));
            if(loot.类型==Role.散落物资 && loot.LooseKind is Item.红枪 or Item.蓝枪)
                return s.Permit(s.waiting=="取枪");
            return true;
        }
        // 散落子弹直接进装备区，教学和搜索弹药桌一样允许进入换弹步骤。
        internal static void AmmoCollected(Hunter p)
        {
            var s=For(p);
            if(s!=null && s.waiting=="备弹")s.searched=true;
        }
        internal static bool AllowSwitch(Hunter p,ColorSwitch button)
        {
            var s=For(p);
            if(s==null)return true;
            if(button.绑定门!=null && System.Array.IndexOf(button.绑定门,s.door)>=0)
                return s.Permit(s.waiting=="首门" || s.Done("首门"));
            return s.Permit(s.Done("首门") && (s.waiting=="尾门" || s.Done("尾门")));
        }
        internal static bool AllowBarrier(BreakableBarrier b)
        {
            var s=For(Hunter.Current);
            if(s==null || b.gameObject.scene!=s.h.gameObject.scene)return true;
            // 黑障在风道和密室的触发区之前。红蓝障碍紧接最后一道按钮门，无独立等待事件。
            return s.Permit(s.Done("终端一") && (b.颜色==BarrierColor.黑色 || s.Done("尾门")));
        }
        internal static bool AllowPassage(Hunter p,PassageDoor door)
        {
            var s=For(p);
            if(s==null)return true;
            if(door==s.guardDoor)return s.Permit(s.Done("守卫"));
            if(door==s.roomExit)return s.Permit(s.roomGate.Unlocked && s.Done("治疗"));
            return s.Permit(s.waiting=="通过怪物门" || s.Done("通过怪物门"));
        }
        internal static bool Allow(Hunter p,string step)
        {
            var s=For(p);
            return s==null || s.Permit(s.waiting==step || s.Done(step));
        }
        internal static Vector3 LimitStep(Hunter p,Vector3 step)
        {
            var s=For(p);
            if(s==null)return step;
            var at=p.transform.position;var to=at+step;
            if(!s.readyForGuards && at.x<=43 && to.x>43 && at.z>106 && at.z<150)
            {
                step.x=43-at.x;s.Permit(false);
            }
            return step;
        }
        internal string Tip(string name)=>name switch
        {
            "终端二"=>"从保存室的井口跳到下层（可先按 F 上传记忆体）",
            "终端一"=>"靠近电脑，按 F 上传记忆体",
            "风道"=>"左键挥刀劈开黑色障碍，按住 Ctrl 穿过风道",
            "密室"=>"穿过断桥，靠近前方第二道黑色障碍",
            "双枪"=>"劈开障碍，落到一楼，查看桌上的红蓝双枪",
            "取枪"=>"对准两把枪，分别按 F 拾取并装备",
            "尾门" when last && last.HasOpened=>"穿过最后一道蓝门，进入下一个房间",
            "首门" or "尾门"=>"用同色枪射击按钮开门",
            "弹药"=>"用同色枪击破红蓝障碍，前往补给台",
            "备弹" when searched && h.pack.CountStorage(Item.红弹)+h.pack.CountStorage(Item.蓝弹)>0=>"按 B 将仓储中的备弹移入装备区",
            "备弹"=>"按 F 搜索补给台，拾取子弹",
            "换弹"=>"切换到有备弹的枪，弹匣未满时按 R 换弹",
            "守卫"=>"清除门前守卫",
            "红盾"=>"按 1 或 2 切枪，按住鼠标右键展开护盾",
            "通过"=>"通过弹幕走廊，前往尽头的补给处",
            "急救包" or "治疗" when h.pack.Count(Item.急救包)==0 && h.pack.CountStorage(Item.急救包)>0=>"按 B 将仓储中的急救包移入装备区",
            "急救包"=>"拾取急救包",
            "通过怪物门"=>roomGate && roomGate.Unlocked?"按 F 打开怪物门并通过":"进入机房，清除守卫",
            "塔顶"=>"前往塔顶停机坪",
            "直升机" when !ReadyToBoard=>roof && roof.WavesStarted>0?"清除停机坪守卫":"前往塔顶停机坪",
            "治疗" when h.pack.Count(Item.急救包)==0=>"拾取急救包，确保装备区有空位",
            "治疗"=>"按住 Tab 选择急救包，松开使用（满血可演练）",
            "直升机"=>"前往楼顶停机坪，靠近直升机按 F 登机",
            _=>"先完成当前教学"
        };
    }
}
