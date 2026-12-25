using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace DarkWoods
{
    // 入口建筑上的组件：玩家步行进入入口范围后开始过场并加载战斗关卡。
    public sealed class SpecialZoneEntrance : MonoBehaviour
    {
        public SpecialZoneDefinition 定义;
        public Vector3 入口中心 = new Vector3(0, 1.5f, -14f);
        public Vector3 入口尺寸 = new Vector3(7, 3.4f, 3);
        public Transform 返回点;
        public Transform 镜头焦点;
        [Range(12, 80)] public float 镜头半径 = 34;
        [Range(4, 50)] public float 镜头高度 = 16;
        float armedAt, driveHintAt;

        void Awake()
        {
            armedAt = Time.time + 2.5f;
            if (!定义 || GetComponentInChildren<HarbourTask>(true)) return;
            var go = new GameObject("首领任务");
            go.SetActive(false);
            go.transform.SetParent(transform, false);
            var task = go.AddComponent<HarbourTask>();
            task.类型 = HarbourTaskKind.首领;
            task.标题 = string.IsNullOrEmpty(定义.任务标题) ? 定义.名称 : 定义.任务标题;
            task.描述 = 定义.任务描述;
            task.半径 = 30;
            task.任务ID = 定义.Id;
            if (HarbourProgress.IsDone(定义.Id)) task.完成 = true;
            go.SetActive(true);
        }

        void Update()
        {
            if (!定义 || SpecialZoneSession.Busy || Time.time < armedAt) return;
            var h = Hunter.Current;
            if (!h || h.Frozen || h.health <= 0) return;
            var local = transform.InverseTransformPoint(h.transform.position + Vector3.up * .9f) - 入口中心;
            if (Mathf.Abs(local.x) > 入口尺寸.x * .5f || Mathf.Abs(local.y) > 入口尺寸.y * .5f || Mathf.Abs(local.z) > 入口尺寸.z * .5f) return;
            if (h.Driving)
            {
                if (Time.unscaledTime >= driveHintAt) { driveHintAt = Time.unscaledTime + 4f; h.DriveNotice("特殊区域入口：请下车步行进入", 2.6f); }
                return;
            }
            if (string.IsNullOrEmpty(定义.战斗关卡场景)) { h.Notice("此特殊区域尚未绑定战斗关卡"); armedAt = Time.time + 3; return; }
            SpecialZoneSession.Enter(this, h);
        }

        public Vector3 ReturnPosition => 返回点 ? 返回点.position : transform.TransformPoint(入口中心 + new Vector3(0, -1.4f, -5));
        public float ReturnYaw => 返回点 ? 返回点.eulerAngles.y : transform.eulerAngles.y + 180;
        public Vector3 Focus => 镜头焦点 ? 镜头焦点.position : transform.position + Vector3.up * 12;

        void OnDrawGizmos()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(1, .2f, .15f, .8f);
            Gizmos.DrawWireCube(入口中心, 入口尺寸);
            Gizmos.matrix = Matrix4x4.identity;
            Gizmos.color = new Color(.3f, 1f, .45f, .9f);
            Gizmos.DrawWireSphere(ReturnPosition + Vector3.up * .9f, .45f);
        }
    }
}
