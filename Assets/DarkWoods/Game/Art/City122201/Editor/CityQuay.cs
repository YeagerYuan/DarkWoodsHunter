using UnityEngine;

namespace DarkWoods.City122201
{
    public static partial class CityAssembly
    {
        // +Z faces the basin. End caps overlap the submerged foundation, not the bridge deck.
        static void Wall(Transform city,string key,float x,float z,float yaw,int spans,float pitch)
        {
            var p=new Part(city,"驳岸 · "+key,new Vector3(x,0,z),yaw);
            float length=spans*pitch;
            p.Box("ash",0,-3.71f,.59f,length,6.73f,2.16f);
            p.Box("rust",0,-1.93f,1.78f,length,.39f,.32f);
            p.Box("iron",0,-.53f,1.89f,length,.27f,.56f);
            for(int i=0;i<spans;i++)
            {
                float at=(i-(spans-1)*.5f)*pitch;
                float cap=i%7==4 ? -.36f : -.11f;
                p.Box("concrete",at,cap-.31f,.83f,pitch-.036f,.62f,2.57f);
                p.Box("ash",at,-3.55f,1.91f,.89f,7.12f,.98f);
                p.Box("iron",at,-1.53f,2.53f,.64f,3.54f,.36f);
                p.Box("rubber",at,-1.48f,2.84f,.53f,3.14f,.31f);
                for(int k=0;k<3;k++) p.Box("zinc",at,-.28f-k*1.24f,3.02f,.2f,.19f,.081f);
                if(i%3!=1)
                {
                    p.Box("black",at,.11f,1.21f,.86f,.27f,1.15f);
                    p.Box("ochre",at,.48f,1.21f,.55f,.69f,.63f);
                    p.Box("iron",at,.86f,1.21f,.94f,.18f,.79f);
                }
                else
                {
                    // Maintenance ladder between piles.
                    for(int j=-1;j<=1;j+=2) p.Box("rust",at+1.7f+.36f*j,-1.8f,2.29f,.09f,4.87f,.13f);
                    for(int j=0;j<12;j++) p.Box("zinc",at+1.7f,.29f-j*.37f,2.34f,.81f,.081f,.12f);
                }
                p.Beam("ash",new Vector3(at-1.52f,-3.78f,1.59f),new Vector3(at,-.81f,2.12f),.44f,.45f);
                // Random-looking but deterministic riprap, lower than the top course.
                for(int k=0;k<4;k++)
                {
                    int seed=i*13+k*31;
                    float dx=at+pitch*(k-1.5f)*.23f;
                    float dz=3.52f+.71f*Mathf.Sin(seed);
                    p.Box(k==1?"ash":"concrete",dx,-3.56f+.42f*Mathf.Cos(seed),dz,
                        2.54f,3.87f,2.92f,seed%63-31,seed%97);
                }
            }
            p.Finish(key);
        }

        static void Quays(Transform city)
        {
            // Section 26 ends at X=70 between Z=-57 and 47. Leave |Z| < 5 open.
            Wall(city,"South",70,-31,90,10,5.2f);
            Wall(city,"North",70,26,90,8,5.25f);
            Wall(city,"BasinSouth",134,-57,0,20,6.4f);
            Wall(city,"BasinNorth",107,47,180,12,74f/12);
            Wall(city,"East",144,96.5f,90,15,6.6f);
            // Cover projecting foundations of building 208 and its neighbouring industrial block.
            var pier=new Part(city,"外堤 · 排桩与仓库承台",new Vector3(158,0,102));
            pier.Box("concrete",0,-.96f,0,29.66f,1.11f,93);
            for(int bay=0;bay<15;bay++)
            {
                float z=bay*6.2f-43.4f;
                pier.Box("ash",0,-1.89f,z,29.75f,.91f,1.43f);
                for(int j=-2;j<=2;j++) pier.Box("concrete",j*6.66f,-4.28f,z,1.29f,5.36f,1.36f);
                pier.Beam("rust",new Vector3(13.4f,-5.6f,z),new Vector3(13.4f,-2.22f,z+5.88f),.32f,.38f);
            }
            pier.Finish("OuterPier");
            var bridge=new Part(city,"登船桥 · 桥台与缓冲桩",new Vector3(83,0,0));
            foreach(float dx in new[]{-9f,0f,9f})
            {
                bridge.Box("ash",dx,-1.17f,0,1.56f,.82f,9.73f);
                foreach(int s in new[]{-1,1})
                {
                    bridge.Box("concrete",dx,-4.1f,3.64f*s,1.26f,5.43f,1.16f);
                    bridge.Beam("iron",new Vector3(dx,-4.74f,3.51f*s),new Vector3(dx,-1.41f,-3.51f*s),.29f,.32f);
                }
            }
            bridge.Finish("Bridge");
        }
    }
}
