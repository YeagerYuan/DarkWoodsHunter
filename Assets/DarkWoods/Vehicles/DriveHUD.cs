using UnityEngine;
using UnityEngine.UIElements;

namespace DarkWoods
{
    public partial class HunterHUD
    {
        VisualElement dash, velocityBar, carBeacon;
        Label roadSpeed, driveGear, driveInfo, drivePrompt, carDistance;
        int previousSpeed = -1;
        float refreshCompass;
        static readonly Color RoadInk = new(.09f, .09f, .082f, .92f), RoadLine = EndflowerUI.Ivory;
        static readonly string[] Directions = { "北", "东北", "东", "东南", "南", "西南", "西", "西北" };

        VisualElement Piece(VisualElement parent, float width, float height, Color color)
        {
            var el = new VisualElement { pickingMode = PickingMode.Ignore }; parent.Add(el);
            el.style.position = Position.Absolute; el.style.width = width; el.style.height = height;
            el.style.backgroundColor = color; return el;
        }
        static Label RoadText(VisualElement parent, string txt, int pixels, float x, float y, float w, float height, Color color, TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            var el = new Label(txt) { pickingMode = PickingMode.Ignore }; parent.Add(el);
            el.style.position = Position.Absolute; el.style.left = x; el.style.top = y; el.style.width = w; el.style.height = height;
            el.style.unityTextAlign = anchor; el.style.fontSize = pixels; el.style.color = color;
            el.style.unityFontStyleAndWeight = FontStyle.Bold; el.style.paddingLeft = el.style.paddingRight = 0;
            return el;
        }
        void BuildDriveUi()
        {
            dash = Piece(root, 286, 108, RoadInk);
            dash.style.left = 34; dash.style.bottom = 32;
            Frame(dash, EndflowerUI.Hairline, 0);
            var tab = Piece(dash, 3, 108, RoadLine); tab.style.left = -7; tab.style.top = -1;
            roadSpeed = RoadText(dash, "000", 46, 17, 5, 115, 64, EndflowerUI.Ivory);
            RoadText(dash, "km/h", 14, 134, 33, 60, 26, EndflowerUI.Stone);
            driveGear = RoadText(dash, "D", 20, 218, 16, 48, 36, EndflowerUI.Ink, TextAnchor.MiddleCenter);
            driveGear.style.backgroundColor = EndflowerUI.Ivory;
            var line = Piece(dash, 248, 3, new Color(.94f, .92f, .87f, .18f)); line.style.left = 18; line.style.top = 67;
            velocityBar = Piece(line, 0, 3, RoadLine);
            driveInfo = RoadText(dash, "", 13, 18, 75, 252, 24, EndflowerUI.IvoryMuted);

            drivePrompt = RoadText(root, "", 15, 0, 0, 440, 38, EndflowerUI.Ivory, TextAnchor.MiddleCenter);
            drivePrompt.style.left = Length.Percent(50); drivePrompt.style.marginLeft = -220;
            drivePrompt.style.top = Length.Percent(68); drivePrompt.style.backgroundColor = RoadInk;
            Frame(drivePrompt, EndflowerUI.HairlineStrong, 0);

            carBeacon = Piece(root, 180, 32, RoadInk);
            Frame(carBeacon, EndflowerUI.Hairline, 0);
            var stripe = Piece(carBeacon, 3, 32, EndflowerUI.Ivory); stripe.style.left = 0;
            carDistance = RoadText(carBeacon, "", 13, 8, 0, 168, 32, EndflowerUI.Ivory, TextAnchor.MiddleCenter);
        }
        bool DriveUi()
        {
            var car = h.Vehicle; var near = h.CarAtDoor; var target = near ? near : h.MarkedCar;
            if (dash == null)
            {
                if (!car && !target) return false;
                BuildDriveUi();
            }
            bool show = !h.HideVehicleUi;
            Show(dash, show && car);
            bool notice = Time.unscaledTime < h.StatusEnd;
            Show(drivePrompt, show && (notice || !car && near || car && car.RearView));
            if (car) drivePrompt.style.top = 152;
            else drivePrompt.style.top = Length.Percent(h.InHarbour ? 33 : 68);
            if (car && car.RearView) drivePrompt.text = "后视影像   /   松开右键返回";
            else if (notice) drivePrompt.text = h.DriveStatus;
            else if (near) drivePrompt.text = "F   /   驾驶  " + near.车型;
            bool mark = show && !car && target && !near;
            if (mark)
            {
                Vector3 p = target.transform.position + Vector3.up * 2.27f;
                var delta = p - h.transform.position;
                var screen = h.eye.WorldToViewportPoint(p);
                float u = screen.x, v = screen.y;
                if (screen.z < .1f) { u = Vector3.Dot(delta, h.transform.right) > 0 ? 1 : 0; v = .5f; }
                u = Mathf.Clamp(u, .113f, .887f); v = Mathf.Clamp(v, .24f, .81f);
                carBeacon.style.left = Length.Percent(100 * u); carBeacon.style.marginLeft = -90;
                carBeacon.style.top = Length.Percent(100 * (1 - v));
                if (Time.unscaledTime > refreshCompass)
                {
                    float dist = delta.magnitude;
                    carDistance.text = target.Arriving ? $"驶近中   {Mathf.RoundToInt(dist)} m"
                        : screen.z < 0 ? $"载具·{(u > .5f ? "右后方" : "左后方")}  {Mathf.RoundToInt(dist)}m"
                        : dist < 5.5f && target.CanBoard ? "绕至侧门按 F 上车"
                        : (dist > 8 ? "G  呼叫" : "载具") + $"   {Mathf.RoundToInt(dist)} m";
                    refreshCompass = Time.unscaledTime + .12f;
                }
            }
            Show(carBeacon, mark);
            if (!car) return false;
            Show(battle, false); Show(wheel, false); Show(bag, false); Show(settings, false);
            int speed = Mathf.RoundToInt(car.Kph);
            if (speed != previousSpeed)
            {
                previousSpeed = speed; roadSpeed.text = speed.ToString("000");
                velocityBar.style.width = Length.Percent(Mathf.Clamp01(car.Kph / car.前进限速) * 100);
            }
            driveGear.text = car.Handbrake ? (speed < 2 ? "P" : "制动") : car.Reverse ? "R" : "D";
            driveGear.style.backgroundColor = car.Handbrake ? EndflowerUI.PolarRed : EndflowerUI.Ivory;
            driveGear.style.color = car.Handbrake ? EndflowerUI.Ivory : EndflowerUI.Ink;
            if (Time.unscaledTime > refreshCompass)
            {
                refreshCompass = Time.unscaledTime + .085f;
                var heading = Directions[Mathf.RoundToInt(car.transform.eulerAngles.y / 45f) % 8];
                driveInfo.text = car.车型 + "   /   " + heading + "   /   " + (car.Lights ? "近光灯" : "灯灭");
            }
            return true;
        }
    }
}
