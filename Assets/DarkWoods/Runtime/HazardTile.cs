using UnityEngine;

namespace DarkWoods
{
    public enum HazardKind { 岩浆, 地刺 }

    [DisallowMultipleComponent, AddComponentMenu("DarkWoods/致死地形地块")]
    public class HazardTile : MonoBehaviour
    {
        public HazardKind 类型 = HazardKind.岩浆;
        [Tooltip("留空时使用默认提示。")]
        public string 致死提示;
        [Tooltip("在包围盒基础上向外扩展的判定余量（世界米），便于踩到边缘或尖刺顶部时稳定触发。")]
        public Vector3 判定余量 = new Vector3(0.05f, 0.22f, 0.05f);
        [Tooltip("检测频率无延迟，接触玩家即刻击杀。")]
        public bool 启用判定 = true;

        Collider[] cachedColliders;
        Renderer[] cachedRenderers;
        float cooldown, nextMonsterCheck;

        void Awake()
        {
            cachedColliders = GetComponentsInChildren<Collider>(true);
            cachedRenderers = GetComponentsInChildren<Renderer>(true);
        }

        void Update()
        {
            if(Time.timeScale<=0)return;
            if (!启用判定 || Time.time < cooldown) return;
            var player = Hunter.Current;
            if (!player || player.health <= 0) return;

            if (ContainsPlayer(player))
                Eliminate(player);

            if (Time.time >= nextMonsterCheck)
            {
                nextMonsterCheck = Time.time + 0.18f;
                var arena = player.arena;
                if (arena != null)
                {
                    foreach (var m in arena.Monsters)
                    {
                        if (!m || m.health <= 0 || m.Major || m.flyingWorker) continue;
                        if (ContainsPoint(m.transform.position + Vector3.up * 0.25f, 0.35f))
                            m.KillByHazard();
                    }
                }
            }
        }

        bool ContainsPoint(Vector3 probe, float radius)
        {
            if (cachedColliders != null && cachedColliders.Length > 0)
            {
                foreach (var col in cachedColliders)
                {
                    if (!col || !col.enabled) continue;
                    Bounds b = col.bounds;
                    b.Expand(判定余量 * 2f + new Vector3(radius * 2f, 0f, radius * 2f));
                    if (b.Contains(probe)) return true;
                }
                return false;
            }
            return false;
        }

        void OnTriggerStay(Collider other)
        {
            if (!启用判定) return;
            var monster = other.GetComponentInParent<Monster>();
            if (monster && monster.health > 0 && !monster.Major && !monster.flyingWorker)
            {
                monster.KillByHazard();
                return;
            }
            if (Time.time < cooldown) return;
            var player = other.GetComponentInParent<Hunter>();
            if (player && player.health > 0) Eliminate(player);
        }

        bool ContainsPlayer(Hunter player)
        {
            var cc = player.GetComponent<CharacterController>();
            Vector3 feet = player.transform.position;
            float radius = cc ? cc.radius * 0.9f : 0.30f;
            float height = cc ? cc.height : 1.8f;
            Vector3 probeA = feet + Vector3.up * 0.08f;
            Vector3 probeB = feet + Vector3.up * Mathf.Min(0.65f, height * 0.45f);

            if (cachedColliders != null && cachedColliders.Length > 0)
            {
                float horzPad = Mathf.Max(判定余量.x, 判定余量.z);
                bool ProbeHits(Collider col, Vector3 probe)
                {
                    Vector3 closest = col.ClosestPoint(probe);
                    Vector3 delta = probe - closest;
                    return new Vector2(delta.x, delta.z).magnitude <= radius + horzPad &&
                        Mathf.Abs(delta.y) <= 判定余量.y + 0.12f;
                }
                foreach (var col in cachedColliders)
                {
                    if (!col || !col.enabled) continue;
                    Bounds b = col.bounds;
                    b.Expand(判定余量 * 2f + new Vector3(radius * 2f, 0f, radius * 2f));
                    if ((b.Contains(probeA) && ProbeHits(col, probeA)) ||
                        (b.Contains(probeB) && ProbeHits(col, probeB)))
                        return true;
                }
                return false;
            }

            if (cachedRenderers != null && cachedRenderers.Length > 0)
            {
                Bounds total = cachedRenderers[0].bounds;
                for (int i = 1; i < cachedRenderers.Length; i++)
                    if (cachedRenderers[i]) total.Encapsulate(cachedRenderers[i].bounds);
                total.Expand(判定余量 * 2f + new Vector3(radius * 2f, 0f, radius * 2f));
                return total.Contains(probeA) || total.Contains(probeB);
            }

            return false;
        }

        void Eliminate(Hunter player)
        {
            cooldown = Time.time + 0.25f;
            string reason = !string.IsNullOrEmpty(致死提示) ? 致死提示 :
                (类型 == HazardKind.岩浆 ? "坠入岩浆" : "触碰地刺");
            CombatVfx.Burst(player.transform.position + Vector3.up * 0.4f,
                类型 == HazardKind.岩浆 ? new Color(1f, 0.38f, 0.05f) : new Color(0.85f, 0.12f, 0.12f), 16, 0.12f);
            player.Kill(reason);
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = 类型 == HazardKind.岩浆 ? new Color(1f, 0.35f, 0.05f, 0.55f) : new Color(0.85f, 0.15f, 0.2f, 0.55f);
            var col = GetComponentInChildren<Collider>();
            if (col)
            {
                Bounds b = col.bounds;
                b.Expand(判定余量 * 2f);
                Gizmos.DrawWireCube(b.center, b.size);
            }
        }
    }
}
