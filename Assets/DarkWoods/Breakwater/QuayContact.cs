using UnityEngine;
using UnityEngine.Rendering;

namespace DarkWoods
{
    // Render-only registration. No scene component or material clone, no baked shadows under the drivable cars.
    internal static class QuayContact
    {
        const int Capacity = 4;
        static readonly int Count = Shader.PropertyToID("_QuayContactCount");
        static readonly int Transforms = Shader.PropertyToID("_QuayWorldToHull");
        static readonly Matrix4x4[] Hulls = new Matrix4x4[Capacity];

#if UNITY_EDITOR
        static TideCar[] previews;

        [UnityEditor.InitializeOnLoadMethod]
        static void Preview()
        {
            UnityEditor.EditorApplication.hierarchyChanged -= Refresh;
            UnityEditor.EditorApplication.hierarchyChanged += Refresh;
            Refresh();
            Install();
        }
        static void Refresh() => previews = null;
#endif
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install()
        {
            RenderPipelineManager.beginCameraRendering -= Bind;
            RenderPipelineManager.beginCameraRendering += Bind;
            Shader.SetGlobalFloat(Count, 0);
        }

        static void Bind(ScriptableRenderContext context, Camera camera)
        {
            int count = 0;
            Vector3 eye = camera.transform.position;
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                previews ??= Object.FindObjectsByType<TideCar>(FindObjectsSortMode.None);
                foreach (TideCar car in previews) Gather(car, eye, ref count);
            }
            else
#endif
            {
                foreach (TideCar car in TideCar.Fleet) Gather(car, eye, ref count);
            }
            Shader.SetGlobalFloat(Count, count);
            if (count > 0) Shader.SetGlobalMatrixArray(Transforms, Hulls);
        }

        static void Gather(TideCar car, Vector3 eye, ref int count)
        {
            if (!car || !car.isActiveAndEnabled || count >= Capacity) return;
            Transform t = car.transform;
            if (t.up.y < .65f || (t.position - eye).sqrMagnitude > 82f*82f) return;
            Hulls[count++] = t.worldToLocalMatrix;
        }
    }

}
