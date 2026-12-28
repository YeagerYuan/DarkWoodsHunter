using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace DarkWoods
{
    internal sealed partial class SonnyProjection
    {
        RectTransform projection, skipFilm, retryFilm;
        TextMeshProUGUI filmStatus;
        RawImage screen;
        Material projector;
        SonnyFilm film;
        Transform emitter;
        internal bool Projecting => film != null;

        internal void BeginFilm(bool ammo)
        {
            Stop();
            bot.gameObject.SetActive(true);
            SetVisualVisible(true);
            emitter = bot.Find("Sonny01B/Airframe/Head");
            projection = CanvasAt("Sonny · 教学投影", null);
            screen = Rect(projection, "放映面", 1600, 900).gameObject.AddComponent<RawImage>();
            screen.raycastTarget = false;
            projector = new Material(Resources.Load<Shader>("DarkWoodsUI/SonnyFilm"));
            screen.material = projector;
            filmStatus = Label(projection, "放映状态", 30, 850, 70, EndflowerUI.Ivory);
            filmStatus.rectTransform.anchoredPosition = new Vector2(200, 45);
            skipFilm = Label(projection, "跳过说明", 32, 240, 74, EndflowerUI.Ivory).rectTransform;
            skipFilm.GetComponent<TMP_Text>().text = "跳过说明";
            retryFilm = Label(projection, "重试", 32, 240, 74, EndflowerUI.Ivory).rectTransform;
            retryFilm.GetComponent<TMP_Text>().text = "重试";
            film = new SonnyFilm(projection.gameObject, ammo);
        }

        bool Over(RectTransform rect, Vector2 position) =>
            RectTransformUtility.RectangleContainsScreenPoint(rect, position, camera);

        internal bool AdvanceFilm(bool accept)
        {
            bool retry = false;
            if (accept)
            {
                Vector2? tap = null;
                if (Touchscreen.current is { } touch && touch.primaryTouch.press.wasPressedThisFrame)
                    tap = touch.primaryTouch.position.ReadValue();
                else if (Mouse.current is { } mouse && mouse.leftButton.wasPressedThisFrame)
                    tap = mouse.position.ReadValue();
                if (tap.HasValue && Over(skipFilm, tap.Value)) return true;
                retry = film.Failed && ((tap.HasValue && Over(retryFilm, tap.Value)) ||
                    Keyboard.current?.rKey.wasPressedThisFrame == true);
            }
            return film.Tick(retry);
        }

        internal void SuspendFilm() => film?.Suspend();

        // 逐级收近整组投影，连同屏幕四角、两翼及光路一起检查，保持视角大小不变。
        float FilmDepth(float units)
        {
            var eye = camera.transform;
            float depth = 1.32f;
            float min = Mathf.Max(.10f, camera.nearClipPlane * 2.5f);
            while (depth > min)
            {
                var center = eye.position + eye.forward * (.71f * depth);
                var half = new Vector3(800 * units, 435 * units, .71f) * depth;
                int count = Physics.OverlapBoxNonAlloc(center, half, wingProbe, eye.rotation,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                bool clear = count < wingProbe.Length;
                for (int i = 0; i < count && clear; i++)
                    clear = wingProbe[i].transform.IsChildOf(hunter.transform);
                if (clear) return depth;
                depth *= .72f;
            }
            return min;
        }

        void PositionFilm()
        {
            var eye = camera.transform;
            float height = Mathf.Max(900, 1600 / camera.aspect);
            float units = Frustum(1) / height;
            float depth = FilmDepth(units);
            float scale = depth * units;
            projection.SetPositionAndRotation(eye.position + eye.forward * depth, eye.rotation);
            projection.localScale = Vector3.one * scale;
            float t = Time.unscaledTime;
            var perch = new Vector3(-517 + 5 * Mathf.Sin(t * 1.6f), 40 + 15 * Mathf.Sin(t * 2.7f), 0);
            bot.SetPositionAndRotation(projection.TransformPoint(perch), eye.rotation * Quaternion.Euler(-8, 87, 0));
            bot.localScale = Vector3.one * (366 * scale);
            var source = emitter ? emitter.TransformPoint(0, .014f, .105f) : bot.position;
            var p = camera.WorldToViewportPoint(source);
            var filmTexture = film.Picture;
            screen.texture = filmTexture ? filmTexture : Texture2D.blackTexture;
            projector.SetVector("_Source", new Vector4((p.x - .5f) * height * camera.aspect,
                (p.y - .5f) * height, t, film.Progress));
            projector.SetFloat("_Ready", filmTexture ? 1 : 0);
            filmStatus.text = film.Failed ? "视频暂时无法播放" : "正在准备…";
            filmStatus.gameObject.SetActive(!filmTexture);
            skipFilm.anchoredPosition = new Vector2(film.Failed ? 343 : 200, -347);
            retryFilm.anchoredPosition = new Vector2(57, -347);
            retryFilm.gameObject.SetActive(film.Failed);
            Vector2 at = Mouse.current?.position.ReadValue() ?? Vector2.zero;
            projector.SetVector("_Buttons", new Vector4(skipFilm.anchoredPosition.x, Over(skipFilm, at) ? 1 : 0,
                film.Failed ? 1 : 0, film.Failed && Over(retryFilm, at) ? 1 : 0));
        }

        internal void EndFilm()
        {
            film?.Dispose();
            film = null;
            if (projection)
            {
                projection.gameObject.SetActive(false);
                Object.Destroy(projection.gameObject);
            }
            if (projector) Object.Destroy(projector);
            if (bot) bot.localScale = Vector3.one;
            velocity = paperVelocity = Vector3.zero;
            placed = false;
        }
    }
}
