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
            Color signal = id == "zero" ? EndflowerUI.PolarBlue
                : id == "one" ? EndflowerUI.PolarRed
                : new Color(0.84f, 0.79f, 0.68f);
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
            else if (id == "blade" || id == "zero" || id == "one")
            {
                if (id == "blade")
                {
                    Face(fog, 65, -168, 55, -51, -26, 87, -52, 71);
                    Face(ink, 65, -168, 34, -52, -41, 78, -49, 74);
                    Line(-75, 54, -4, 100, signal, 9); Line(-42, 84, -98, 173, fog, 21);
                    for (int i = 0; i < 6; i++) Line(-58 - i * 7, 90 + i * 11, -42 - i * 7, 100 + i * 11, ink, 4);
                }
                else
                {
                    Face(ink, -109, -55, 102, -94, 119, -42, 4, -17, -9, 17, -29, 22, -51, 110, -120, 121, -82, -1);
                    Face(fog, -109, -61, 103, -100, 112, -73, -101, -33);
                    for (int i = 0; i < 5; i++) Line(-94 + i * 7, -55, -88 + i * 7, -39, ink, 2);
                    Line(-109, -21, 92, -59, signal, 3); Line(-88, 90, -61, 19, signal, 9);
                    if (id == "zero") Circle(57, 87, 25, fog); else Line(57, 62, 57, 113, fog, 8);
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
