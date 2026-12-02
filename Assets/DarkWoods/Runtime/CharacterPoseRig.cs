using System;
using System.Linq;
using UnityEngine;
namespace DarkWoods
{
    // This post-animation pass uses the imported mannequin's own bone lengths.
    [DefaultExecutionOrder(100)]
    public class CharacterPoseRig : MonoBehaviour
    {
        [Serializable] public class Limb { public Transform proximal,middle,end; [NonSerialized]public Vector3 pole; }
        public Limb 左腿,右腿,左臂,右臂;public Transform 左手目标,右手目标,头部;[Range(0,1)]public float 脚底贴地=.8f;
        public void Bind(){
            var nodes=GetComponentsInChildren<Transform>(true);
            Transform FindBone(string name)=>nodes.FirstOrDefault(t=>t.name==name);
            Limb Chain(string a,string b,string c)=>new Limb{proximal=FindBone(a),middle=FindBone(b),end=FindBone(c)};
            左腿=Chain("thigh_l","calf_l","foot_l");右腿=Chain("thigh_r","calf_r","foot_r");
            左臂=Chain("upperarm_l","lowerarm_l","hand_l");右臂=Chain("upperarm_r","lowerarm_r","hand_r");头部=FindBone("head");
        }
        void Awake(){if(左腿==null||!左腿.end)Bind();}
        static void Solve(Limb l,Vector3 goal,float weight){
            if(l==null||!l.proximal||!l.middle||!l.end)return;
            var a=l.proximal.position;var b=l.middle.position;var c=l.end.position;goal=Vector3.Lerp(c,goal,weight);
            float first=(a-b).magnitude,second=(b-c).magnitude;if(first<.0001f||second<.0001f)return;
            var axis=goal-a;if(axis.sqrMagnitude<.00001f)return;float length=Mathf.Clamp(axis.magnitude,Mathf.Abs(first-second)+.0001f,first+second-.0001f);axis.Normalize();
            var bend=Vector3.ProjectOnPlane(b-a,axis);if(bend.sqrMagnitude>.00001f)l.pole=bend.normalized;else if(l.pole.sqrMagnitude<.1f)return;
            float x=(first*first-second*second+length*length)/(2*length);var knee=a+axis*x+l.pole*Mathf.Sqrt(Mathf.Max(0,first*first-x*x));
            l.proximal.rotation=Quaternion.FromToRotation(b-a,knee-a)*l.proximal.rotation;
            l.middle.rotation=Quaternion.FromToRotation(l.end.position-l.middle.position,goal-l.middle.position)*l.middle.rotation;
        }
        void Plant(Limb l){
            if(l?.end==null)return;var foot=l.end.position;if(Physics.Raycast(foot+Vector3.up*.25f,Vector3.down,out var ground,.52f,-1,QueryTriggerInteraction.Ignore)&&!ground.transform.IsChildOf(transform))Solve(l,ground.point+Vector3.up*.07f,脚底贴地);
        }
        void LateUpdate(){if(脚底贴地>0){Plant(左腿);Plant(右腿);}if(左手目标)Solve(左臂,左手目标.position,1);if(右手目标)Solve(右臂,右手目标.position,1);}
    }
}
