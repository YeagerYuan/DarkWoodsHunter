using UnityEngine;

namespace DarkWoods.City122201
{
    public static partial class CityAssembly
    {
        // Existing L-shaped shops occupy radii 24.79–29.97 m. Build on their blind side.
        static void Corner(Transform city,int sx,int sz)
        {
            int block=sz>0 ? (sx<0?1:2) : (sx>0?3:4);
            int floors=new[]{0,6,4,8,5}[block];
            float h=4.8f+floors*3.25f;
            var p=new Part(city,$"中枢 {block} 区 · 骑楼背街",new Vector3(39*sx,0,210+39*sz));
            var accent=new[]{"","ochre","teal","carmine","zinc"}[block];
            p.Box("concrete",0,-.41f,0,18.75f,1.07f,18.75f);
            p.Box("ash",0,2.29f,0,17.9f,4.58f,17.9f);
            p.Box("concrete",0,4.59f,0,18.52f,.49f,18.52f);
            p.Box("black",0,(h+4.8f)*.5f,0,15.82f,h-4.8f,15.82f);
            p.Barrier(new Vector3(0,2.29f,0),new Vector3(17.9f,4.58f,17.9f));
            p.Barrier(new Vector3(0,(h+4.58f)*.5f,0),new Vector3(15.82f,h-4.58f,15.82f));
            // Both street elevations share the bay pitch, with a different bombed-out bay on each.
            for(int side=0; side<2; side++)
            {
                int sign=side==0?-sz:-sx;
                void Face(string mat,float x,float y,float r,float w,float height,float depth)
                {
                    if(side==0) p.Box(mat,x,y,r*sign,w,height,depth);
                    else p.Box(mat,r*sign,y,x,depth,height,w);
                }
                Face("iron",0,3.52f,9.28f,17.4f,.24f,.92f);
                Face(accent,0,3.72f,9.69f,17.65f,.28f,.14f);
                for(int i=-2;i<=2;i++)
                {
                    Face("black",i*3.45f,1.75f,8.99f,3.07f,3.28f,.16f);
                    Face(i==side?"iron":"glass",i*3.45f,1.82f,9.09f,2.83f,2.73f,.09f);
                    for(int j=0;j<5;j++)
                        Face("zinc",i*3.45f,.61f+.55f*j,9.155f,2.87f,.038f,.07f);
                    Face("ash",i*3.45f,4.48f,9.28f,2.94f,.42f,.19f);
                }
                for(int f=0;f<floors;f++)
                {
                    float y=4.8f+f*3.25f;
                    Face("concrete",0,y+.48f,8.06f,16.26f,.95f,.36f);
                    Face("iron",0,y+1.04f,8.18f,16.28f,.12f,.42f);
                    for(int i=-2;i<=2;i++)
                    {
                        float x=3.07f*i;
                        bool broken=f>=floors-2 && (i+block+side)%4==0;
                        if (!broken)
                        {
                            Face((f*5+i+block)%13==0?"warm":"glass",x,y+2.04f,7.975f,2.88f,1.93f,.16f);
                            Face("iron",x+.42f,y+2.04f,8.08f,.085f,1.99f,.15f);
                        }
                        else
                        {
                            Face("rust",x-.84f,y+1.76f,8.21f,.066f,1.54f,.09f);
                            Face("ash",x+.73f,y+1.25f,8.11f,1.31f,.59f,.21f);
                        }
                        Face("concrete",x+1.45f,y+2.09f,8.17f,.27f,2.37f,.53f);
                    }
                }
                Face(accent,-5.27f,h-4,8.55f,1.55f,8.46f,.24f);
                for(int i=0;i<block;i++) Face("pale",-5.27f,h-.68f-.42f*i,8.71f,.99f,.19f,.11f);
                Face("ash",7.84f,h*.5f,8.29f,.82f,h,.92f);
                Face("rust",-7.84f,h*.5f,8.24f,.22f,h,.21f);
            }
            p.Box("concrete",0,h+.11f,0,16.74f,.34f,16.74f);
            p.Box("ash",sx*4,h+1.85f,sz*3,5.12f,3.42f,7.23f);
            p.Box("zinc",sx*4,h+3.61f,sz*3,5.59f,.26f,7.52f);
            for(int j=0;j<3;j++)
            {
                p.Box("iron",-sx*4,h+1.01f,j*2.4f-2,3.4f,1.59f,1.86f);
                p.Box("black",-sx*4,h+1.85f,j*2.4f-2,2.97f,.14f,1.46f);
            }
            // Stepped shear wall and a broken transfer slab wrap the exposed end of the old shop.
            p.Box("concrete",9.68f*sx,5.56f,2*sz,1.55f,11.58f,13.1f);
            p.Barrier(new Vector3(9.68f*sx,5.56f,2*sz),new Vector3(1.55f,11.58f,13.1f));
            p.Box("ash",8.4f*sx,3.24f,9.51f*sz,4.66f,6.96f,1.13f);
            p.Box("concrete",9.47f*sx,10.71f,-5.49f*sz,3.8f,.56f,4.93f,7*sx);
            for(int j=0;j<5;j++)
                p.Box("rust",(8.17f+j*.54f)*sx,10.67f+j*.054f,-8.61f*sz,.074f,.092f,1.87f,0,j*3-5);
            p.Finish("Corner"+block);
        }

