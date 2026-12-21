using UnityEngine;

namespace DarkWoods
{
    public static class PortArt
    {
        public static Transform Instantiate(string code, Transform parent)
        {
            var source = Resources.Load<GameObject>("PortArt/" + code);
            if (!source) { Debug.LogError("未找到模型 PortArt/" + code); return null; }
            var t = Object.Instantiate(source, parent, false).transform;
            t.name = code;
            t.localPosition = Vector3.zero;
            t.localRotation = Quaternion.identity;
            return t;
        }
    }
}
