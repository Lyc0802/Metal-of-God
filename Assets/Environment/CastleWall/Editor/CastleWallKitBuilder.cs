// Editor only. Small-brick library is the source of every assembled module.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace MetalOfGod.EnvironmentTools
{
 public static class CastleWallKitBuilder
 {
  const string Root="Assets/Environment/CastleWall";
  const string PreviewPath=Root+"/CastleWall_ModulePreview.unity";
  static readonly string[] BrickNames={"Brick_Worn","Brick_UpperCornerBroken","Brick_LowerCornerBroken",
   "Brick_BrokenEnd_Left","Brick_BrokenEnd_Right","Brick_DiagonalSplit","Brick_FaceSpalled","Brick_DoubleCornerBroken",
   "Brick_Base_Weathered_A","Brick_Base_Weathered_B","Brick_Base_Weathered_C",
   "Brick_Base_Weathered_D","Brick_Base_Weathered_E","Brick_Base_Weathered_F"};
  static Mesh[] bricks;
  static Mesh[][] renderBricks;
  static Mesh masonryCore;
  static readonly Dictionary<string,Mesh> variations=new Dictionary<string,Mesh>();
  static Mesh Variation(Mesh source,int variant)
  {
   string key=source.GetInstanceID()+":"+variant;
   Mesh mesh;if(variations.TryGetValue(key,out mesh))return mesh;
   mesh=UnityEngine.Object.Instantiate(source);mesh.name=source.name+"_Variation"+variant;
   // Bake reflection into geometry, including winding and normals. No negative object scale.
   if((variant&1)!=0)
   {
    var vertices=mesh.vertices;var normals=mesh.normals;
    for(int i=0;i<vertices.Length;i++){vertices[i].x=-vertices[i].x;normals[i].x=-normals[i].x;}
    mesh.vertices=vertices;mesh.normals=normals;
    for(int sub=0;sub<mesh.subMeshCount;sub++)
    {
     var indices=mesh.GetTriangles(sub);
     for(int i=0;i<indices.Length;i+=3){int temp=indices[i+1];indices[i+1]=indices[i+2];indices[i+2]=temp;}
     mesh.SetTriangles(indices,sub);
    }
   }
   var uv=mesh.uv;int turns=variant/2;
   for(int i=0;i<uv.Length;i++)
   {
    Vector2 p=uv[i];for(int j=0;j<turns;j++)p=new Vector2(-p.y,p.x);
    uv[i]=p+new Vector2(variant*.173f,variant*.317f);
   }
   mesh.uv=uv;mesh.RecalculateTangents();mesh.RecalculateBounds();variations.Add(key,mesh);return mesh;
  }
  static Material[] stone;
  static Scene work;
  static readonly List<GameObject> modules=new List<GameObject>();
  public static string LastResult { get; private set; }
  // Intersecting asymmetric fracture volumes, with a few broad oblique facets.
  // A spherical cutter makes every chip read as a rounded scoop, regardless of tessellation.
  static float FractureDistance(Vector3 p,Vector3 centre)
  {
   Vector3 q=p-centre;
   float seed=centre.x*37+centre.y*19+centre.z*53;
   q=Quaternion.Euler(19+seed*7,31-seed*3,13+seed*5)*q;
   float a=Mathf.Max(q.x*.94f,-q.x*1.08f);
   float b=Mathf.Max(q.y*1.12f,-q.y*.91f);
   float c=Mathf.Max(q.z*.97f,-q.z*1.04f);
   float facet=Mathf.Max(Mathf.Max(a,b),Mathf.Max(c,(q.x+q.y-q.z)*.62f));
   facet=Mathf.Max(facet,(-q.x+q.y+q.z)*.59f);
   // Shallow roughness on a broad fracture, not additional round cavities.
   return facet+(Mathf.PerlinNoise(p.x*27+p.z*11+4,p.y*33-p.z*9+8)-.5f)*.006f;
  }
  static float StoneDistance(Vector3 p,int kind)
  {
   Vector3 q=p-new Vector3(0,.25f,.5f);float r=kind==0?.025f:.04f;
   Vector3 b=new Vector3(Mathf.Abs(q.x)-.5f+r,Mathf.Abs(q.y)-.25f+r,Mathf.Abs(q.z)-.5f+r);
   float d=new Vector3(Mathf.Max(b.x,0),Mathf.Max(b.y,0),Mathf.Max(b.z,0)).magnitude+
    Mathf.Min(Mathf.Max(b.x,Mathf.Max(b.y,b.z)),0)-r;
   float grain=(Mathf.PerlinNoise(p.x*13+p.z*9+7,p.y*17-p.z*5+21)-.5f)*.012f;
   float bedding=Mathf.Clamp01(Mathf.Min(p.y,.5f-p.y)*20);
   d+=grain*bedding;
   if(kind==1 || kind==7)
   {
    d=Mathf.Max(d,.235f-FractureDistance(p,new Vector3(.48f,.49f,.015f)));
    d=Mathf.Max(d,.14f-FractureDistance(p,new Vector3(.30f,.48f,.01f)));
    d=Mathf.Max(d,.14f-FractureDistance(p,new Vector3(.49f,.30f,.015f)));
   }
   if(kind==2 || kind==7)
   {
    d=Mathf.Max(d,.22f-FractureDistance(p,new Vector3(-.48f,.005f,.02f)));
    d=Mathf.Max(d,.12f-FractureDistance(p,new Vector3(-.28f,.015f,.03f)));
    d=Mathf.Max(d,.13f-FractureDistance(p,new Vector3(-.49f,.19f,.01f)));
   }
   if(kind==3 || kind==4)
   {
    float side=kind==3?-1:1;
    d=Mathf.Max(d,.36f-FractureDistance(p,new Vector3(side*.54f,.34f,.04f)));
    d=Mathf.Max(d,.21f-FractureDistance(p,new Vector3(side*.44f,.12f,.13f)));
    d=Mathf.Max(d,.15f-FractureDistance(p,new Vector3(side*.30f,.46f,.05f)));
   }
   if(kind==5)
   {
    float jag=p.x+(p.y-.25f)*.65f+.035f*Mathf.Sin(p.y*31+p.z*12)+.015f*Mathf.Sin(p.z*47);
    d=Mathf.Max(d,.024f-Mathf.Abs(jag));
   }
   if(kind==6)
   {
    d=Mathf.Max(d,.22f-FractureDistance(p,new Vector3(-.08f,.28f,-.09f)));
    d=Mathf.Max(d,.14f-FractureDistance(p,new Vector3(.11f,.32f,-.035f)));
    d=Mathf.Max(d,.12f-FractureDistance(p,new Vector3(-.17f,.16f,-.03f)));
   }
   return d;
  }
  static Vector3 StoneNormal(Vector3 p,int kind)
  {
   const float e=.002f;
   return new Vector3(StoneDistance(p+Vector3.right*e,kind)-StoneDistance(p-Vector3.right*e,kind),
    StoneDistance(p+Vector3.up*e,kind)-StoneDistance(p-Vector3.up*e,kind),
    StoneDistance(p+Vector3.forward*e,kind)-StoneDistance(p-Vector3.forward*e,kind)).normalized;
  }
  static Mesh MakeBrick(int kind,int detail=-1)
  {
   int nx=kind==0?10:20,ny=kind==0?6:12,nz=kind==0?10:16;
   // A fracture cannot be resampled on unrelated grids without moving its cracks.
   // Use one moderate grid for runtime bricks; the standalone library stays detailed.
   if(detail>=0){nx=5;ny=4;nz=4;}
   var positions=new Vector3[(nx+1)*(ny+1)*(nz+1)];var distances=new float[positions.Length];
   Func<int,int,int,int> id=(x,y,z)=>(z*(ny+1)+y)*(nx+1)+x;
   for(int z=0;z<=nz;z++)for(int y=0;y<=ny;y++)for(int x=0;x<=nx;x++)
   {
    float depth=z/(float)nz;
    // Damage faces local -Z, including after the assembly's rear-facing rotation.
    // Spend depth samples around the eroded front, not throughout the buried body.
    if(kind>0)depth=depth<=.6f?depth*.5f:.3f+(depth-.6f)*1.75f;
    int i=id(x,y,z);positions[i]=new Vector3(-.54f+1.08f*x/nx,-.04f+.58f*y/ny,-.04f+1.08f*depth);
    distances[i]=StoneDistance(positions[i],kind);
   }
   var verts=new List<Vector3>();var normals=new List<Vector3>();var uvs=new List<Vector2>();var triangles=new List<int>();
   var shared=new Dictionary<Vector3Int,int>();
   Func<Vector3,int> add=p=>
   {
    var key=new Vector3Int(Mathf.RoundToInt(p.x*100000),Mathf.RoundToInt(p.y*100000),Mathf.RoundToInt(p.z*100000));
    int index;if(shared.TryGetValue(key,out index))return index;
    index=verts.Count;shared.Add(key,index);verts.Add(p);Vector3 n=StoneNormal(p,kind);normals.Add(n);
    uvs.Add(Mathf.Abs(n.y)>.65f?new Vector2(p.x,p.z)*2:Mathf.Abs(n.x)>.65f?new Vector2(p.z,p.y)*2:new Vector2(p.x,p.y)*2);return index;
   };
   int[,] tetra={{0,5,1,6},{0,1,2,6},{0,2,3,6},{0,3,7,6},{0,7,4,6},{0,4,5,6}};
   int[,] edges={{0,1},{0,2},{0,3},{1,2},{1,3},{2,3}};
   for(int z=0;z<nz;z++)for(int y=0;y<ny;y++)for(int x=0;x<nx;x++)
   {
    int[] cell={id(x,y,z),id(x+1,y,z),id(x+1,y+1,z),id(x,y+1,z),id(x,y,z+1),id(x+1,y,z+1),id(x+1,y+1,z+1),id(x,y+1,z+1)};
    for(int t=0;t<6;t++)
    {
     var cuts=new List<Vector3>();
     for(int e=0;e<6;e++)
     {
      int a=cell[tetra[t,edges[e,0]]],b=cell[tetra[t,edges[e,1]]];
      if((distances[a]<0)==(distances[b]<0))continue;
      Vector3 p=Vector3.LerpUnclamped(positions[a],positions[b],distances[a]/(distances[a]-distances[b]));
      if(!cuts.Any(q=>(q-p).sqrMagnitude<1e-10f))cuts.Add(p);
     }
     if(cuts.Count<3)continue;
     Vector3 c=cuts.Aggregate(Vector3.zero,(sum,p)=>sum+p)/cuts.Count,n=StoneNormal(c,kind);
     Vector3 u=Vector3.Cross(n,Mathf.Abs(n.y)<.9f?Vector3.up:Vector3.right).normalized,v=Vector3.Cross(n,u);
     cuts=cuts.OrderBy(p=>Mathf.Atan2(Vector3.Dot(p-c,v),Vector3.Dot(p-c,u))).ToList();
     if(Vector3.Dot(Vector3.Cross(cuts[1]-cuts[0],cuts[2]-cuts[0]),n)<0)cuts.Reverse();
     for(int i=1;i<cuts.Count-1;i++)
     {
      int a=add(cuts[0]),b=add(cuts[i]),d=add(cuts[i+1]);
      if(a!=b && b!=d && a!=d)triangles.AddRange(new[]{a,b,d});
     }
    }
   }
   if(kind>0)
   {
    SimplifyBrickBack(kind,verts,normals,uvs,triangles);
    // Split shading only on newly exposed fracture faces. Do not smooth a break
    // into the intact skin, or add triangles to obtain a sharper normal.
    for(int i=0;i<triangles.Count;i+=3)
    {
     Vector3 a=verts[triangles[i]],b=verts[triangles[i+1]],c=verts[triangles[i+2]];
     Vector3 centre=(a+b+c)/3;
     if(centre.z>.34f || StoneDistance(centre,0)>-.012f)continue;
     Vector3 n=Vector3.Cross(b-a,c-a).normalized;
     for(int j=0;j<3;j++)
     {
      Vector3 p=verts[triangles[i+j]];triangles[i+j]=verts.Count;
      verts.Add(p);normals.Add(n);
      uvs.Add(Mathf.Abs(n.y)>.65f?new Vector2(p.x,p.z)*2:Mathf.Abs(n.x)>.65f?new Vector2(p.z,p.y)*2:new Vector2(p.x,p.y)*2);
     }
    }
   }
   var mesh=new Mesh{name=BrickNames[kind],indexFormat=IndexFormat.UInt32};
   mesh.SetVertices(verts);mesh.SetNormals(normals);mesh.SetUVs(0,uvs);mesh.SetTriangles(triangles,0);mesh.RecalculateTangents();mesh.RecalculateBounds();return mesh;
  }
  static void SimplifyBrickBack(int kind,List<Vector3> vertices,List<Vector3> normals,List<Vector2> uv,List<int> triangles)
  {
   // Cluster only the rear body. The entire damaged front and its transition stay exact.
   // Separate face directions and the two halves of the split to avoid bridging cracks
   // or averaging opposite faces together. All incident triangles use the same remap.
   var groups=new Dictionary<string,int>();var remap=new int[vertices.Count];
   var points=new List<Vector3>();var directions=new List<Vector3>();var counts=new List<int>();
   for(int i=0;i<vertices.Count;i++)
   {
    Vector3 p=vertices[i],n=normals[i];int index;
    int axis=Mathf.Abs(n.x)>Mathf.Abs(n.y)?0:1;if(Mathf.Abs(n.z)>Mathf.Abs(n[axis]))axis=2;
    int half=kind==5?(p.x+(p.y-.25f)*.65f+.035f*Mathf.Sin(p.y*31+p.z*12)+.015f*Mathf.Sin(p.z*47)>0?1:-1):0;
    string key=p.z<=.34f?"front_"+i:
     Mathf.RoundToInt(p.x/.25f)+"_"+Mathf.RoundToInt(p.y/.25f)+"_"+Mathf.RoundToInt((p.z-.34f)/.66f)+"_"+axis+"_"+(n[axis]>0?1:-1)+"_"+half;
    if(!groups.TryGetValue(key,out index))
    {index=points.Count;groups.Add(key,index);points.Add(Vector3.zero);directions.Add(Vector3.zero);counts.Add(0);}
    remap[i]=index;points[index]+=p;directions[index]+=n;counts[index]++;
   }
   vertices.Clear();normals.Clear();uv.Clear();
   for(int i=0;i<points.Count;i++)
   {
    Vector3 p=points[i]/counts[i],n=directions[i].normalized;vertices.Add(p);normals.Add(n);
    uv.Add(Mathf.Abs(n.y)>.65f?new Vector2(p.x,p.z)*2:Mathf.Abs(n.x)>.65f?new Vector2(p.z,p.y)*2:new Vector2(p.x,p.y)*2);
   }
   var reduced=new List<int>();var seen=new HashSet<string>();
   for(int i=0;i<triangles.Count;i+=3)
   {
    int a=remap[triangles[i]],b=remap[triangles[i+1]],c=remap[triangles[i+2]];
    if(a==b || b==c || a==c)continue;
    if(Vector3.Cross(vertices[b]-vertices[a],vertices[c]-vertices[a]).sqrMagnitude<1e-12f)continue;
    int lo=Mathf.Min(a,Mathf.Min(b,c)),hi=Mathf.Max(a,Mathf.Max(b,c));
    if(seen.Add(lo+"_"+(a+b+c-lo-hi)+"_"+hi))reduced.AddRange(new[]{a,b,c});
   }
   triangles.Clear();triangles.AddRange(reduced);
  }
  static T Store<T>(T value,string path) where T:UnityEngine.Object
  {
   var old=AssetDatabase.LoadAssetAtPath<T>(path);
   if(old==null){AssetDatabase.CreateAsset(value,path);return value;}
   var targetMesh=old as Mesh;var sourceMesh=value as Mesh;
   if(targetMesh!=null && sourceMesh!=null)
   {
    // CopySerialized does not reliably invalidate native mesh render buffers.
    // Set the actual native mesh channels so live renderers and CombineMeshes see the update.
    targetMesh.Clear();targetMesh.indexFormat=sourceMesh.indexFormat;
    targetMesh.vertices=sourceMesh.vertices;targetMesh.normals=sourceMesh.normals;
    targetMesh.uv=sourceMesh.uv;targetMesh.tangents=sourceMesh.tangents;
    targetMesh.subMeshCount=sourceMesh.subMeshCount;
    for(int i=0;i<sourceMesh.subMeshCount;i++)targetMesh.SetTriangles(sourceMesh.GetTriangles(i),i);
    targetMesh.RecalculateBounds();targetMesh.UploadMeshData(false);
   }
   else EditorUtility.CopySerialized(value,old);
   UnityEngine.Object.DestroyImmediate(value);
   EditorUtility.SetDirty(old);AssetDatabase.SaveAssetIfDirty(old);return old;
  }
  static float TileNoise(float u,float v,float frequency,float offset)
  {
   float x=u*frequency+offset,y=v*frequency+offset*.71f;
   return Mathf.Lerp(Mathf.Lerp(Mathf.PerlinNoise(x,y),Mathf.PerlinNoise(x-frequency,y),u),
    Mathf.Lerp(Mathf.PerlinNoise(x,y-frequency),Mathf.PerlinNoise(x-frequency,y-frequency),u),v);
  }
  static void MaterialLibrary(byte[] reference)
  {
   // Sample the interior of ONE stone in the supplied reference atlas. The resulting
   // texture contains mineral colour/grain only, with no mortar or brick outlines.
   var src=new Texture2D(2,2,TextureFormat.RGBA32,false);src.LoadImage(reference);
   const int n=512;var tex=new Texture2D(n,n,TextureFormat.RGBA32,true);
   var pixels=new Color[n*n];var heights=new float[n*n];
   Color average=Color.black;
   for(int sy=0;sy<16;sy++)for(int sx=0;sx<16;sx++)average+=src.GetPixelBilinear(.30f+sx/150f,.60f+sy/275f);
   average/=256;
   for(int y=0;y<n;y++)for(int x=0;x<n;x++)
   {
    float u=Mathf.PingPong(x/(float)(n-1)*2,1),v=Mathf.PingPong(y/(float)(n-1)*2,1);
    float mineral=(Mathf.PerlinNoise(x*.045f,y*.045f)-.5f)*.10f+(Mathf.PerlinNoise(x*.23f,y*.23f)-.5f)*.035f;
    Color sample=average+new Color(mineral,mineral,mineral,0);
    float grain=Mathf.PerlinNoise(x*.19f,y*.19f)*.035f;
    pixels[y*n+x]=new Color(Mathf.Clamp01(sample.r*1.35f+.13f+grain),
     Mathf.Clamp01(sample.g*1.35f+.13f+grain),Mathf.Clamp01(sample.b*1.35f+.13f+grain),1);
    float su=x/(float)n,sv=y/(float)n;
    float pores=TileNoise(su,sv,79,43);
    heights[y*n+x]=TileNoise(su,sv,9,11)*.38f+TileNoise(su,sv,31,29)*.22f+
     pores*.13f+TileNoise(su,sv,157,67)*.045f-Mathf.Max(0,.40f-pores)*.8f;
   }
   tex.SetPixels(pixels);tex.Apply();
   System.IO.File.WriteAllBytes(Root+"/Textures/StoneGrain_Albedo.png",tex.EncodeToPNG());
   var normal=new Texture2D(n,n,TextureFormat.RGBA32,false);
   for(int y=0;y<n;y++)for(int x=0;x<n;x++)
   {
    float dx=heights[y*n+(x+1)%n]-heights[y*n+(x+n-1)%n];
    float dy=heights[((y+1)%n)*n+x]-heights[((y+n-1)%n)*n+x];
    Vector3 a=new Vector3(-dx*3.2f,-dy*3.2f,1).normalized;
    normal.SetPixel(x,y,new Color(a.x*.5f+.5f,a.y*.5f+.5f,a.z*.5f+.5f,1));
   }
   normal.Apply();System.IO.File.WriteAllBytes(Root+"/Textures/StoneGrain_Normal.png",normal.EncodeToPNG());
   UnityEngine.Object.DestroyImmediate(src);UnityEngine.Object.DestroyImmediate(tex);UnityEngine.Object.DestroyImmediate(normal);
   AssetDatabase.ImportAsset(Root+"/Textures/StoneGrain_Albedo.png");AssetDatabase.ImportAsset(Root+"/Textures/StoneGrain_Normal.png");
   var importer=(TextureImporter)AssetImporter.GetAtPath(Root+"/Textures/StoneGrain_Normal.png");
   importer.textureType=TextureImporterType.NormalMap;importer.wrapMode=TextureWrapMode.Repeat;
   importer.mipmapEnabled=true;importer.anisoLevel=4;importer.maxTextureSize=512;importer.SaveAndReimport();
   var source=AssetDatabase.LoadAssetAtPath<Material>("Assets/Castle/Materials/CastleStone.mat");
   stone=new Material[3];
   for(int i=0;i<1;i++)
   {
    var m=new Material(source){name="StoneGrain_"+i,enableInstancing=true};
    Color tint=Color.white;
    m.SetColor("_BaseColor",tint);m.SetColor("_Color",tint);
    m.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture>(Root+"/Textures/StoneGrain_Albedo.png"));
    m.SetTextureScale("_BaseMap",Vector2.one);
    m.SetTexture("_BumpMap",AssetDatabase.LoadAssetAtPath<Texture>(Root+"/Textures/StoneGrain_Normal.png"));
    m.EnableKeyword("_NORMALMAP");m.SetFloat("_BumpScale",1.25f);m.SetFloat("_Smoothness",.12f);m.SetFloat("_Metallic",0);
    stone[i]=Store(m,Root+"/Materials/"+m.name+".mat");
   }
   stone[1]=stone[0];stone[2]=stone[0];
  }
  static GameObject Child(GameObject parent,string name)
  {var g=new GameObject(name);g.transform.SetParent(parent.transform,false);return g;}
  static void Static(GameObject go)
  {
   foreach(Transform t in go.GetComponentsInChildren<Transform>())
    GameObjectUtility.SetStaticEditorFlags(t.gameObject,StaticEditorFlags.BatchingStatic|StaticEditorFlags.OccluderStatic|StaticEditorFlags.OccludeeStatic);
  }
  static Mesh LowBrick(int weatherSeed=0,int longEdgeSegments=4,bool simplified=false)
  {
   var vertices=new List<Vector3>();var uv=new List<Vector2>();var indices=new List<int>();
   Action<Vector3[],Vector3> face=(points,outward)=>
   {
    outward=outward.normalized;
    if(Vector3.Dot(Vector3.Cross(points[1]-points[0],points[2]-points[0]),outward)<0)Array.Reverse(points);
    // UV projection must follow the face normal, not the radial vector from the brick centre.
    // At a corner those directions differ and radial projection collapses one UV axis.
    outward=Vector3.Cross(points[1]-points[0],points[2]-points[0]).normalized;
    int first=vertices.Count;
    foreach(var p in points){vertices.Add(p);uv.Add(Mathf.Abs(outward.y)>.6f?new Vector2(p.x,p.z)*2:Mathf.Abs(outward.x)>.6f?new Vector2(p.z,p.y)*2:new Vector2(p.x,p.y)*2);}
    for(int i=1;i<points.Length-1;i++)indices.AddRange(new[]{first,first+i,first+i+1});
   };
   var rings=new Vector3[4][];
   for(int k=0;k<4;k++)
   {
    float inset=k==0 || k==3?.018f:0,y=k==0?0:k==1?.022f:k==2?.478f:.5f;
    float a=-.5f+inset,b=.5f-inset,c=inset,d=1-inset,cut=.025f;
    rings[k]=new[]{new Vector3(a+cut,y,c),new Vector3(b-cut,y,c),new Vector3(b,y,c+cut),new Vector3(b,y,d-cut),
     new Vector3(b-cut,y,d),new Vector3(a+cut,y,d),new Vector3(a,y,d-cut),new Vector3(a,y,c+cut)};
   }
   if(weatherSeed!=0)
   {
    // Add perimeter midpoints so edge wear changes the silhouette along each side,
    // rather than merely moving the four corners of an otherwise straight box.
    for(int k=0;k<4;k++)
    {
     var expanded=new List<Vector3>();
     for(int j=0;j<8;j++)
     {
      int segments=j%2==0?longEdgeSegments:1;
      for(int part=0;part<segments;part++)
      {
       float offset=part==0?0:.18f*Mathf.Sin(weatherSeed*2.3f+j*1.7f+part*2.1f);
       expanded.Add(Vector3.Lerp(rings[k][j],rings[k][(j+1)%8],(part+offset)/segments));
      }
     }
     rings[k]=expanded.ToArray();
    }
    var edgeRandom=new System.Random(weatherSeed*7919);
    for(int j=0;j<rings[0].Length;j++)
    {
     // Alternate broad, shallow lobes along the long edges, with per-brick variation.
     // No cavities or disconnected pieces: the centre remains a single solid stone.
     float middleWear=.025f*(.5f+.5f*Mathf.Sin(j*1.7f+weatherSeed));
     float wearX=.02f+(float)edgeRandom.NextDouble()*.075f+middleWear;
     float wearZ=.02f+(float)edgeRandom.NextDouble()*.075f+middleWear;
     float lower=.025f+(float)edgeRandom.NextDouble()*.065f;
     float upper=.025f+(float)edgeRandom.NextDouble()*.065f;
     for(int k=0;k<4;k++)
     {
      Vector3 p=rings[k][j];float edgeFactor=k==0 || k==3?1:.30f;
      float radialScale=1-Mathf.Min(.19f,wearX+wearZ)*edgeFactor;
      p.x*=radialScale;p.z=.5f+(p.z-.5f)*radialScale;
      if(k==1)p.y=lower;if(k==2)p.y=.5f-upper;
      if(k==3)p.y=.5f-upper*.65f;
      // Broad faces stay intact; only the perimeter/bevel varies by a few centimetres.
      // The inset landing face is flat; the narrow outer lip has uneven height.
      rings[k][j]=p;
     }
    }
   }
   int ringCount=rings[0].Length;
   var topInner=rings[3].Select(p=>new Vector3(p.x*.8f,.5f,.5f+(p.z-.5f)*.8f)).ToArray();
   // Centre fans safely triangulate the slightly concave, but star-shaped, perimeter.
   for(int j=0;j<ringCount;j++)
   {
    face(new[]{new Vector3(0,0,.5f),rings[0][j],rings[0][(j+1)%ringCount]},Vector3.down);
    if(weatherSeed==0 || simplified)face(new[]{new Vector3(0,.5f,.5f),rings[3][j],rings[3][(j+1)%ringCount]},Vector3.up);
    else
    {
     int next=(j+1)%ringCount;
     face(new[]{new Vector3(0,.5f,.5f),topInner[j],topInner[next]},Vector3.up);
     face(new[]{topInner[j],topInner[next],rings[3][next],rings[3][j]},Vector3.up);
    }
   }
   // Keep the broad side faces and bevel silhouette identical across near/mid LODs.
   // Joining the inset end rings exposes the backing core and changes face lighting.
   // Medium LOD simplifies only the upper cap, not the outward-facing bands.
   for(int k=0;k<3;k++)for(int j=0;j<ringCount;j++)
   {
    int bottom=k,top=k+1;
    var q=new[]{rings[bottom][j],rings[bottom][(j+1)%ringCount],rings[top][(j+1)%ringCount],rings[top][j]};
    face(q,q.Aggregate(Vector3.zero,(sum,v)=>sum+v)/4-new Vector3(0,.25f,.5f));
   }
   var mesh=new Mesh{name="Brick_Worn_Render"};mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(indices,0);
   mesh.RecalculateNormals();mesh.RecalculateTangents();mesh.RecalculateBounds();return mesh;
  }
  static Mesh MakeCore()
  {
   var v=new List<Vector3>();var uv=new List<Vector2>();var t=new List<int>();
   for(int axis=0;axis<3;axis++)for(int sign=-1;sign<=1;sign+=2)
   {
    var p=new Vector3[4];int j=0;
    foreach(var c in new[]{new Vector2(-.5f,-.5f),new Vector2(.5f,-.5f),new Vector2(.5f,.5f),new Vector2(-.5f,.5f)})
    {Vector3 a=Vector3.zero;a[axis]=sign*.5f;a[(axis+1)%3]=c.x;a[(axis+2)%3]=c.y;p[j++]=a;}
    Vector3 n=Vector3.zero;n[axis]=sign;
    if(Vector3.Dot(Vector3.Cross(p[1]-p[0],p[2]-p[0]),n)<0)Array.Reverse(p);
    int start=v.Count;foreach(var a in p){v.Add(a);uv.Add(new Vector2(a[(axis+1)%3],a[(axis+2)%3]));}
    t.AddRange(new[]{start,start+1,start+2,start,start+2,start+3});
   }
   var mesh=new Mesh{name="MasonryCore"};mesh.SetVertices(v);mesh.SetUVs(0,uv);mesh.SetTriangles(t,0);
   mesh.RecalculateNormals();mesh.RecalculateTangents();mesh.RecalculateBounds();return mesh;
  }
  static void BrickLibrary()
  {
   bricks=new Mesh[BrickNames.Length];
   renderBricks=new Mesh[3][];
   masonryCore=Store(MakeCore(),Root+"/Meshes/MasonryCore.asset");
   var low=Store(LowBrick(),Root+"/Meshes/Bricks/Brick_Worn_Render.asset");
   // At distant LOD retain the individual masonry pattern with only 12 triangles per unit.
   var distant=MakeCore();var distantVertices=distant.vertices;
   var distantNormals=distant.normals;var distantUV=new Vector2[distantVertices.Length];
   for(int i=0;i<distantVertices.Length;i++)
   {
    // Match the broad face of the worn brick rather than filling its full cell.
    // Otherwise the far cubes erase the mortar/shadow gaps and brighten the wall.
    Vector3 p=distantVertices[i];p.x*=.95f;p.y=p.y*.46f+.25f;p.z=p.z*.95f+.5f;
    distantVertices[i]=p;Vector3 n=distantNormals[i];
    // Same projection, scale and local origin as LowBrick/MakeBrick. The core cube
    // UVs used swapped axes on Y faces and a different texel density on X/Z faces.
    distantUV[i]=Mathf.Abs(n.y)>.6f?new Vector2(p.x,p.z)*2:Mathf.Abs(n.x)>.6f?new Vector2(p.z,p.y)*2:new Vector2(p.x,p.y)*2;
   }
   distant.vertices=distantVertices;distant.uv=distantUV;
   distant.RecalculateTangents();distant.RecalculateBounds();
   var farBrick=Store(distant,Root+"/Meshes/Bricks/Brick_Distant_Render.asset");
   var baseMeshes=new Mesh[6];
   var baseMidMeshes=new Mesh[6];
   for(int i=0;i<6;i++)baseMeshes[i]=Store(LowBrick(i+1),Root+"/Meshes/Bricks/"+BrickNames[8+i]+".asset");
   for(int i=0;i<6;i++)baseMidMeshes[i]=Store(LowBrick(i+1,4,true),Root+"/Meshes/Bricks/"+BrickNames[8+i]+"_RenderLOD1.asset");
   for(int lod=0;lod<3;lod++)
   {
    renderBricks[lod]=new Mesh[BrickNames.Length];
    for(int k=0;k<BrickNames.Length;k++)
    {
     // Both reductions derive from precisely the same LOD0 surface, not new SDF samples.
     renderBricks[lod][k]=lod==0?(k==0?low:k>=8?baseMidMeshes[k-8]:
      Store(MakeBrick(k,0),Root+"/Meshes/Bricks/"+BrickNames[k]+"_RenderLOD0.asset")):
      Store(CastleBrickDecimator.Reduce(renderBricks[0][k],lod),Root+"/Meshes/Bricks/"+BrickNames[k]+"_RenderLOD"+lod+".asset");
    }
   }
   for(int i=0;i<bricks.Length;i++)
   {
    bricks[i]=i>=8?baseMeshes[i-8]:Store(MakeBrick(i),Root+"/Meshes/Bricks/"+BrickNames[i]+".asset");
    var g=new GameObject(BrickNames[i]);var visual=Child(g,"Visuals");
    visual.AddComponent<MeshFilter>().sharedMesh=bricks[i];visual.AddComponent<MeshRenderer>().sharedMaterial=stone[0];
    var col=Child(g,"Colliders").AddComponent<MeshCollider>();col.sharedMesh=bricks[i];
    Static(g);PrefabUtility.SaveAsPrefabAsset(g,Root+"/Prefabs/Bricks/"+g.name+".prefab");UnityEngine.Object.DestroyImmediate(g);
   }
  }
  sealed class Assembly
  {
   public readonly string name;
   public readonly GameObject root,colliders;
   readonly List<CombineInstance>[][] parts=Enumerable.Range(0,3).Select(_=>
    Enumerable.Range(0,3).Select(i=>new List<CombineInstance>()).ToArray()).ToArray();
   readonly System.Random rng;
   readonly System.Random variationRng;
   public int brickCount;
   readonly List<Bounds> solidBackings=new List<Bounds>();
   public Assembly(string name,int seed)
   {this.name=name;rng=new System.Random(seed);variationRng=new System.Random(seed^0x51A7);root=new GameObject(name);colliders=Child(root,"Colliders");}
   public void Box(Vector3 min,Vector3 max)
   {var c=Child(colliders,"SmoothCollision").AddComponent<BoxCollider>();c.center=(min+max)*.5f;c.size=max-min;}
   public void Brick(Vector3 min,Vector3 size,int kind=-1,bool rear=false)
   {
    if(kind<0)kind=rng.Next(bricks.Length);
    // Replace 95% of ordinary intact units with one of six intact, edge-weathered bases.
    if(kind==0 && variationRng.NextDouble()<.95)kind=8+variationRng.Next(6);
    int variant=variationRng.Next(8);bool upsideDown=variationRng.Next(2)==1;
    float yaw=(rear?180:0)+(kind>=8?variationRng.Next(4)*90:0);
    Quaternion rot=Quaternion.Euler(0,yaw,upsideDown?180:0);
    Vector3 pos=min+size*.5f;
    // Rotate the unit brick before fitting the masonry cell: 90-degree turns must
    // not swap the cell's world-space width/depth or break the snapping grid.
    rng.Next(3);int material=0;var matrix=Matrix4x4.TRS(pos,Quaternion.identity,new Vector3(size.x,size.y/.5f,size.z))*Matrix4x4.Rotate(rot)*
     Matrix4x4.Translate(new Vector3(0,-.25f,-.5f));
    for(int lod=0;lod<3;lod++)parts[lod][material].Add(new CombineInstance{mesh=Variation(renderBricks[lod][kind],variant),transform=matrix});
    brickCount++;
   }
   public void Fill(Vector3 min,Vector3 max,bool worn=false)
   {
    int rows=Mathf.Max(1,Mathf.RoundToInt((max.y-min.y)/.5f));float h=(max.y-min.y)/rows;
    int depths=Mathf.Max(1,Mathf.CeilToInt(max.z-min.z));float d=(max.z-min.z)/depths;
    for(int y=0;y<rows;y++)for(int z=0;z<depths;z++)
    {
     float x=min.x;bool first=true;
     while(x<max.x-.001f)
     {
      float w=Mathf.Min(first && y%2==1?.5f:1,max.x-x);first=false;
      const float gap=.003f;
      bool exposed=z==0 || z==depths-1 || x==min.x || x+w>=max.x-.01f;
      // Most load-bearing masonry remains whole; weathering is concentrated in patches.
      double decay=rng.NextDouble();bool ruin=name.StartsWith("Damaged");
      int kind=0;
      if(exposed && !worn && decay<(ruin?.50:.22))
       kind=decay<(ruin?.12:.025)?3+rng.Next(3):new[]{1,2,6,7}[rng.Next(4)];
      // Generate only the shell, not buried interior masonry. Preserve the random sequence.
      if(exposed || y==0 || y==rows-1)
       Brick(new Vector3(x+gap,min.y+y*h+gap,min.z+z*d+gap),new Vector3(w-gap*2,h-gap*2,d-gap*2),kind,z==depths-1 && z!=0);
      else rng.Next(3);
      x+=w;
     }
    }
    // Recessed solid backing fills the dark see-through gaps without hiding the worn edges.
    // Each Fill region gets its own core, preserving the deliberate crack and ruined silhouette.
    Vector3 inset=new Vector3(Mathf.Min(.12f,(max.x-min.x)*.2f),Mathf.Min(.07f,(max.y-min.y)*.2f),Mathf.Min(.12f,(max.z-min.z)*.2f));
    var coreMatrix=Matrix4x4.TRS((min+max)*.5f,Quaternion.identity,max-min-inset*2);
    // Strictly interior triangles are invisible from every exterior camera angle.
    // Shrink the occluder slightly so none of its boundary faces are removed.
    solidBackings.Add(new Bounds((min+max)*.5f,max-min-inset*2-Vector3.one*.002f));
    for(int lod=0;lod<3;lod++)parts[lod][0].Add(new CombineInstance{mesh=masonryCore,transform=coreMatrix});
    Box(min,max);
   }
   public void Finish()
   {
    var levels=new LOD[3];
    for(int lod=0;lod<3;lod++)
    {
     var meshes=new List<Mesh>();var combines=new List<CombineInstance>();var usedMaterials=new List<Material>();
     for(int i=0;i<3;i++)
     {
      if(parts[lod][i].Count==0)continue;
      var sub=new Mesh{indexFormat=IndexFormat.UInt32};sub.CombineMeshes(parts[lod][i].ToArray(),true,true);meshes.Add(sub);
      combines.Add(new CombineInstance{mesh=sub,transform=Matrix4x4.identity});usedMaterials.Add(stone[i]);
     }
     var mesh=new Mesh{name=name+"_LOD"+lod,indexFormat=IndexFormat.UInt32};mesh.CombineMeshes(combines.ToArray(),false,true);mesh.RecalculateBounds();
     // Occluded geometry contributes nothing at any LOD, including shadow passes.
     // Retain exterior vertex attributes verbatim to preserve lighting at transitions.
     RemoveBuriedFaces(mesh);
     mesh=Store(mesh,Root+"/Meshes/"+name+(lod==0?"":"_LOD"+lod)+".asset");foreach(var temp in meshes)UnityEngine.Object.DestroyImmediate(temp);
     var visual=Child(root,lod==0?"Visuals_CombinedSmallBricks":"Visuals_LOD"+lod);visual.AddComponent<MeshFilter>().sharedMesh=mesh;
     var renderer=visual.AddComponent<MeshRenderer>();renderer.sharedMaterials=usedMaterials.ToArray();
     levels[lod]=new LOD(lod==0?.35f:lod==1?.12f:.003f,new Renderer[]{renderer});
    }
    var group=root.AddComponent<LODGroup>();group.SetLODs(levels);group.RecalculateBounds();
    Static(root);var asset=PrefabUtility.SaveAsPrefabAsset(root,Root+"/Prefabs/"+name+".prefab");
    AssetDatabase.SetLabels(asset,new[]{"CastleWallKit_BrickBuilt","BottomFrontPivot","Grid_0.1m"});
    modules.Add(asset);UnityEngine.Object.DestroyImmediate(root);
   }
   void RemoveBuriedFaces(Mesh mesh)
   {
    var vertices=mesh.vertices;var normals=mesh.normals;var uv=mesh.uv;var tangents=mesh.tangents;
    var kept=new List<int>();var indices=mesh.triangles;
    for(int i=0;i<indices.Length;i+=3)
    {
     Vector3 a=vertices[indices[i]],b=vertices[indices[i+1]],c=vertices[indices[i+2]];
     bool buried=false;
     foreach(var box in solidBackings)
      if(box.Contains(a)&&box.Contains(b)&&box.Contains(c)){buried=true;break;}
     if(!buried)kept.AddRange(new[]{indices[i],indices[i+1],indices[i+2]});
    }
    var remap=new Dictionary<int,int>();var v=new List<Vector3>();var n=new List<Vector3>();var st=new List<Vector2>();var t=new List<Vector4>();
    for(int i=0;i<kept.Count;i++)
    {
     int source=kept[i],destination;
     if(!remap.TryGetValue(source,out destination))
     {destination=v.Count;remap.Add(source,destination);v.Add(vertices[source]);n.Add(normals[source]);st.Add(uv[source]);t.Add(tangents[source]);}
     kept[i]=destination;
    }
    mesh.Clear();mesh.SetVertices(v);mesh.SetNormals(n);mesh.SetUVs(0,st);mesh.SetTangents(t);mesh.SetTriangles(kept,0);mesh.RecalculateBounds();
   }
  }
  static string Variant(string n,int i){return i==0?n:n+(i==1?"_B":"_C");}
  static void ModuleLibrary()
  {
   for(int v=0;v<3;v++)
   {
    var a=new Assembly(Variant("WallModule",v),100+v);a.Fill(new Vector3(-3,0,0),new Vector3(3,6,5));a.Finish();
    a=new Assembly(Variant("DamagedWallModule",v),200+v);
    float[][] profile={new[]{6f,5.5f,4f,3.5f,5f,6f},new[]{6f,4.5f,3f,4f,5.5f,6f},new[]{6f,5f,3.5f,4.5f,5f,6f}};
    for(int x=0;x<6;x++)a.Fill(new Vector3(x-3,0,0),new Vector3(x-2,profile[v][x],5));a.Finish();
   }
   var c=new Assembly("CrackedWallModule",300);
   c.Fill(new Vector3(-3,0,0),new Vector3(3,2.5f,5));c.Fill(new Vector3(-3,3,0),new Vector3(3,6,5));
   c.Fill(new Vector3(-3,2.5f,0),new Vector3(-2,3,5));c.Fill(new Vector3(2,2.5f,0),new Vector3(3,3,5));
   c.Fill(new Vector3(-2,2.5f,2),new Vector3(2,3,5));c.Finish();
   float[] widths={2,3,5},heights={.6f,.8f,1},depths={1.5f,2,3};string[] sizes={"Small","Medium","Large"};
   for(int s=0;s<3;s++)for(int v=0;v<3;v++)
   {
    var a=new Assembly(Variant("StoneLedge_"+sizes[s],v),400+s*10+v);
    a.Fill(new Vector3(-widths[s]/2,0,0),new Vector3(widths[s]/2,heights[s]-.12f,depths[s]));
    a.Fill(new Vector3(-widths[s]/2,heights[s]-.12f,0),new Vector3(widths[s]/2,heights[s],depths[s]),true);a.Finish();
   }
   var b=new Assembly("ButtressModule",500);
   b.Fill(new Vector3(-1.5f,0,0),new Vector3(1.5f,1,3));b.Fill(new Vector3(-1.2f,1,.3f),new Vector3(1.2f,3,3));
   b.Fill(new Vector3(-.9f,3,.6f),new Vector3(.9f,6,3));b.Finish();
   b=new Assembly("StoneCorbel",501);
   for(int i=0;i<4;i++){float w=.6f+i*.3f;b.Fill(new Vector3(-w/2,i*.25f,.9f-i*.3f),new Vector3(w/2,(i+1)*.25f,1.5f),true);}b.Finish();
   b=new Assembly("StoneCorniceModule",502);
   for(int i=0;i<3;i++)b.Fill(new Vector3(-3,i*.2f,.4f-i*.2f),new Vector3(3,(i+1)*.2f,1.5f),true);b.Finish();
   b=new Assembly("BattlementModule",503);b.Fill(new Vector3(-3,0,0),new Vector3(3,.5f,.8f));
   for(int i=0;i<3;i++)b.Fill(new Vector3(-3+i*2,.5f,0),new Vector3(-1.8f+i*2,1.5f,.8f));b.Finish();
   b=new Assembly("WallTopModule",504);b.Fill(new Vector3(-3,0,0),new Vector3(3,.5f,5),true);b.Finish();
   for(int v=0;v<3;v++)
   {
    b=new Assembly(Variant("RubbleModule",v),600+v);var rng=new System.Random(v+15);
    for(int i=0;i<6+v*2;i++)
    {
     Vector3 min=new Vector3((float)rng.NextDouble()*2-1,0,(float)rng.NextDouble()*2);
     Vector3 size=new Vector3(.35f+(float)rng.NextDouble()*.5f,.2f+(float)rng.NextDouble()*.2f,.4f);
     b.Brick(min,size,3+i%3);b.Box(min,min+size);
    }b.Finish();
   }
  }
  static void Label(GameObject parent,string text,Vector3 p,float size=.13f)
  {
   var g=Child(parent,text);g.transform.localPosition=p;g.transform.rotation=Quaternion.Euler(65,0,0);
   var t=g.AddComponent<TextMesh>();t.text=text;t.characterSize=size;t.fontSize=48;t.anchor=TextAnchor.MiddleCenter;t.color=new Color(.9f,.85f,.7f);
  }
  static GameObject Place(GameObject prefab,GameObject parent,Vector3 p)
  {
   var g=(GameObject)PrefabUtility.InstantiatePrefab(prefab,work);g.transform.SetParent(parent.transform,false);g.transform.localPosition=p;return g;
  }
  static void Place(string name,GameObject parent,Vector3 p){Place(modules.First(m=>m.name==name),parent,p);}
  static void Display()
  {
   var root=new GameObject("CastleWallKit_BrickBuilt");var library=Child(root,"01_IndividualBrickLibrary");
   for(int i=0;i<bricks.Length;i++)
   {
    var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/Prefabs/Bricks/"+BrickNames[i]+".prefab");
    Vector3 samplePosition=new Vector3(-10.5f+(i%8)*3,0,-12-(i/8)*3);
    Place(prefab,library,samplePosition);
    Label(library,BrickNames[i],samplePosition+new Vector3(0,.02f,-.8f),.09f);
   }
   var gallery=Child(root,"02_ModulesAssembledFromBricks");
   for(int i=0;i<modules.Count;i++)
   {Vector3 p=new Vector3(i%6*9-22.5f,0,20+i/6*10);Place(modules[i],gallery,p);Label(gallery,modules[i].name,p+new Vector3(0,.02f,-1));}
   var wall=Child(root,"03_AssembledCastleWall");
   for(int i=0;i<5;i++)
   {
    float x=(i-2)*6;Place(Variant("WallModule",i%3),wall,new Vector3(x,0,0));
    Place(i==2?"CrackedWallModule":i==4?"DamagedWallModule_B":Variant("WallModule",(i+1)%3),wall,new Vector3(x,6,0));
    if(i!=4){Place("WallTopModule",wall,new Vector3(x,12,0));Place("BattlementModule",wall,new Vector3(x,12.5f,0));Place("StoneCorniceModule",wall,new Vector3(x,11.4f,-1.3f));}
   }
   // Tall flanking towers, continuous stone bands and repeated structural buttresses
   // establish a fortress silhouette rather than a disconnected pile of broken bricks.
   foreach(float x in new[]{-18f,18f})
   {
    for(int y=0;y<3;y++)for(int z=0;z<2;z++)Place(Variant("WallModule",(y+z)%3),wall,new Vector3(x,y*6,-3+z*5));
    for(int z=0;z<2;z++)Place("WallTopModule",wall,new Vector3(x,18,-3+z*5));
    Place("BattlementModule",wall,new Vector3(x,18.5f,-3));
    var rear=Place(modules.First(m=>m.name=="BattlementModule"),wall,new Vector3(x,18.5f,7));rear.transform.rotation=Quaternion.Euler(0,180,0);
    Place("StoneCorniceModule",wall,new Vector3(x,17.4f,-4.1f));
    Place("StoneCorniceModule",wall,new Vector3(x,5.4f,-3.6f));
    Place("StoneCorniceModule",wall,new Vector3(x,11.4f,-3.6f));
    for(int side=-1;side<=1;side+=2)for(int z=0;z<2;z++)
    {
     var merlon=Place(modules.First(m=>m.name=="BattlementModule"),wall,new Vector3(x+side*3,18.5f,-.5f+z*5));
     merlon.transform.rotation=Quaternion.Euler(0,side<0?90:-90,0);
     merlon.transform.localScale=new Vector3(5f/6f,1,1);
    }
   }
   foreach(float x in new[]{-12f,-6f,6f,12f})
   {
    Place("ButtressModule",wall,new Vector3(x,0,-3));
    Place("ButtressModule",wall,new Vector3(x,6,-2.4f));
   }
   for(int i=0;i<5;i++)
   {
    float x=(i-2)*6;
    Place("StoneCorniceModule",wall,new Vector3(x,5.4f,-.7f));
    if(i!=4)
    {
     var rear=Place(modules.First(m=>m.name=="BattlementModule"),wall,new Vector3(x,12.5f,5));rear.transform.rotation=Quaternion.Euler(0,180,0);
     Place("StoneCorbel",wall,new Vector3(x-1.5f,10.4f,-1.3f));Place("StoneCorbel",wall,new Vector3(x+1.5f,10.4f,-1.3f));
    }
   }
   Place("StoneLedge_Small",wall,new Vector3(-7.5f,1.4f,-1.5f));Place("StoneLedge_Medium_B",wall,new Vector3(-4,3,-2));
   Place("StoneLedge_Large_C",wall,new Vector3(0,4.8f,-3));Place("StoneCorbel",wall,new Vector3(-1.5f,3.8f,-1.5f));
   Place("StoneCorbel",wall,new Vector3(1.5f,3.8f,-1.5f));Place("StoneLedge_Small_C",wall,new Vector3(4.5f,6.5f,-1.5f));
   Place("StoneLedge_Medium",wall,new Vector3(7.5f,8.4f,-2));Place("RubbleModule_B",wall,new Vector3(13,0,-6));
   var ground=GameObject.CreatePrimitive(PrimitiveType.Cube);ground.name="DisplayGround_BrickKit";ground.transform.SetParent(root.transform);
   ground.transform.position=new Vector3(0,-.2f,23);ground.transform.localScale=new Vector3(64,.4f,82);
   ground.GetComponent<MeshRenderer>().sharedMaterial=stone[1];
  }
  static void Validate()
  {
   if(bricks.Length!=14 || modules.Count!=24)throw new Exception("Unexpected asset count");
   foreach(var mesh in bricks)if(mesh.vertexCount<24 || mesh.triangles.Length==0)throw new Exception("Missing brick geometry");
   foreach(var module in modules)
   {
    if(module.transform.localScale!=Vector3.one)throw new Exception("Module scale changed");
    if(module.GetComponent<LODGroup>()==null || module.GetComponent<LODGroup>().GetLODs().Length!=3)throw new Exception("Missing three-level LOD");
    var near=module.GetComponent<LODGroup>().GetLODs()[0].renderers[0].GetComponent<MeshFilter>().sharedMesh;
    // Ruined modules retain exposed cross-sections on both sides of their broken columns.
    int triangleBudget=module.name.StartsWith("Damaged")?500000:300000;
    if(near.triangles.Length/3>triangleBudget)throw new Exception("Module exceeds triangle budget: "+module.name);
    if(module.GetComponentInChildren<Collider>()==null)throw new Exception("Missing collider");
   }
  }
  [MenuItem("Tools/Castle Wall Kit/Rebuild From Small Bricks")]
  public static void Build()
  {
   if(EditorApplication.isPlaying)throw new Exception("Edit Mode required");
   work=SceneManager.GetActiveScene();if(work.path!=PreviewPath)throw new Exception("Open CastleWall_ModulePreview first");
   byte[] source=System.IO.File.ReadAllBytes(Root+"/Textures/ReferenceBrick_BaseColor.png");
   // Explicitly requested replacement: remove only this kit's scene roots and asset folders.
   foreach(var g in work.GetRootGameObjects())
    if(g.name=="01_ModuleGallery__6m_MainGrid_0.1m_DetailGrid" || g.name=="02_Assembled_30m_CastleClimb" ||
       g.name=="DisplayGround" || g.name=="CastleWallKit_BrickBuilt")UnityEngine.Object.DestroyImmediate(g);
   foreach(string folder in new[]{"Prefabs","Meshes","Materials"})
   {
    string path=Root+"/"+folder;
    if(!path.StartsWith("Assets/Environment/CastleWall/"))throw new Exception("Invalid output path");
    if(!AssetDatabase.IsValidFolder(path))AssetDatabase.CreateFolder(Root,folder);
   }
   if(!AssetDatabase.IsValidFolder(Root+"/Prefabs/Bricks"))AssetDatabase.CreateFolder(Root+"/Prefabs","Bricks");
   if(!AssetDatabase.IsValidFolder(Root+"/Meshes/Bricks"))AssetDatabase.CreateFolder(Root+"/Meshes","Bricks");
   foreach(var mesh in variations.Values)UnityEngine.Object.DestroyImmediate(mesh);variations.Clear();
   modules.Clear();MaterialLibrary(source);BrickLibrary();ModuleLibrary();Display();Validate();
   foreach(var mesh in variations.Values)UnityEngine.Object.DestroyImmediate(mesh);variations.Clear();
   EditorSceneManager.MarkSceneDirty(work);if(!EditorSceneManager.SaveScene(work))throw new Exception("Preview save failed");
   long[] counts=new long[3];
   var sceneRoot=work.GetRootGameObjects().First(g=>g.name=="CastleWallKit_BrickBuilt");
   foreach(var group in sceneRoot.GetComponentsInChildren<LODGroup>())
   {
    var levels=group.GetLODs();
    for(int lod=0;lod<3;lod++)foreach(var renderer in levels[lod].renderers)
     counts[lod]+=renderer.GetComponent<MeshFilter>().sharedMesh.triangles.Length/3;
   }
   LastResult="Optimized and saved preview. Scene module triangles if all use LOD0/LOD1/LOD2: "+
    string.Join(" / ",counts.Select(n=>n.ToString()).ToArray())+". Runtime FPS not measured.";
   SceneView.RepaintAll();Debug.Log("[CastleWallKit] "+LastResult);
  }
 }
}

