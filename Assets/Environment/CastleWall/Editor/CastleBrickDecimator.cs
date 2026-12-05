using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace MetalOfGod.EnvironmentTools
{
 // Endpoint quadric edge collapse on a single brick, before rotation and assembly.
 // Sharp edges receive extra constraint planes; no resampling of fracture cavities.
 internal static class CastleBrickDecimator
 {
  sealed class Face { public int a,b,c,source; public bool alive=true; }
  struct Edge : IEquatable<Edge>
  {
   public int a,b;
   public Edge(int x,int y){a=Math.Min(x,y);b=Math.Max(x,y);}
   public bool Equals(Edge e){return a==e.a&&b==e.b;}
   public override bool Equals(object o){return o is Edge&&Equals((Edge)o);}
   public override int GetHashCode(){return a*73856093^b*19349663;}
  }
  sealed class Quadric
  {
   readonly double[] m=new double[16];
   public void Plane(Vector3 n,float d,float weight)
   {double[] p={n.x,n.y,n.z,d};for(int i=0;i<4;i++)for(int j=0;j<4;j++)m[i*4+j]+=p[i]*p[j]*weight;}
   public double At(Vector3 v)
   {double[] p={v.x,v.y,v.z,1};double r=0;for(int i=0;i<4;i++)for(int j=0;j<4;j++)r+=p[i]*p[j]*m[i*4+j];return Math.Max(0,r);}
   public void Add(Quadric q){for(int i=0;i<16;i++)m[i]+=q.m[i];}
  }
  static Vector3 Normal(Face f,List<Vector3> v){return Vector3.Cross(v[f.b]-v[f.a],v[f.c]-v[f.a]).normalized;}
  static IEnumerable<Edge> Edges(Face f){yield return new Edge(f.a,f.b);yield return new Edge(f.b,f.c);yield return new Edge(f.c,f.a);}
  internal static Mesh Reduce(Mesh source,int level)
  {
   float ratio=level==1?.85f:.45f,error=level==1?.006f:.018f,maxLength=level==1?.18f:.36f;
   float minNormalDot=Mathf.Cos((level==1?12:26)*Mathf.Deg2Rad);
   var original=source.vertices;var originalNormals=source.normals;var originalUV=source.uv;var originalTangents=source.tangents;var indices=source.triangles;
   var points=new List<Vector3>();var weld=new Dictionary<Vector3Int,int>();var remap=new int[original.Length];
   for(int i=0;i<original.Length;i++)
   {
    Vector3 p=original[i];var key=new Vector3Int(Mathf.RoundToInt(p.x*100000),Mathf.RoundToInt(p.y*100000),Mathf.RoundToInt(p.z*100000));int id;
    if(!weld.TryGetValue(key,out id)){id=points.Count;points.Add(p);weld.Add(key,id);}remap[i]=id;
   }
   var faces=new List<Face>();
   for(int i=0;i<indices.Length;i+=3)faces.Add(new Face{a=remap[indices[i]],b=remap[indices[i+1]],c=remap[indices[i+2]],source=i});
   var quadrics=points.Select(p=>new Quadric()).ToArray();
   var originalEdges=new Dictionary<Edge,List<Face>>();
   foreach(var f in faces)
   {
    Vector3 n=Normal(f,points);foreach(int v in new[]{f.a,f.b,f.c})quadrics[v].Plane(n,-Vector3.Dot(n,points[f.a]),1);
    foreach(var e in Edges(f)){List<Face> list;if(!originalEdges.TryGetValue(e,out list)){list=new List<Face>();originalEdges.Add(e,list);}list.Add(f);}
   }
   var locked=new HashSet<int>();
   foreach(var pair in originalEdges)
   {
    var e=pair.Key;var fs=pair.Value;
    if(fs.Count!=2){locked.Add(e.a);locked.Add(e.b);continue;}
    if(Vector3.Dot(Normal(fs[0],points),Normal(fs[1],points))>.80f)continue;
    // Two planes pin a crease to its original line, without locking every point
    // along a straight edge. Corners remain constrained by intersecting creases.
    Vector3 edge=(points[e.b]-points[e.a]).normalized;
    foreach(var f in fs)
    {Vector3 n=Vector3.Cross(edge,Normal(f,points)).normalized;float d=-Vector3.Dot(n,points[e.a]);quadrics[e.a].Plane(n,d,32);quadrics[e.b].Plane(n,d,32);}
   }
   int remaining=faces.Count,target=Mathf.CeilToInt(remaining*ratio);
   while(remaining>target)
   {
    var adjacent=new List<int>[points.Count];var edges=new Dictionary<Edge,List<int>>();
    for(int i=0;i<points.Count;i++)adjacent[i]=new List<int>();
    for(int i=0;i<faces.Count;i++)if(faces[i].alive)
    {var f=faces[i];adjacent[f.a].Add(i);adjacent[f.b].Add(i);adjacent[f.c].Add(i);foreach(var e in Edges(f)){List<int> list;if(!edges.TryGetValue(e,out list)){list=new List<int>();edges.Add(e,list);}list.Add(i);}}
    int bestFrom=-1,bestTo=-1;double best=double.PositiveInfinity;
    foreach(var pair in edges)
    {
     var e=pair.Key;if(pair.Value.Count!=2||(points[e.a]-points[e.b]).sqrMagnitude>maxLength*maxLength)continue;
     for(int direction=0;direction<2;direction++)
     {
      int from=direction==0?e.a:e.b,to=direction==0?e.b:e.a;if(locked.Contains(from))continue;
      double cost=quadrics[from].At(points[to])+quadrics[to].At(points[to]);if(cost>error*error||cost>=best)continue;
      var fromNeighbours=new HashSet<int>();var toNeighbours=new HashSet<int>();
      foreach(int i in adjacent[from]){var f=faces[i];fromNeighbours.UnionWith(new[]{f.a,f.b,f.c});}
      foreach(int i in adjacent[to]){var f=faces[i];toNeighbours.UnionWith(new[]{f.a,f.b,f.c});}
      fromNeighbours.IntersectWith(toNeighbours);fromNeighbours.Remove(from);fromNeighbours.Remove(to);
      if(fromNeighbours.Count!=2)continue; // manifold link condition, never bridge a crack
      bool valid=true;
      foreach(int i in adjacent[from])
      {
       var f=faces[i];if(f.a==to||f.b==to||f.c==to)continue;
       Vector3 a=points[f.a==from?to:f.a],b=points[f.b==from?to:f.b],c=points[f.c==from?to:f.c];
       Vector3 cross=Vector3.Cross(b-a,c-a);
       if(cross.sqrMagnitude<1e-12f||Vector3.Dot(cross.normalized,Normal(f,points))<minNormalDot){valid=false;break;}
      }
      if(valid){best=cost;bestFrom=from;bestTo=to;}
     }
    }
    if(bestFrom<0)break;
    foreach(int i in adjacent[bestFrom])
    {
     var f=faces[i];if(f.a==bestFrom)f.a=bestTo;if(f.b==bestFrom)f.b=bestTo;if(f.c==bestFrom)f.c=bestTo;
     if(f.a==f.b||f.b==f.c||f.a==f.c){f.alive=false;remaining--;}
    }
    quadrics[bestTo].Add(quadrics[bestFrom]);
   }
   var vertices=new List<Vector3>();var normals=new List<Vector3>();var uv=new List<Vector2>();var tangents=new List<Vector4>();var triangles=new List<int>();
   var shared=new Dictionary<string,int>();
   foreach(var f in faces)if(f.alive)
   {
    int ia=indices[f.source],ib=indices[f.source+1],ic=indices[f.source+2];
    Vector3 a=original[ia],u=original[ib]-a,v=original[ic]-a;
    float uu=Vector3.Dot(u,u),uvDot=Vector3.Dot(u,v),vv=Vector3.Dot(v,v),den=uu*vv-uvDot*uvDot;
    foreach(int id in new[]{f.a,f.b,f.c})
    {
     Vector3 p=points[id],w=p-a;float bu=0,bv=0;
     if(Mathf.Abs(den)>1e-12f){bu=(Vector3.Dot(w,u)*vv-Vector3.Dot(w,v)*uvDot)/den;bv=(Vector3.Dot(w,v)*uu-Vector3.Dot(w,u)*uvDot)/den;}
     float ba=1-bu-bv;
     Vector2 st=originalUV[ia]*ba+originalUV[ib]*bu+originalUV[ic]*bv;
     Vector3 n=(originalNormals[ia]*ba+originalNormals[ib]*bu+originalNormals[ic]*bv).normalized;
     Vector4 t=originalTangents[ia]*ba+originalTangents[ib]*bu+originalTangents[ic]*bv;
     Vector3 xyz=new Vector3(t.x,t.y,t.z);xyz=(xyz-n*Vector3.Dot(n,xyz)).normalized;t=new Vector4(xyz.x,xyz.y,xyz.z,t.w<0?-1:1);
     // Preserve each original face's UV and shading field; never RecalculateNormals.
     string key=id+"_"+Mathf.RoundToInt(st.x*100000)+"_"+Mathf.RoundToInt(st.y*100000)+"_"+Mathf.RoundToInt(n.x*10000)+"_"+Mathf.RoundToInt(n.y*10000)+"_"+Mathf.RoundToInt(n.z*10000)+"_"+Mathf.RoundToInt(t.x*10000)+"_"+Mathf.RoundToInt(t.y*10000)+"_"+Mathf.RoundToInt(t.z*10000)+"_"+t.w;
     int index;if(!shared.TryGetValue(key,out index)){index=vertices.Count;shared.Add(key,index);vertices.Add(p);normals.Add(n);uv.Add(st);tangents.Add(t);}
     triangles.Add(index);
    }
   }
   var mesh=new Mesh{name=source.name+"_Reduced"+level,indexFormat=IndexFormat.UInt32};mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetUVs(0,uv);mesh.SetTangents(tangents);mesh.SetTriangles(triangles,0);mesh.RecalculateBounds();return mesh;
  }
 }
}
