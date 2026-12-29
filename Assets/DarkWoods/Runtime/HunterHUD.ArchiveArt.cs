using UnityEngine;
using UnityEngine.UIElements;

namespace DarkWoods
{
    public partial class HunterHUD
    {
        static void DrawArchive(MeshGenerationContext ctx, Rect r, string id)
        {
            var p = ctx.painter2D;
            float s = Mathf.Min(r.width / 300, r.height / 420);
            Vector2 V(float x, float y) => r.center + new Vector2(x, y) * s;
            Color fog = EndflowerUI.Ivory, ink = EndflowerUI.Ink;
            Color signal = new Color(0.84f, 0.79f, 0.68f);
            void Line(float x, float y, float u, float v, Color c, float w = 1) => Stroke(p, V(x, y), V(u, v), c, s * w);
            void Face(Color c, params float[] pts)
            {
                p.fillColor = c; p.BeginPath(); p.MoveTo(V(pts[0], pts[1]));
                for (int i = 2; i < pts.Length; i += 2) p.LineTo(V(pts[i], pts[i + 1]));
                p.ClosePath(); p.Fill();
            }
            void Circle(float x, float y, float size, Color c, bool fill = false) => Polygon(p, V(x, y), s * size, 64, c, 1.3f * s, fill);
            for (int i = -6; i <= 6; i++) Line(i * 20, -189, i * 20, 189, Alpha(fog, .10f));
            for (int i = -9; i <= 9; i++) Line(-129, i * 20, 129, i * 20, Alpha(fog, .10f));
            Circle(0, -34, 110, signal); Circle(0, -34, 93, signal, true);
            for (int i = -3; i <= 3; i++) Line(-107 + i * 5, -163, -96 + i * 5, -177, signal, 2);
            if (id == "sonny" || id == "nyx")
            {
                bool a = id == "sonny";
                for (int i = 0; i < 6; i++) Circle(0, -34, 83 - i * 9, ink);
                Face(ink, -119, -34, 0, -77, 119, -34, 0, 9);
                Circle(0, -34, 35, fog, true); Circle(0, -34, 24, ink, true); Circle(0, -34, 9, signal, true);
                for (int i = -9; i <= 9; i++)
                {
                    float z = 11 + 19 * Mathf.Abs(Mathf.Sin(i * 1.57f)) + (a ? 8 : 40);
                    Line(i * 10, 112 - z, i * 10, 112 + z, i % 3 == 0 ? signal : fog, 3);
                }
                if (!a) for (int i = -1; i <= 1; i++) Line(30 * i, 3, 30 * i, 58, ink, 3);
            }
            else if (id == "babbage")
            {
                // 差分机的轮系、炉心和穿孔纸带。
                void Gear(float x, float y, float radius, int teeth)
                {
                    for (int i = 0; i < teeth; ++i)
                    {
                        float a = i * 2 * Mathf.PI / teeth;
                        float u = Mathf.Cos(a), v = Mathf.Sin(a);
                        Line(x + u * radius * .81f, y + v * radius * .81f, x + u * radius, y + v * radius, ink, radius * .16f);
                    }
                    Circle(x, y, radius * .88f, ink, true);
                    Circle(x, y, radius * .7f, signal);
                    Circle(x, y, radius * .46f, signal, true);
                    Circle(x, y, radius * .26f, ink, true);
                    Circle(x, y, radius * .12f, fog, true);
                }
                Gear(-31, -42, 56, 16);
                Gear(44, -75, 32, 11);
                Gear(35, -4, 25, 10);
                for (int i = -3; i <= 3; ++i)
                {
                    float x = i * 27;
                    Line(x, 51, x, 142, fog, 18);
                    for (int j = 0; j < 7; ++j)
                        Line(x - 8, 56 + j * 13, x + ((i * i + j) % 3 == 0 ? 3 : 8), 56 + j * 13, ink, 6);
                }
                Line(-106, 40, 106, 40, ink, 9);
                Line(-106, 151, 106, 151, signal, 3);
            }
            else if (id == "hermes")
            {
                // 以信号灯为神使权杖，双翼下方是收束的十字路口。
                for (int side = -1; side <= 1; side += 2)
                {
                    for (int i = 0; i < 5; ++i)
                    {
                        float x = side * (119 - i * 14), y = -101 + i * 19;
                        Face(ink, side * 26, y + 27, x, y, x - side * 12, y + 17, side * 26, y + 41);
                        Line(side * 35, 72 + 15 * i, side * (54 + 14 * i), 72 + 15 * i, fog, 4 + i);
                    }
                    Line(side * 9, 38, side * 36, 153, signal, 2);
                }
                Face(ink, -22,-104, 22,-104, 22,18, 0,39, -22,18);
                for (int i = -1; i <= 1; i++) Circle(0, -43 + 36 * i, 12, fog, i == 0);
                Line(0, 35, 0, 151, fog, 3);
            }
            else if (id == "leviathan")
            {
                // 独眼、分段装甲与跃出海面的尾鳍。
                Face(ink, -121,-35, -101,-68, -62,-84, -8,-80, 44,-49, 78,-51,
                    89,-75, 88,-100, 66,-112, 54,-141, 94,-123, 103,-108,
                    123,-129, 134,-142, 129,-108, 105,-90, 103,-48,
                    81,-16, 30,11, -38,22, -98,9);
                Face(ink, -18,2, 58,80, 16,66, -40,14);
                Circle(-67,-43,17, signal); Circle(-67,-43,10, fog, true); Circle(-64,-46,6,ink,true);
                Line(-113,-25,-45,-9,signal,2);
                for (int i = 0; i < 5; ++i) Line(-29 + 15*i,-70 + i*6,-13 + i*14,-3 - 2*i,signal,2);
                for (int i = 0; i < 6; ++i)
                {
                    float span = 115 - i * 12, y = 88 + i * 12;
                    Line(-span, y, span, y, signal, i == 0 ? 4 : 1);
                    Line(-55 + 18 * i, y, -30 + 18 * i, y, ink, 5);
                }
            }
            else
            {
                for (int i = 0; i < 12; i++)
                {
                    float x = -120 + i * 20, y = 44 + 49 * Mathf.Sin(i * 2.8f);
                    Face(ink, x, y, x + 18, y, x + 18, 94, x, 94);
                    for (int j = 0; j < 3; j++) Line(x + 3, y + j * 6 + 4, x + 13, y + j * 6 + 4, fog);
                }
                if (id == "vault")
                {
                    Face(fog, -133, 97, -32, -53, 10, 0, 51, -31, 135, 97);
                    Face(ink, -13, 97, 0, 4, 75, 97); Face(signal, -32, 96, -12, 34, 29, 96);
                    Line(-4, 95, -4, 74, ink, 12);
                }
                if (id == "tower")
                {
                    Face(ink, -34, 110, -11, -119, 0, -181, 12, -91, 44, 110);
                    for (int i = 0; i < 8; i++) Line(-20, 14 * i - 57, 21, 14 * i - 57, ink, 6);
                    Line(-1, -103, -1, 63, signal, 4); Circle(0, -117, 23, fog);
                }
                if (id == "port")
                {
                    Line(-70, -91, -70, 64, ink, 9); Line(-106, -67, 55, -67, ink, 9);
                    Line(-70, -91, 52, -67, ink, 2); Line(35, -67, 35, -11, ink, 2);
                    Line(11, -10, 59, -10, ink, 16); Face(fog, -90, 67, 110, 67, 83, 103, -68, 103);
                }
                for (int i = 0; i < 8; i++) Line(-110 + i * 8, 115 + i * 6, 110 - i * 8, 115 + i * 6, i % 3 == 0 ? signal : fog);
            }
            for (int i = 0; i < 36; i++) Line(27 + i * 2.75f, 181, 27 + i * 2.75f, 194, (i % 7 == 0) ? signal : fog, i % 4 == 1 ? 2 : .7f);
        }
    }
}
