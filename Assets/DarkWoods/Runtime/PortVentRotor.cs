using UnityEngine;

namespace DarkWoods
{
    [DisallowMultipleComponent, AddComponentMenu("黑暗森林/修普诺斯港/回风机叶轮")]
    public sealed class PortVentRotor : MonoBehaviour
    {
        [Tooltip("绕叶轮局部前轴旋转。设为 0 时停机。"), Range(-24,24)]
        public float 每分钟转数 = 7.25f;

        Quaternion rest;
        float phase;

        void Awake() => rest = transform.localRotation;

        void Update()
        {
            if (每分钟转数 == 0 || Time.deltaTime <= 0) return;
            phase = Mathf.Repeat(phase + 每分钟转数 * 6f * Time.deltaTime, 360);
            transform.localRotation = rest * Quaternion.AngleAxis(phase, Vector3.forward);
        }
    }
}
