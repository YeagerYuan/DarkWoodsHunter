using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkWoods
{
    public sealed partial class HarbourWorld
    {
        // The existing region meshes are sub-assets of BW3 files, not Resources assets.
        // Keep the authored far mesh and the complete physics/interaction hierarchy for
        // every district. A transient additive scene provides close meshes on a revisit.
        const int NormalLimit = 16, PressureLimit = 6;
        const float DetailRadius = 112f, Hysteresis = 20f;
        const long ReclaimBytes = 32L * 1024 * 1024;

        // On desktop Unity's lowMemory event is not guaranteed before a failed vertex-buffer
        // allocation. Available RAM alone is misleading if the Windows commit limit is near.
        public bool WaitingForMemory { get; private set; }
        public int AssetSweeps { get; private set; }
        public long MeshBytesDetached { get; private set; }
        public int DetachedSlotCount { get; private set; }
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        struct MemoryStatus
        {
            public uint size, load;
            public ulong physical, availablePhysical, page, availablePage, address, availableAddress, reserved;
        }
        [System.Runtime.InteropServices.DllImport("kernel32.dll", EntryPoint="GlobalMemoryStatusEx")]
        static extern bool ReadStatus(ref MemoryStatus info);
#endif
        static long FreeMiB()
        {
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
            var data=new MemoryStatus {size=(uint)System.Runtime.InteropServices.Marshal.SizeOf<MemoryStatus>()};
            if (ReadStatus(ref data))
                return (long)Math.Min(data.availablePhysical, data.availablePage) >> 20;
#endif
            return long.MaxValue;
        }

        void Monitor()
        {
            var free=FreeMiB();
            if (free<2304) LowMemory();
            WaitingForMemory = free<(WaitingForMemory?1024:768);
        }

        // Suspension avoids issuing another additive load when even a single district
        // is unsafe. Existing renderers, colliders and gameplay stay live during the pause.
        IEnumerator WaitForBudget()
        {
            Debug.LogWarning("灰潮港暂缓读取街区，系统可提交内存或可用物理内存不足。内存恢复后将自动继续。",this);
            yield return Reclaim();
            do
            {
                yield return new WaitForSecondsRealtime(.5f);
                Monitor();
            } while (WaitingForMemory);
        }

        GUIStyle waitLabel;
        GUIContent waitMessage;
        void OnGUI()
        {
            if (!Loading || !WaitingForMemory || Event.current.type != EventType.Repaint) return;
            waitLabel ??= new GUIStyle
            {
                font = HunterHUD.UiFont, fontSize = 16, alignment = TextAnchor.MiddleCenter,
                wordWrap = true, normal = { textColor = EndflowerUI.Ivory }
            };
            waitMessage ??= new GUIContent("系统内存紧张，灰潮港暂停加载。释放内存后会自动继续。");
            float width = Mathf.Min(Screen.width - 24, 600);
            if (width <= 32) return;
            float height = Mathf.Max(56, waitLabel.CalcHeight(waitMessage, width - 32) + 16);
            GUI.DrawTexture(new Rect(12, 22, width, height), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, EndflowerUI.ObsidianPanel, 0, 0);
            GUI.DrawTexture(new Rect(12, 22, 3, height), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, EndflowerUI.WarnAmber, 0, 0);
            GUI.Label(new Rect(28, 22, width - 32, height), waitMessage, waitLabel);
        }

        readonly struct MeshSlot
        {
            readonly MeshFilter target;
            readonly Mesh distant;
            readonly string originalName;
            readonly int index;

            public MeshSlot(MeshFilter target, Mesh distant, int index)
            {
                this.target = target;
                this.distant = distant;
                this.index = index;
                originalName = target.sharedMesh.name;
            }

            public bool Matches(MeshFilter[] donors) => !target ||
                (index < donors.Length && donors[index] && donors[index].sharedMesh &&
                 donors[index].sharedMesh.name == originalName);

            public void Restore(MeshFilter[] donors)
            {
                if (target && target.sharedMesh == distant) target.sharedMesh = donors[index].sharedMesh;
            }

            public long Release()
            {
                if (!target || !distant || !target.sharedMesh || target.sharedMesh == distant) return 0;
                var mesh = target.sharedMesh;
                if (mesh.name != originalName) return 0;
                long bytes = 0;
                for (int b=0; b<mesh.vertexBufferCount; b++)
                    bytes += (long)mesh.vertexCount * mesh.GetVertexBufferStride(b);
                int stride = mesh.indexFormat == UnityEngine.Rendering.IndexFormat.UInt32 ? 4 : 2;
                for (int s=0; s<mesh.subMeshCount; s++) bytes += (long)mesh.GetIndexCount(s) * stride;
                target.sharedMesh = distant;
                return bytes;
            }
        }

        sealed class District
        {
            public HarbourRegionCatalog.Entry entry;
            public HarbourRegion root;
            public Scene scene;
            public bool detailed, wanted, pinned;
            public float score;
            public readonly List<MeshSlot> slots = new();
            public string Path => entry.场景路径;

            public void Prepare()
            {
                // A custom zone, preloaded scene, multiple roots, or independent script may
                // own scene-specific state. These stay intact and are never loaded twice.
                if (pinned || entry.特殊区域 || scene.rootCount != 1 || !root ||
                    root.transform.parent || !root.街区内容 || !root.街区内容.gameObject.activeInHierarchy)
                {
                    pinned = true;
                    return;
                }
                foreach (var script in root.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (script is HarbourRegion || script is HarbourBreakable) continue;
                    pinned = true;
                    return;
                }

                var filters = root.GetComponentsInChildren<MeshFilter>(true);
                var indices = new Dictionary<MeshFilter,int>(filters.Length);
                for (int i=0; i<filters.Length; i++) indices[filters[i]]=i;
                foreach (var group in root.街区内容.GetComponentsInChildren<LODGroup>(true))
                {
                    var levels = group.GetLODs();
                    if (levels.Length < 2) continue;
                    var low = SingleMesh(levels[levels.Length-1]);
                    if (!low) continue;
                    for (int i=0; i<levels.Length-1; i++)
                    {
                        var high = SingleMesh(levels[i]);
                        if (!high || high.sharedMesh == low.sharedMesh || !indices.TryGetValue(high, out var index)) continue;
                        var t = high.transform;
                        var d = low.transform;
                        if (t.parent != d.parent || t.localPosition != d.localPosition ||
                            t.localRotation != d.localRotation || t.localScale != d.localScale ||
                            high.sharedMesh.subMeshCount != low.sharedMesh.subMeshCount) continue;
                        slots.Add(new MeshSlot(high, low.sharedMesh, index));
                    }
                }
                if (slots.Count==0) pinned=true;
            }

            static MeshFilter SingleMesh(LOD level)
            {
                if (level.renderers.Length!=1 || !(level.renderers[0] is MeshRenderer r) || !r || r.isPartOfStaticBatch)
                    return null;
                return r.TryGetComponent<MeshFilter>(out var f) && f.sharedMesh ? f : null;
            }
        }

        readonly List<District> districts = new();
        District refreshing;
        float pressureUntil;
        long releasedBytes;
        int releaseCount;
        public int RegionCount { get; private set; }
        public int DetailCount { get; private set; }
        public int PinnedCount { get; private set; }
        public int DetailReloads { get; private set; }
        public int DetailEvictions { get; private set; }
        public bool StreamBusy { get; private set; }

        public bool HasDetail(int column, int row)
        {
            foreach (var d in districts)
                if (d.entry.列==column && d.entry.行==row) return d.detailed;
            return false;
        }

        internal bool IsDetailDonor(HarbourRegion candidate) =>
            refreshing!=null && candidate!=refreshing.root && candidate.gameObject.scene.path==refreshing.Path;

        void LowMemory() => pressureUntil = Time.realtimeSinceStartup + 45f;

        void BeginStreaming(string only)
        {
            var paths = new HashSet<string>();
            foreach (var e in 目录.街区)
            {
                if (string.IsNullOrEmpty(e.场景路径) || (only!=null && e.场景路径!=only) || !paths.Add(e.场景路径)) continue;
                districts.Add(new District { entry=e });
            }
            if (districts.Count==0) return;
            Loading = true;
            Application.lowMemory += LowMemory;
            StartCoroutine(Stream());
        }

        static int CompareDistance(District a, District b)
        {
            int result = a.score.CompareTo(b.score);
            if (result!=0) return result;
            result = a.entry.列.CompareTo(b.entry.列);
            return result!=0 ? result : a.entry.行.CompareTo(b.entry.行);
        }

        void Prioritize(Vector3 position)
        {
            // Distance to the boundary rather than the centre, so the next street is detailed
            // before the driver reaches the junction. Keep the current choice across small turns.
            foreach (var d in districts)
            {
                var delta = HarbourGrid.BlockCenter(d.entry.列,d.entry.行)-position;
                float x = Mathf.Max(0,Mathf.Abs(delta.x)-HarbourGrid.Cell*.5f);
                float z = Mathf.Max(0,Mathf.Abs(delta.z)-HarbourGrid.Cell*.5f);
                d.score = Mathf.Sqrt(x*x+z*z) - (d.detailed?Hysteresis:0);
            }
            districts.Sort(CompareDistance);
            int left = pressureUntil>Time.realtimeSinceStartup ? PressureLimit : NormalLimit;
            foreach (var d in districts)
            {
                d.wanted = d.pinned || (d.score<=DetailRadius && left>0);
                if (d.wanted && !d.pinned) left--;
            }
            // Keep a local high-detail district even when looking back from outside the city.
            districts[0].wanted = true;
        }

        static AsyncOperation Load(string path)
        {
#if UNITY_EDITOR
            if (SceneUtility.GetBuildIndexByScenePath(path)<0)
                return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(path,
                    new LoadSceneParameters(LoadSceneMode.Additive));
#endif
            return SceneManager.LoadSceneAsync(path,LoadSceneMode.Additive);
        }

        static HarbourRegion Region(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded) return null;
            foreach (var go in scene.GetRootGameObjects())
                if (go.TryGetComponent<HarbourRegion>(out var region)) return region;
            return null;
        }

        IEnumerator Evict(District d)
        {
            foreach (var slot in d.slots)
            {
                long bytes=slot.Release();
                if (bytes==0) continue;
                MeshBytesDetached+=bytes;
                DetachedSlotCount++;
                releasedBytes+=bytes;
            }
            SceneManager.MoveGameObjectToScene(d.root.gameObject,gameObject.scene);
            d.detailed=false;
            DetailCount--;
            DetailEvictions++;
            releaseCount++;
            var op=SceneManager.UnloadSceneAsync(d.scene);
            if (op!=null) yield return op;
            d.scene=default;
        }

        IEnumerator Restore(District d)
        {
            refreshing=d;
            var op=Load(d.Path);
            if (op!=null) yield return op;
            refreshing=null;
            var scene=SceneManager.GetSceneByPath(d.Path);
            var donor=Region(scene);
            bool valid=donor && donor!=d.root && d.root;
            var filters=valid?donor.GetComponentsInChildren<MeshFilter>(true):null;
            if (valid)
                foreach (var slot in d.slots)
                    if (!slot.Matches(filters)) {valid=false;break;}
            if (!valid)
            {
                Debug.LogError("街区近景数据与当前实例不匹配，保留原碰撞与远景 "+d.Path,this);
                d.pinned=true;
                if (scene.IsValid() && scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
                yield break;
            }
            foreach (var slot in d.slots) slot.Restore(filters);
            Destroy(donor.gameObject);
            SceneManager.MoveGameObjectToScene(d.root.gameObject,scene);
            d.scene=scene;
            d.detailed=true;
            DetailCount++;
            DetailReloads++;
        }

        IEnumerator Reclaim()
        {
            // Unloading an additive scene alone does not free its now-unreferenced BW3 meshes.
            // Amortize the asset sweep instead of forcing GC on every street crossing.
            releasedBytes=0;
            releaseCount=0;
            yield return Resources.UnloadUnusedAssets();
            AssetSweeps++;
        }

        IEnumerator Stream()
        {
            // Let Arena create the player first. Only one additive load/unload is in flight.
            yield return null;
            StreamBusy=true;
            Vector3 focus=Hunter.Current?Hunter.Current.transform.position:transform.position;
            Monitor();
            Prioritize(focus);
            // Release the previous scene before allocating large nearby vertex buffers.
            if(pressureUntil>Time.realtimeSinceStartup)yield return Reclaim();
            foreach (var d in districts)
            {
                d.scene=SceneManager.GetSceneByPath(d.Path);
                d.pinned=d.scene.IsValid() && d.scene.isLoaded;
                if (!d.pinned)
                {
                    Monitor();
                    if (WaitingForMemory) yield return WaitForBudget();
                    var op=Load(d.Path);
                    if (op!=null) yield return op;
                    d.scene=SceneManager.GetSceneByPath(d.Path);
                }
                d.root=Region(d.scene);
                if (!d.root)
                {
                    d.pinned=true;
                    Debug.LogError("灰潮港未能载入街区 "+d.Path,this);
                    continue;
                }
                RegionCount++;
                d.detailed=true;
                d.Prepare();
                if (d.pinned)
                {
                    PinnedCount++;
                    continue;
                }
                DetailCount++;
                if (!d.wanted || (pressureUntil>Time.realtimeSinceStartup && DetailCount>PressureLimit)) yield return Evict(d);
                if (releasedBytes>=ReclaimBytes || releaseCount>=(pressureUntil>Time.realtimeSinceStartup?6:16))
                    yield return Reclaim();
            }
            if (releaseCount>0) yield return Reclaim();
            StreamBusy=false;
            Finish();
            bool pressure=false;
            float next=0;
            while (this && Instance==this)
            {
                yield return null;
                if (!Hunter.Current || Time.unscaledTime<next) continue;
                Monitor();
                var p=Hunter.Current.transform.position;
                bool low=pressureUntil>Time.realtimeSinceStartup;
                if ((p-focus).sqrMagnitude>=9 || low!=pressure)
                {
                    pressure=low;
                    focus=p;
                    Prioritize(p);
                }
                District drop=null,add=null;
                foreach (var d in districts)
                {
                    if (d.pinned || !d.root) continue;
                    if (d.wanted && !d.detailed && add==null) add=d;
                    if (!d.wanted && d.detailed) drop=d;
                }
                StreamBusy=add!=null || drop!=null;
                if (drop!=null && (add==null || WaitingForMemory || DetailCount>=(low?PressureLimit:NormalLimit))) yield return Evict(drop);
                else if (add!=null)
                {
                    if (WaitingForMemory) yield return WaitForBudget();
                    else yield return Restore(add);
                }
                // A sweep stalls rendering, so reclaim unreferenced meshes in batches.
                // WaitForBudget can still force an earlier sweep under critical pressure.
                if (releasedBytes>=ReclaimBytes || releaseCount>=(low?8:16)) yield return Reclaim();
                if (!StreamBusy) next=Time.unscaledTime+.15f;
            }
        }
    }
}
