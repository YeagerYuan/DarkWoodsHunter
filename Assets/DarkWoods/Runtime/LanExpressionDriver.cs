using UnityEngine;

namespace DarkWoods
{
    // 驱动新版「兰」面部表情形态键（自然随机眨眼），仅在第三人称模型显示时运行。
    public sealed class LanExpressionDriver : MonoBehaviour
    {
        SkinnedMeshRenderer expr;
        int blinkL = -1, blinkR = -1;
        float nextBlink, blinkT = -1f;

        void Awake()
        {
            foreach (var smr in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!smr.sharedMesh || smr.sharedMesh.blendShapeCount == 0) continue;
                int l = smr.sharedMesh.GetBlendShapeIndex("Blink.L");
                int r = smr.sharedMesh.GetBlendShapeIndex("Blink.R");
                if (l >= 0 || r >= 0) { expr = smr; blinkL = l; blinkR = r; break; }
            }
            nextBlink = Time.time + Random.Range(2.2f, 4.8f);
        }

        void LateUpdate()
        {
            if (!expr || !expr.enabled) return;
            if (blinkT < 0f)
            {
                if (Time.time < nextBlink) return;
                blinkT = 0f;
            }
            blinkT += Time.deltaTime / 0.16f;
            float w = blinkT >= 1f ? 0f : Mathf.Sin(blinkT * Mathf.PI) * 100f;
            if (blinkL >= 0) expr.SetBlendShapeWeight(blinkL, w);
            if (blinkR >= 0) expr.SetBlendShapeWeight(blinkR, w);
            if (blinkT >= 1f)
            {
                blinkT = -1f;
                nextBlink = Time.time + Random.Range(2.6f, 5.5f);
            }
        }
    }
}
