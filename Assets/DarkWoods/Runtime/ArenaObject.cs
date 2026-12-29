using UnityEngine;
namespace DarkWoods
{
    public enum Role { 出生点, 工蜂出生点, 木桩出生点, 怪物布设, 弹射浮台, 弹药桌, 急救包, 靶子, 跳板, 武器拾取, 散落物资, 搜索容器 }
    public class ArenaObject : MonoBehaviour
    {
        public Role 类型;
        public ArenaObject 同层落点,换层落点;
        public MonsterData 怪物;
        public int 波次,层号=1,红弹定量=60,蓝弹定量=60;
        public float 生命覆写,飞行时间=1.45f,原地弹高=3.2f,补给刷新秒=18;
        public bool 无限供应=true;
        internal int stock; float restock, nextLaunch; bool entered;
        Transform[] arrows=new Transform[2];
        public Item 散落类型=Item.红弹;
        [Min(1)] public int 散落数量=12;
        public Vector3 Focus => transform.position + Vector3.up * (类型==Role.弹药桌?.85f:类型==Role.弹射浮台?.45f:.2f);
        public bool Interactable => 类型==Role.弹药桌 || 类型==Role.搜索容器 || 类型==Role.散落物资 || 类型==Role.急救包 || 类型==Role.武器拾取 || (类型==Role.弹射浮台 && stock>=0);
        public Item LooseKind => 类型==Role.急救包 ? Item.急救包 : 类型==Role.弹射浮台 ? (Item)Mathf.Max(0,stock) : 散落类型;
        public int LooseCount => 类型==Role.急救包?1:类型==Role.弹射浮台?(stock==2?1:12):Mathf.Max(1,散落数量);
        public bool IsBox => 类型==Role.弹药桌 || 类型==Role.搜索容器;
        public string 容器名称;
        public string ActionText => IsBox ? SearchLabel()
            : 类型==Role.武器拾取 ? "拾取武器" : "拾取 "+LooseKind.Label()+" ×"+LooseCount;
        string SearchLabel()
        {
            if(类型==Role.弹药桌)return "搜索补给台";
            string label=string.IsNullOrEmpty(容器名称)?"物资箱":容器名称;
            if(!TryGetComponent<LootContainer>(out var box) || !box.Opened)return "搜索"+label;
            return "查看"+label+(box.Inventory.items.Count==0?"（已取空）":"（已开启）");
        }
        Renderer[] pickupRenderers;
        bool needsRendererAim;
        void Awake()
        {
            if (类型==Role.弹射浮台)
            {
                var box=transform.Find("SupplyCase");
                if(box) pickupRenderers=box.GetComponentsInChildren<Renderer>(true);
                needsRendererAim=true;
            }
            else if (Interactable && GetComponentInChildren<Collider>()==null)
            {
                pickupRenderers=GetComponentsInChildren<Renderer>(true);
                needsRendererAim=true;
            }
        }
        public bool AimAtVisual(Ray ray, ref float closest)
        {
            if(!needsRendererAim || pickupRenderers==null) return false;
            bool found=false;
            foreach(var part in pickupRenderers)
                if(part && part.enabled && part.gameObject.activeInHierarchy && part.bounds.IntersectRay(ray,out float distance) && distance<closest)
                { closest=distance; found=true; }
            return found;
        }
        void Start(){if(类型==Role.跳板){CombatVfx.Ambient(transform,false);gameObject.AddComponent<SampleJumpBands>();}stock=Random.Range(0,3);arrows[0]=transform.Find("Pad0");arrows[1]=transform.Find("Pad1");PaintStock();}
        void PaintStock(){if(类型!=Role.弹射浮台)return;foreach(string name in new[]{"SupplyCase","MarkA","MarkB"}){var t=transform.Find(name);if(!t)continue;t.gameObject.SetActive(stock>=0&&(name=="SupplyCase"||stock==2));if(name=="SupplyCase"&&stock<2&&stock>=0)Effects.Tint(t.GetComponent<Renderer>(),Effects.Polar(stock));}}
        public void Use(Hunter p)
        {
            if(!SonnySignals.AllowLoot(p,this))return;
            if(IsBox)
            {
                var box=GetComponent<LootContainer>();
                if(!box)box=gameObject.AddComponent<LootContainer>();
                p.Search(box);
            }
            else if(类型==Role.散落物资 || 类型==Role.急救包 || (类型==Role.弹射浮台 && stock>=0))
            {
                bool preferTactical = !p.Prologue;
                if(!p.pack.PickUp(LooseKind,LooseCount,preferTactical,out bool equippedNow,out bool storedInBag)){p.Notice("背包装不下整组物资");return;}
                if(p.Prologue && LooseKind is Item.红弹 or Item.蓝弹) SonnySignals.AmmoCollected(p);
                if(TokenAccess.Kind(LooseKind)!=BossTokens.无)
                {
                    if(p.arena && p.arena.TryGetComponent<HypnosPort>(out var port))port.TookToken(this);
                    p.Notice("已拾取 "+LooseKind.Label()+"（装备区和仓储均可提交）");
                }
                else if(equippedNow) p.OnWeaponPickedUp(LooseKind.Slot(), LooseKind.Label());
                else if(storedInBag && LooseKind.IsSupply()) p.Notice("已拾取 "+LooseKind.Label()+" ×"+LooseCount+"（装备区空间不足，余量已放入背包仓储）");
                else if(storedInBag) p.Notice("已拾取 "+LooseKind.Label()+" ×"+LooseCount+(LooseKind.Slot()>=0 ? "（已放入背包仓储，按 B 拖入武器栏或双击装备）" : "（已放入背包仓储，按 B 拖入装备区使用）"));
                else p.Notice("已拾取 "+LooseKind.Label()+" ×"+LooseCount+"（已放入装备区）");
                if(类型==Role.弹射浮台){stock=-1;restock=Time.time+补给刷新秒;PaintStock();}
                else gameObject.SetActive(false);
            }
            else if(类型==Role.武器拾取){var rack=GetComponent<SampleProp>();if(rack)p.PickupSample(rack.武器类型);}
        }
        float targetHP=100;
        public bool TargetHit(float damage) => TargetHit(damage,null,default);
        internal bool TargetHit(float damage,Hunter source,Vector3 point)
        {
            if(类型!=Role.靶子||targetHP<=0)return false;
            if(source)source.ReportDamage(transform,point,Mathf.Min(damage,targetHP),false,damage>=targetHP);
            targetHP-=damage;
            if(targetHP>0)return false;
            foreach(var r in GetComponentsInChildren<Renderer>())r.enabled=false;
            foreach(var c in GetComponentsInChildren<Collider>())c.enabled=false;
            Invoke(nameof(ResetTarget),1.5f);
            return true;
        }
        void ResetTarget(){targetHP=100;foreach(var r in GetComponentsInChildren<Renderer>())r.enabled=true;foreach(var c in GetComponentsInChildren<Collider>())c.enabled=true;}
        bool alarm;int oldColor=-1;
        public void Alarm(bool on,int color){if(类型!=Role.弹射浮台 || alarm==on&&oldColor==color)return;alarm=on;oldColor=color;foreach(Transform t in transform)if(t.name.StartsWith("AlarmRail"))CombatVfx.Emission(t.GetComponent<Renderer>(),on?Effects.Polar(color):new Color(.05f,.55f,.48f),on?8:1.2f);}
        void SetArrow(int route,ArenaObject target){
            if(!target||!arrows[route])return;
            Vector3 dir=transform.InverseTransformPoint(target.transform.position)-arrows[route].localPosition;
            float yaw=Mathf.Atan2(dir.x,dir.z)*Mathf.Rad2Deg;
            for(int k=0;k<=route;k++)for(int side=-1;side<=1;side+=2){
                var bar=transform.Find("Chevron"+route+"_"+k+"_"+side);if(!bar)continue;
                var rot=Quaternion.Euler(0,yaw,0);
                bar.localPosition=arrows[route].localPosition+rot*new Vector3(side*.10f,.026f,route==0?0:.14f-k*.28f);
                bar.localRotation=rot*Quaternion.Euler(0,-side*35,0);
            }
        }
        void Update(){
            if(Time.timeScale<=0)return;
            if(类型!=Role.弹射浮台&&类型!=Role.跳板)return;
            if(alarm){float beat=3+5*Mathf.PingPong(Time.time*3,1);foreach(Transform t in transform)if(t.name.StartsWith("AlarmRail"))CombatVfx.Emission(t.GetComponent<Renderer>(),Effects.Polar(oldColor),beat);}
            if(类型==Role.弹射浮台){SetArrow(0,同层落点);SetArrow(1,换层落点);}
            if(stock<0&&Time.time>=restock){stock=Random.Range(0,3);PaintStock();}
            var h=Hunter.Current;if(!h)return;
            Vector3 local=transform.InverseTransformPoint(h.transform.position);
            bool on=local.y>-.16f && local.y<.22f && Mathf.Abs(local.x)<1.36f && Mathf.Abs(local.z)<1.99f && h.Grounded;
            if(!on){entered=false;return;}
            bool swap=local.z<-.57f;bool pad=swap||local.z>.57f;
            if(类型==Role.跳板){if(!entered)h.Launch(null,1,4);entered=true;return;}
            if(!pad){entered=false;return;}
            if(!entered&&Time.time>=nextLaunch){var dest=swap?换层落点:同层落点;CombatVfx.Burst(h.transform.position+Vector3.up*.08f,swap?Color.cyan:new Color(1,.65f,.15f),18,.13f);h.Launch(dest,飞行时间,原地弹高);nextLaunch=Time.time+.45f;}entered=true;
        }
    }
}
