using UnityEngine;

namespace DarkWoods
{
    // Grid footprints also apply to loot that has not yet been transferred to a player.
    public sealed class FieldGear : ScriptableObject
    {
        [Header("急救包")]
        public Vector2Int 急救包占格 = new(2,1);
        [Header("跳跃型装置")]
        public Vector2Int 跳跃装置占格 = Vector2Int.one;
        [Range(1,4)] public float 跳高倍率 = 1.5f;
        static FieldGear current;
        public static FieldGear Current
        {
            get
            {
                if(!current)current=Resources.Load<FieldGear>("FieldGear");
                return current;
            }
        }
        public static Vector2Int Footprint(Item item,bool rotated)
        {
            if(item!=Item.急救包 && item!=Item.跳跃型装置)return Vector2Int.one;
            var size=item==Item.急救包?Current.急救包占格:Current.跳跃装置占格;
            return rotated?new Vector2Int(size.y,size.x):size;
        }
        void OnValidate()
        {
            急救包占格=Vector2Int.Max(急救包占格,Vector2Int.one);
            跳跃装置占格=Vector2Int.Max(跳跃装置占格,Vector2Int.one);
        }
    }
}
