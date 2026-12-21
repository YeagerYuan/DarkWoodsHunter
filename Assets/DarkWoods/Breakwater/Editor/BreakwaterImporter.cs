using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEditor.AssetImporters;
using UnityEngine;
using UnityEngine.Rendering;

namespace Breakwater
{
    // BW3 stores native mesh streams, per material group, with a separate welded collision hull.
    [ScriptedImporter(4, "bwmesh")]
    public sealed class BreakwaterImporter : ScriptedImporter
    {
        [SerializeField,HideInInspector] DarkWoods.AvenueLayout roads;
        [SerializeField,HideInInspector] AvenuePivot[] origins;
        public bool SetRoads(DarkWoods.AvenueLayout layout, AvenuePivot[] pivots)
        {
            roads=layout;
            origins=pivots;
            return true;
        }

        static byte[] Bytes(BinaryReader r,int length)
        {
            var data=r.ReadBytes(length);
            if(data.Length!=length) throw new EndOfStreamException();
            return data;
        }
        static Mesh Read(BinaryReader r,string name,int length,bool physics)
        {
            int nv=r.ReadInt32(),ni=r.ReadInt32();
            if(nv<1 || nv>10000000 || ni<3 || ni>60000000 || ni%3!=0) throw new InvalidDataException(name);
            int stride=physics?12:19;
            bool uv=!physics && length==8+nv*27+ni*4;
            if(!uv && length!=8+nv*stride+ni*4) throw new InvalidDataException("Stream length "+name);
            var m=new Mesh{name=name,indexFormat=nv>65535?IndexFormat.UInt32:IndexFormat.UInt16};
            var floats=new float[3*nv];
            Buffer.BlockCopy(Bytes(r,nv*12),0,floats,0,nv*12);
            var v=new Vector3[nv];
            for(int i=0;i<nv;i++) v[i]=new Vector3(floats[i*3],floats[i*3+1],floats[i*3+2]);
            m.vertices=v;
            if(!physics)
            {
                var n=Bytes(r,3*nv);
                for(int i=0;i<nv;i++) v[i]=new Vector3(unchecked((sbyte)n[i*3]),unchecked((sbyte)n[i*3+1]),unchecked((sbyte)n[i*3+2]))/127f;
                m.normals=v;
                var bytes=Bytes(r,4*nv);
                var colors=new Color32[nv];
                for(int i=0;i<nv;i++) colors[i]=new Color32(bytes[i*4],bytes[i*4+1],bytes[i*4+2],bytes[i*4+3]);
                m.colors32=colors;
                if(uv)
                {
                    Buffer.BlockCopy(Bytes(r,nv*8),0,floats,0,nv*8);
                    var u=new Vector2[nv];
                    for(int i=0;i<nv;i++) u[i]=new Vector2(floats[i*2],floats[i*2+1]);
                    m.uv=u;
                }
            }
            var indices=new int[ni];
            Buffer.BlockCopy(Bytes(r,ni*4),0,indices,0,ni*4);
            m.SetIndices(indices,MeshTopology.Triangles,0,true);
            if(uv) m.RecalculateTangents();
            // Keep visual meshes readable so Static Occlusion Culling (Umbra), Static Batching,
            // and ProBuilder mesh conversion work cleanly across the 64 harbour regions.
            if(!physics) m.UploadMeshData(false);
            return m;
        }
        public override void OnImportAsset(AssetImportContext ctx)
        {
            using var r=new BinaryReader(new GZipStream(File.OpenRead(ctx.assetPath),CompressionMode.Decompress));
            if(r.ReadInt32()!=3) throw new InvalidDataException("Requires BW3");
            int count=r.ReadInt32();
            if(count<1 || count>4096) throw new InvalidDataException("Count");
            var manifest=new TextAsset("BW3 / "+count);
            ctx.AddObjectToAsset("manifest",manifest);
            ctx.SetMainObject(manifest);
            var map=new System.Collections.Generic.Dictionary<string,Vector3>();
            if(roads.Valid && origins!=null)foreach(var entry in origins)map[entry.id]=entry.origin;
            bool trunk=ctx.assetPath.EndsWith("/Regions/R_Base.bwmesh");
            for(int k=0;k<count;k++)
            {
                int size=r.ReadInt32();
                if(size<1||size>64) throw new InvalidDataException("Key length");
                string key=Encoding.ASCII.GetString(Bytes(r,size));
                for(int l=0;l<4;l++)
                {
                    int length=r.ReadInt32();
                    if(length==0 && l>0) continue;
                    string id=key+"_"+l;
                    var m=Read(r,id,length,l==3);
                    if(map.TryGetValue(key,out var pivot)) AvenueGeometry.Rebuild(m,key,l==3,trunk,pivot,roads);
                    ctx.AddObjectToAsset(id,m);
                    
                }
            }
        }
    }
}

