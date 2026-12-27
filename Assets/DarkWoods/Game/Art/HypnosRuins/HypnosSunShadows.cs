using UnityEngine;

namespace DarkWoods.HypnosRuins
{
    // Unity 不随场景序列化 Light.layerShadowCullDistances。仅接管本关日光的 Default 层。
    [ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(Light))]
    [AddComponentMenu("黑暗森林猎手/修普诺斯港/日光投影距离")]
    public sealed class HypnosSunShadows : MonoBehaviour
    {
        private const int SceneryLayer = 0;
        private const float MaxShadowDistance = 72f;
        private Light source;
        private float previousDistance;

        private void OnEnable()
        {
            Light sun = GetComponent<Light>();
            if (!sun || sun.type != LightType.Directional) return;

            float[] distances = sun.layerShadowCullDistances;
            float current = distances[SceneryLayer];
            if (current > 0f && current <= MaxShadowDistance) return;

            source = sun;
            previousDistance = current;
            distances[SceneryLayer] = MaxShadowDistance;
            sun.layerShadowCullDistances = distances;
        }

        private void OnDisable()
        {
            if (!source) return;
            float[] distances = source.layerShadowCullDistances;
            if (Mathf.Approximately(distances[SceneryLayer], MaxShadowDistance))
            {
                distances[SceneryLayer] = previousDistance;
                source.layerShadowCullDistances = distances;
            }
            source = null;
        }
    }
}
