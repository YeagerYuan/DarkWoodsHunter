using UnityEngine;

namespace DarkWoods
{
    // 灰潮港城区网格：道路中线每 80 m 一条（x、z 均为 -320…320），8×8 个街区夹在道路之间。
    public static class HarbourGrid
    {
        public const float Origin = -320f;
        public const float Cell = 80f;
        // 支路保持原通行宽度。东西、南北大道共用同一条断面定义。
        public const float RoadHalf = 5.5f;
        public static AvenueLayout Layout => HarbourRoadSettings.Layout;
        public static bool IsAvenue(float center) => Mathf.Abs(center) < .01f;
        // east=true 表示道路沿 X 方向，路宽在 Z 轴上度量。
        public static float HalfWidth(float center, bool east) => IsAvenue(center) ? Layout.Along(east).Half : RoadHalf;
        public static int LaneCount(float center, bool east) => IsAvenue(center) ? Layout.Along(east).EachWay : 1;
        public static float LaneCenter(float center, bool east, int lane = -1) =>
            IsAvenue(center) ? Layout.Along(east).Center(lane) : 2.35f;
        public static float PlotMin(int i, bool alongX) => Line(i) + HalfWidth(Line(i), !alongX);
        public static float PlotMax(int i, bool alongX) => Line(i+1) - HalfWidth(Line(i+1), !alongX);
        public static Rect Plot(int col, int row) => Rect.MinMaxRect(PlotMin(col,true), PlotMin(row,false), PlotMax(col,true), PlotMax(row,false));
        public const int Blocks = 8;
        public const float Max = Origin + Blocks * Cell;
        public const float Extent = 325.5f;

        public static float Line(int index) => Origin + Cell * index;
        public static Vector3 BlockCenter(int col, int row) => new Vector3(Origin + Cell * (col + .5f), 0, Origin + Cell * (row + .5f));
        public static string Key(int col, int row) => $"{(char)('A' + col)}{row + 1}";
        public static string Label(int col, int row) => "街区 " + Key(col, row);

        public static bool Valid(int col, int row) => col >= 0 && row >= 0 && col < Blocks && row < Blocks;

        // 位置落在哪个街区的地块（含人行道，不含车行道）。
        public static bool TryBlock(Vector3 p, out int col, out int row, float margin = 0)
        {
            col = Mathf.FloorToInt((p.x - Origin) / Cell);
            row = Mathf.FloorToInt((p.z - Origin) / Cell);
            if (!Valid(col, row)) return false;
            var plot = Plot(col, row);
            return p.x >= plot.xMin - margin && p.x <= plot.xMax + margin
                && p.z >= plot.yMin - margin && p.z <= plot.yMax + margin;
        }

        public static bool InCity(Vector3 p, float margin = 0) => Mathf.Abs(p.x) <= Extent + margin && Mathf.Abs(p.z) <= Extent + margin;

        static float NearestLine(float v) => Mathf.Clamp(Mathf.Round((v - Origin) / Cell), 0, Blocks) * Cell + Origin;

        // 车行道判定：离最近道路中线不超过半幅路宽。
        public static bool OnRoad(Vector3 p, float margin = 0)
        {
            if (!InCity(p, margin)) return false;
            float lx = NearestLine(p.x), lz = NearestLine(p.z);
            return Mathf.Abs(p.x-lx) <= HalfWidth(lx,false) + margin || Mathf.Abs(p.z-lz) <= HalfWidth(lz,true) + margin;
        }

        public static Vector3 NearestRoadPoint(Vector3 p)
        {
            float lx = NearestLine(p.x), lz = NearestLine(p.z);
            var onVertical = new Vector3(lx, p.y, Mathf.Clamp(p.z, Origin, -Origin));
            var onHorizontal = new Vector3(Mathf.Clamp(p.x, Origin, -Origin), p.y, lz);
            // 主路外侧车道接近支路时，优先吸附实际占用的路幅。
            bool vertical = Mathf.Abs(p.x-lx) <= HalfWidth(lx,false), horizontal = Mathf.Abs(p.z-lz) <= HalfWidth(lz,true);
            if (vertical != horizontal) return vertical ? onVertical : onHorizontal;
            return (onVertical - p).sqrMagnitude <= (onHorizontal - p).sqrMagnitude ? onVertical : onHorizontal;
        }
    }
}
