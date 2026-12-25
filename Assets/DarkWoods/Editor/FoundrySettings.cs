using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Cover=DarkWoods.P15Layout.Cover;
using Dimensions=DarkWoods.P15Layout.Dimensions;

namespace DarkWoods.EditorTools
{
    public partial class DarkWoodsWorkshop
    {
        const string ResizeAction="调整巴贝奇铸造场";
        bool foundryExpanded=true;

        static Dimensions ReadLayout(Arena arena) =>
            arena.TryGetComponent<P15Layout>(out var layout) ? layout.dimensions : Dimensions.Original;

        void FoundrySettings(Arena arena)
        {
            using(new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                foundryExpanded=EditorGUILayout.Foldout(foundryExpanded,"铸造场设置",true,EditorStyles.foldoutHeader);
                if(!foundryExpanded)return;
                EditorGUILayout.HelpBox("单位为米。直径按相对井壁的内侧净距计算。确认输入后更新白模，Ctrl+Z 撤销，Ctrl+S 保存并同步至修普诺斯港。",MessageType.None);
                var d=ReadLayout(arena);
                EditorGUI.BeginChangeCheck();
                d.diameter=EditorGUILayout.DelayedFloatField("战斗场地直径",d.diameter);
                d.height=EditorGUILayout.DelayedFloatField("井壁高度",d.height);
                d.spawnRadius=EditorGUILayout.DelayedFloatField("玩家出生点距离",d.spawnRadius);
                d.ringRadius=EditorGUILayout.DelayedFloatField("地面装饰外环半径",d.ringRadius);
                EditorGUILayout.Space(3);
                d.count=EditorGUILayout.DelayedIntField("掩体数量（0～16）",d.count);
                using(new EditorGUI.DisabledScope(d.count==0))
                {
                    d.coverRadius=EditorGUILayout.DelayedFloatField("掩体距场地中心",d.coverRadius);
                    d.coverSize.x=EditorGUILayout.DelayedFloatField("掩体宽度",d.coverSize.x);
                    d.coverSize.y=EditorGUILayout.DelayedFloatField("掩体高度",d.coverSize.y);
                    d.coverSize.z=EditorGUILayout.DelayedFloatField("掩体厚度",d.coverSize.z);
                }
                bool changed=EditorGUI.EndChangeCheck();
                using(new EditorGUILayout.HorizontalScope())
                {
                    if(GUILayout.Button("查看全场"))
                        SceneView.lastActiveSceneView?.LookAt(Vector3.up*d.height*.4f,
                            Quaternion.Euler(65,0,0),Mathf.Max(d.Radius*1.35f,d.height),false);
                    if(GUILayout.Button("选中炉体"))
                    {
                        var boss=BabbageEditor.FindFurnace(arena.gameObject.scene);
                        if(boss)
                        {
                            Selection.activeGameObject=boss.gameObject;
                            SceneView.lastActiveSceneView?.FrameSelected();
                        }
                    }
                    if(GUILayout.Button("恢复初始尺寸与数量")){d=Dimensions.Original;changed=true;}
                }
                if(changed)
                {
                    string issue=ApplyFoundryLayout(arena,d);
                    if(issue!=null)EditorUtility.DisplayDialog("铸造场设置",issue,"知道了");
                    d=ReadLayout(arena);
                }
                EditorGUILayout.HelpBox("炉体白模与实机等大。用「选中炉体」移动或旋转整个首领，保持缩放为 1。直径最小 22 米，调整时同步移动掩体、补给站、出生点和外环。修改数量会重新排列掩体。",MessageType.None);
                if(d.Radius>18)
                    EditorGUILayout.HelpBox("场地扩大后，部分边缘可能超出逻辑强力场射程。首领与战斗数值保持不变。",MessageType.Info);
                if(d.count>0 && (d.coverRadius-d.coverSize.z*.5f)*
                    Mathf.Sin(45*Mathf.Deg2Rad/Mathf.Ceil(d.count/4f))<d.coverSize.x*.5f+2)
                    EditorGUILayout.HelpBox("掩体间距较小，请检查玩家入口、补给站和第四阶段平台附近的通道。",MessageType.Warning);
            }
        }