        // Faces local +Z. Set back behind existing blockades. No walkable surface.
        static void Depot(Transform city,string id,float x,float z,float yaw,int bays)
        {
            var p=new Part(city,"封仓与卸货巷 · "+id,new Vector3(x,0,z),yaw);
            float w=bays*4.6f;
            p.Box("ash",0,3.56f,0,w,8.61f,8);
            p.Box("concrete",0,.23f,0,w+.43f,1.79f,8.48f);
            p.Box("iron",0,7.96f,0,w+.73f,.34f,8.51f);
            bool tight=id=="FoundrySouth";
            if (!tight) p.Box("tar",0,-.58f,7.84f,w,.46f,3.7f);
            for(int i=0;i<bays;i++)
            {
                float cx=(i-(bays-1)*.5f)*4.6f;
                p.Box("concrete",cx-2.13f,3.68f,4.14f,.36f,8.33f,.58f);
                p.Box("black",cx,2.89f,4.12f,3.86f,4.33f,.31f);
                for(int k=0;k<9;k++) p.Box(i==1?"rust":"iron",cx,1.16f+.43f*k,4.31f,3.53f,.39f,.12f);
                p.Box("glass",cx,6.62f,4.06f,3.97f,1.13f,.22f);
                p.Box("ochre",cx,5.53f,4.68f,4.38f,.22f,1.62f,i==0?-5:0);
                p.Box("black",cx,8.6f,1,2.21f,1.29f,2.48f);
                p.Box("zinc",cx,9.3f,1,2.41f,.18f,2.69f);
                if(tight) continue;
                p.Box("pale",cx-2,-.332f,8,.081f,.026f,2.8f);
                p.Box("ash",cx,0,6.33f,3.58f,1.06f,1.02f,i==1?12:-4,i*5);
            }
            p.Finish(id);
        }

        static void Yards(Transform city)
        {
            var gate=new Part(city,"厂门 · 吊轨检修沟与门墩",new Vector3(-80,0,0));
            foreach(int s in new[]{-1,1})
            {
                gate.Box("ash",.09f,.23f,3.59f*s,1.23f,.61f,.79f);
                gate.Box("zinc",.09f,.56f,3.59f*s,1.29f,.09f,.84f);
                gate.Box("black",1.48f,.018f,3.39f*s,1.49f,.036f,.42f);
                for(int k=0;k<13;k++)
                    gate.Box("iron",.79f+k*.114f,.046f,3.39f*s,.061f,.024f,.38f);
            }
            gate.Finish("Sill");
            Depot(city,"FoundrySouth",-61,-22.6f,0,4);
            Depot(city,"FoundryNorth",-13,27,180,3);
            Depot(city,"RepairWest",-81,120,90,6);
            Depot(city,"RepairEast",41,139,-90,4);
            Depot(city,"PumpEast",18,66,-90,3);
            Depot(city,"SouthStation",49,-64,0,4);
        }
    }
}
