using UnityEngine;
using UnityEngine.Rendering;

namespace DarkWoods
{
    // RGBA channels are baked in the four equipment frames. Local +Y is the floor normal.
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class ServiceContact : MonoBehaviour
    {
        [Tooltip("检修推车、气瓶车、检修梯、空压机，依次对应 RGBA。")]
        public BoxCollider[] supports = new BoxCollider[4];
        public Texture2D visibility;
        const int Capacity = 4;
        static readonly int Map = Shader.PropertyToID("_ServiceVisibility");
        static readonly int Frames = Shader.PropertyToID("_ServiceFrames");
        static readonly int Count = Shader.PropertyToID("_ServiceCount");
        static readonly int Slots = Shader.PropertyToID("_ServiceChannel");
        readonly Matrix4x4[] matrices = new Matrix4x4[Capacity];
        readonly Vector4[] channels = new Vector4[Capacity];
        void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering -= Bind;
            RenderPipelineManager.beginCameraRendering += Bind;
        }
        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= Bind;
            Shader.SetGlobalFloat(Count, 0);
        }
        void Bind(ScriptableRenderContext context, Camera camera)
        {
            int n = 0;
            if (visibility && supports != null)
            {
                var eye = camera.transform.position;
                for (int k = 0; k < Mathf.Min(supports.Length, Capacity); k++)
                {
                    var b = supports[k];
                    if (!b || !b.enabled || !b.gameObject.activeInHierarchy) continue;
                    var tr = b.transform;
                    if (tr.up.y < .95f || (eye-tr.position).sqrMagnitude > 47f*47f) continue;
                    float localFloor = b.center.y - b.size.y * .5f;
                    matrices[n] = Matrix4x4.Translate(new Vector3(0,-localFloor,0)) * tr.worldToLocalMatrix;
                    channels[n] = Vector4.zero;
                    channels[n][k] = 1;
                    n++;
                }
            }
            Shader.SetGlobalFloat(Count, n);
            if (n == 0) return;
            Shader.SetGlobalTexture(Map, visibility);
            Shader.SetGlobalMatrixArray(Frames, matrices);
            Shader.SetGlobalVectorArray(Slots, channels);
        }
    }
}