        static Dimensions Fit(Dimensions old,Dimensions d)
        {
            // Reserve space around the 6 m plinth for the player and cover.
            d.diameter=Mathf.Max(22,d.diameter);
            d.height=Mathf.Max(1,d.height);
            d.count=Mathf.Clamp(d.count,0,P15Layout.MaxCovers);
            d.coverSize.x=Mathf.Clamp(d.coverSize.x,.3f,d.Radius);
            d.coverSize.y=Mathf.Max(.3f,d.coverSize.y);
            d.coverSize.z=Mathf.Clamp(d.coverSize.z,.3f,d.Radius-8);
            if(d.diameter!=old.diameter && !d.Equals(Dimensions.Original))
            {
                float ratio=d.diameter/old.diameter;
                if(d.coverRadius==old.coverRadius)d.coverRadius*=ratio;
                if(d.spawnRadius==old.spawnRadius)d.spawnRadius*=ratio;
                if(d.ringRadius==old.ringRadius)d.ringRadius*=ratio;
            }
            d.coverRadius=Mathf.Clamp(d.coverRadius,7+d.coverSize.z*.5f,d.Radius-1-d.coverSize.z*.5f);
            d.spawnRadius=Mathf.Clamp(d.spawnRadius,6.8f,d.Radius-1.25f);
            d.ringRadius=Mathf.Clamp(d.ringRadius,7.2f,d.Radius-.55f);
            return d;
        }

        static Vector3 Flat(Vector3 p)=>new Vector3(p.x,0,p.z);

        // Cache associations once. A cap or a stripe is a sibling of its cover in the original scene.
        static Cover[] MatchCovers(GameObject[] roots)
        {
            var caps=roots.Where(g=>g.name=="掩体端帽").Select(g=>g.transform).ToList();
            var stripes=roots.Where(g=>g.name=="掩体识别带").Select(g=>g.transform).ToList();
            Transform TakeNearest(List<Transform> pieces,Transform body)
            {
                var part=pieces.OrderBy(p=>Flat(p.position-body.position).sqrMagnitude).FirstOrDefault();
                if(part)pieces.Remove(part);
                return part;
            }
            return roots.Where(g=>g.name.StartsWith("导弹截击掩体 ",StringComparison.Ordinal))
                .OrderBy(g=>g.name,StringComparer.Ordinal).Select(g=>new Cover {
                    body=g.transform,cap=TakeNearest(caps,g.transform),stripe=TakeNearest(stripes,g.transform)
                }).ToArray();
        }

        static Transform CopyPart(Transform source,string label)
        {
            if(!source)return null;
            var clone=Instantiate(source.gameObject);
            clone.name=label;
            Undo.RegisterCreatedObjectUndo(clone,ResizeAction);
            return clone.transform;
        }

        static void SetVisible(Transform part,bool visible)
        {
            if(!part || part.gameObject.activeSelf==visible)return;
            Undo.RecordObject(part.gameObject,ResizeAction);
            part.gameObject.SetActive(visible);
        }

        static Cover[] ArrangeCovers(Cover[] current,Dimensions old,Dimensions d)
        {
            var groups=current.Where(c=>c.body).ToList();
            var sample=groups[0];
            while(groups.Count<d.count)
                groups.Add(new Cover {
                    body=CopyPart(sample.body,"导弹截击掩体 "+(groups.Count+1)),
                    cap=CopyPart(sample.cap,"掩体端帽"),
                    stripe=CopyPart(sample.stripe,"掩体识别带")
                });
            for(int i=0;i<groups.Count;i++)
            {
                var c=groups[i];
                if(old.count!=d.count)
                {
                    SetVisible(c.body,i<d.count);
                    SetVisible(c.cap,i<d.count);
                    SetVisible(c.stripe,i<d.count);
                }
                if(i>=d.count)continue;
                var rotation=c.body.rotation;
                var p=Flat(c.body.position);
                if(old.count!=d.count)
                {
                    // Leave the axes open for the player and supplies.
                    int quadrant=i%4;
                    if(d.count%4==2 && quadrant is 1 or 2)quadrant=3-quadrant;
                    int slots=1+(d.count-1-i%4)/4;
                    rotation=Quaternion.Euler(0,90*(quadrant+(i/4+.5f)/slots),0);
                    p=rotation*Vector3.forward*d.coverRadius;
                }
                else if(old.coverRadius!=d.coverRadius)p=p.normalized*d.coverRadius;
                var size=d.coverSize;
                void Place(Transform part,float y,float depth,Vector3 scale)
                {
                    if(!part)return;
                    Undo.RecordObject(part,ResizeAction);
                    part.SetPositionAndRotation(p+Vector3.up*y+rotation*Vector3.forward*depth,rotation);
                    part.localScale=scale;
                }
                Place(c.body,size.y*.5f,0,size);
                Place(c.cap,size.y-.01f,0,new Vector3(size.x+.15f,.16f,size.z+.15f));
                Place(c.stripe,size.y*(2.02f/3.16f),-size.z*.5f-.04f,new Vector3(size.x-.2f,.11f,.07f));
            }
            return groups.ToArray();
        }

