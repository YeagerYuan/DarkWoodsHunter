using System;
using UnityEngine;

namespace DarkWoods
{
    [Serializable]
    public struct AvenueSection
    {
        public int lanes;
        public float laneWidth;
        public float pavement;
        public bool median;
        public int EachWay => lanes / 2;
        public float Island => median ? .6f : 0;
        public float Half => EachWay * laneWidth + Island;
        public static AvenueSection Standard => new() { lanes=6, laneWidth=3.2f, pavement=3 };
        public bool Valid => lanes >= 2 && lanes <= 10 && lanes % 2 == 0 &&
            laneWidth >= 3 && laneWidth <= 3.75f && pavement >= 2.4f && pavement <= 5;
        public float Center(int lane=-1)
        {
            if (lane < 0) lane = (EachWay - 1) / 2;
            return Island + (Mathf.Clamp(lane, 0, EachWay-1)+.5f) * laneWidth;
        }

        // Piecewise monotone stationing: pavement edges follow the curb, the next street stays put.
        public const float ReferenceHalf = 9.6f, ReferenceWalk = 3, Limit = 36;
        public float Map(float v, bool inverse = false)
        {
            float d = Mathf.Abs(v);
            if (d >= Limit || (Half == ReferenceHalf && pavement == ReferenceWalk)) return v;
            float a = ReferenceHalf, b = a+ReferenceWalk, x=Half, y=x+pavement;
            if (inverse) { (a,x)=(x,a); (b,y)=(y,b); }
            float magnitude = d<=a ? d*x/a : d<=b ? x+(d-a)*(y-x)/(b-a) : y+(d-b)*(Limit-y)/(Limit-b);
            return Mathf.Sign(v)*magnitude;
        }
    }

    [Serializable]
    public struct AvenueLayout
    {
        public AvenueSection eastWest, northSouth;
        public static AvenueLayout Standard => new() { eastWest=AvenueSection.Standard, northSouth=AvenueSection.Standard };
        public bool Valid => eastWest.Valid && northSouth.Valid;
        public AvenueSection Along(bool east) => east ? eastWest : northSouth;
        public Vector3 Map(Vector3 p, bool inverse=false)
        {
            if (Mathf.Max(Mathf.Abs(p.x),Mathf.Abs(p.z)) > 325.81f) return p;
            return new Vector3(northSouth.Map(p.x,inverse),p.y,eastWest.Map(p.z,inverse));
        }
        public Vector3 Entry => Map(new Vector3(-11.53f,.19f,-11.02f));
        public Vector3 Car => new(-northSouth.Center(northSouth.EachWay-1),.073f,-eastWest.Half-8.2f);
        public float BadgeScale => Mathf.Min(1, Mathf.Min(northSouth.Half,eastWest.Half)/4.4f);
        public override string ToString() => $"东西 {eastWest.lanes} 车道  ·  南北 {northSouth.lanes} 车道";
    }

    // The editor bakes the city. At runtime the map and routing only need these two cross sections.
    public sealed class HarbourRoadSettings : ScriptableObject
    {
        [SerializeField, HideInInspector] AvenueLayout applied;
        [SerializeField, HideInInspector] AvenueLayout previous;
        static HarbourRoadSettings cached;
        public static AvenueLayout Layout
        {
            get
            {
                if (!cached) cached=Resources.Load<HarbourRoadSettings>("HarbourRoadSettings");
                return cached && cached.applied.Valid ? cached.applied : AvenueLayout.Standard;
            }
        }
#if UNITY_EDITOR
        public AvenueLayout Previous => previous;
        public void Record(AvenueLayout next, AvenueLayout prior)
        {
            if (!next.Valid) throw new ArgumentException("中心大道参数超出范围");
            applied=next;
            previous=prior;
            cached=this;
        }
#endif
    }
}
