using UnityEngine;

namespace DarkWoods
{
    // The standalone scene owns the geometry. Only the connection to the street is port-specific.
    public sealed class P15RoomTemplate : MonoBehaviour
    {
        public P15Layout.Dimensions dimensions;
        public Transform platforms;
        public Vector3 entry;
        public Quaternion facing;
        public Vector3 bossPosition;
        public Quaternion bossRotation;

        public static P15RoomTemplate Load()=>Resources.Load<P15RoomTemplate>("P15/SharedPit");

        public float Offset(float gateX)=>gateX-dimensions.Radius;

        internal void OpenEntrance(float halfWidth,float jointX)
        {
            // 只裁港区实例的东沿。网格与碰撞都在底板下，西沿和南北宽度保持不动。
            var floor=transform.Find("铸造井底板");
            var size=floor.localScale;
            var center=floor.localPosition;
            float west=center.x-size.x*.5f;
            size.x=jointX-west;
            center.x=(west+jointX)*.5f;
            floor.localScale=size;
            floor.localPosition=center;

            var wall=transform.Find("井壁 03");
            float length=wall.localScale.x*.5f-halfWidth;
            wall.gameObject.SetActive(false);
            if(length<=0)return;
            // Split just the eastern wall so that the port shutter closes the gap in combat.
            for(int side=-1;side<=1;side+=2)
            {
                var jamb=Instantiate(wall,transform,false);
                jamb.name="港区入口 · 井壁侧段";
                var scale=jamb.localScale;
                scale.x=length;
                jamb.localScale=scale;
                jamb.localPosition+=Vector3.forward*(side*(halfWidth+length*.5f));
                jamb.gameObject.SetActive(true);
            }
        }
    }
}