        static void ResizeWhitebox(GameObject obj,Dimensions old,Dimensions d)
        {
            var t=obj.transform;
            var p=t.position;
            var s=t.localScale;
            float ratio=(d.Radius+.26f)/(old.Radius+.26f);
            float height=d.height/old.height;
            bool resize=old.diameter!=d.diameter;
            string label=obj.name;
            void Radial(float distance)
            {
                var dir=Flat(p).normalized;
                if(dir==Vector3.zero)dir=Vector3.forward;
                p=dir*distance+Vector3.up*p.y;
            }
            if(label=="铸造井底板" && resize)
            {
                s.x*=ratio;s.z*=ratio;
            }
            else if((resize || height!=1) && label.StartsWith("井壁 ",StringComparison.Ordinal))
            {
                p.x*=ratio;p.z*=ratio;
                p.y+=s.y*(height-1)*.5f;
                s.x*=ratio;s.y*=height;
            }
            else if((resize || height!=1) && label is "铸钢立筋" or "上沿钢梁" or "井壁安全线")
            {
                if(resize)Radial(Flat(p).magnitude+(d.Radius-old.Radius)*(label=="铸钢立筋" ? 1/Mathf.Cos(15*Mathf.Deg2Rad) : 1));
                if(label=="铸钢立筋"){p.y+=s.y*(height-1)*.5f;s.y*=height;}
                else {s.x*=ratio;p.y=label=="上沿钢梁" ? p.y+d.height-old.height : p.y*height;}
            }
            else if(resize && label is "入口补给站" or "对侧补给站")
            {
                p.z*=d.Radius/old.Radius;
            }
            else if(d.spawnRadius!=old.spawnRadius && obj.TryGetComponent<ArenaObject>(out var entry) && entry.类型==Role.出生点)
            {
                Radial(d.spawnRadius);
            }
            else if(d.ringRadius!=old.ringRadius && label is "地面环带" or "径向刻度")
            {
                // The old outer band was a smaller proxy than its in-game counterpart.
                // Place it at the actual requested radius, leaving the inner boss marks alone.
                float distance=Flat(p).magnitude;
                if(distance<4)return;
                if(label=="地面环带")
                {
                    s.x*=d.ringRadius/distance;
                    Radial(d.ringRadius);
                }
                else if(distance>old.ringRadius*.83f)Radial(d.ringRadius-.22f);
                else Radial(distance*d.ringRadius/old.ringRadius);
            }
            else return;
            Undo.RecordObject(t,ResizeAction);
            t.position=p;t.localScale=s;
        }

        internal static string ApplyFoundryLayout(Arena arena,Dimensions requested)
        {
            if(!arena || EditorApplication.isPlayingOrWillChangePlaymode ||
               arena.gameObject.scene.path!=P15Layout.ScenePath ||
               arena.gameObject.scene!=UnityEngine.SceneManagement.SceneManager.GetActiveScene())
                return "请在编辑模式打开叹息之柱独立关。";
            var old=ReadLayout(arena);
            var d=Fit(old,requested);
            if(old.Equals(d))return null;
            var scene=arena.gameObject.scene;
            var roots=scene.GetRootGameObjects();
            var layout=arena.GetComponent<P15Layout>();
            bool coversChanged=old.count!=d.count || old.coverRadius!=d.coverRadius || old.coverSize!=d.coverSize;
            var groups=layout ? layout.covers : MatchCovers(roots);
            if(coversChanged && d.count>0 && !groups.Any(g=>g.body))
                return "场景中找不到可用的导弹截击掩体白模。";
            Undo.IncrementCurrentGroup();
            int group=Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(ResizeAction);
            try
            {
                // Redo must recreate every part before restoring the references on the layout.
                if(coversChanged && groups.Any(g=>g.body))groups=ArrangeCovers(groups,old,d);
                if(!layout)layout=Undo.AddComponent<P15Layout>(arena.gameObject);
                Undo.RegisterCompleteObjectUndo(layout,ResizeAction);
                layout.dimensions=d;
                layout.covers=groups;
                foreach(var root in roots)ResizeWhitebox(root,old,d);
                EditorSceneManager.MarkSceneDirty(scene);
                Undo.FlushUndoRecordObjects();
                Undo.CollapseUndoOperations(group);
                SceneView.RepaintAll();
                return null;
            }
            catch
            {
                Undo.RevertAllDownToGroup(group);
                throw;
            }
        }
    }
}
