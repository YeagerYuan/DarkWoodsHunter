using UnityEngine;
using UnityEngine.Rendering;

namespace DarkWoods
{
    // Flat combat stencils only. Position, radius and lifetime are owned by each attack.
    internal static class DeckPaint
    {
        public enum Pattern { Blast, Return, Chevron, Corner, Lane, Receive, Wave }
        static Mesh quad;
        static Material coating;
        static MaterialPropertyBlock block;
        public static MeshRenderer Stamp(Transform parent,Pattern pattern,Vector3 local,float halfWidth,float halfLength,
            Color color,float yaw=0,float phase=0)
        {
            if(!quad)
            {
                quad=new Mesh{name="警示涂层"};
                quad.vertices=new[]{new Vector3(-1,0,-1),new Vector3(-1,0,1),new Vector3(1,0,1),new Vector3(1,0,-1)};
                quad.uv=new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right};
                quad.triangles=new[]{0,1,2,0,2,3};
                quad.UploadMeshData(true);
            }
            if(!coating)coating=new Material(Resources.Load<Shader>("DeckPaint"));
            var t=new GameObject("战术标记 · "+pattern).transform;
            t.SetParent(parent,false);
            t.SetLocalPositionAndRotation(local,Quaternion.Euler(0,yaw,0));
            t.localScale=new(halfWidth,1,halfLength);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=quad;
            var r=t.gameObject.AddComponent<MeshRenderer>();
            r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;r.sharedMaterial=coating;
            Set(r,pattern,color,phase);
            return r;
        }
        public static void Set(Renderer r,Pattern pattern,Color color,float phase=0,float width=0)
        {
            block??=new MaterialPropertyBlock();
            block.SetVector("_Pigment",color);
            block.SetVector("_Layout",new Vector4((float)pattern,phase,width,0));
            r.SetPropertyBlock(block);
        }
    }
}
