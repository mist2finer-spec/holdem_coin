using UnityEngine;

namespace IslandGame {
 // The road of a chapter tile drawn on its scenery (1e): the corridors' worn earth painted into the terrain splat and the source grass
 // removed where the earth is. No TerrainData asset is written: the paint goes into a runtime copy (Object.Instantiate) of the data the
 // Terrain shows when the tile is set up (the battle diorama look's DioramaTerrain palette, or the authored data without it), and that
 // data goes back on Dispose. The earth is the terrain's own unused second layer (diorama GroundLayer1 / Polytope Ground_Layer_01) on a
 // runtime layer copy, warmed through its diffuse remap.
 public sealed class ChapterGroundDressing : System.IDisposable {
  public static readonly string[] EarthLayerNames={"GroundLayer1","Ground_Layer_01"};
  // URP terrain albedo = texture x remap max: Polytope's grey-olive ground warmed toward trodden earth.
  public static readonly Vector4 EarthRemapMax=new Vector4(1.6f,1.3f,.88f,1);
  readonly Terrain terrain;readonly TerrainCollider collider;readonly TerrainData original;readonly SourceEnvironmentGrass grass;
  TerrainData painted;TerrainLayer earth;readonly System.Collections.Generic.List<TerrainLayer> toned=new System.Collections.Generic.List<TerrainLayer>();
  public readonly ChapterPathMask Mask;
  public bool Shown{get;private set;}
  public int PaintedTexels{get;private set;}
  public TerrainData PaintedData=>painted;
  public int HiddenGrass=>grass?grass.HiddenCount:0;

  ChapterGroundDressing(Terrain terrain,SourceEnvironmentGrass grass,ChapterPathMask mask){
   this.terrain=terrain;this.grass=grass;Mask=mask;collider=terrain.GetComponent<TerrainCollider>();original=terrain.terrainData;
  }
  // null when the tile has no terrain or no corridor. Call after the presentation look has chosen the terrain data (Battle3DView: Configure).
  public static ChapterGroundDressing Apply(NatureAuthoredEnvironment scenery,ChapterMapView map){
   if(!scenery||!scenery.Ground||!scenery.Ground.terrainData||map==null||map.Corridors.Count==0)return null;
   var dressing=new ChapterGroundDressing(scenery.Ground,scenery.Grass,new ChapterPathMask(map));dressing.SetShown(true);return dressing;
  }
  // Review toggle (before / after on the same frame): off puts back the authored terrain and every hidden grass point.
  public void SetShown(bool on){
   if(on==Shown||!terrain)return;Shown=on;
   if(on){if(!painted)painted=Paint();if(painted)Use(painted);if(grass)grass.Hide(Mask);}
   else{Use(original);if(grass)grass.Restore();}
  }
  void Use(TerrainData data){terrain.terrainData=data;if(collider)collider.terrainData=data;}
  static int EarthIndex(TerrainData data){
   var layers=data.terrainLayers;foreach(var name in EarthLayerNames)for(int i=0;i<layers.Length;i++)if(layers[i]&&layers[i].name==name)return i;return -1;
  }

  TerrainData Paint(){
   int layer=EarthIndex(original);if(layer<0){Debug.LogWarning("Chapter road: terrain data "+original.name+" has no earth layer");return null;}
   var copy=Object.Instantiate(original);copy.name=original.name+" · chapter road";
   var layers=copy.terrainLayers;earth=Object.Instantiate(layers[layer]);earth.name=layers[layer].name+" · chapter road";earth.diffuseRemapMax=EarthRemapMax;
   layers[layer]=earth;ChapterLook.Mute(layers,toned);copy.terrainLayers=layers;PaintedTexels=PaintRect(copy,layer);return copy;
  }
  // Paints the mask's bounding rectangle only. New earth = e + (1 - e) x old earth; every other layer is scaled by (1 - e).
  int PaintRect(TerrainData data,int layer){
   var b=Mask.Bounds;Vector3 origin=terrain.GetPosition(),size=data.size;int res=data.alphamapResolution,n=data.alphamapLayers;
   int x0=Mathf.Clamp(Mathf.FloorToInt((b.xMin-origin.x)/size.x*res),0,res-1),x1=Mathf.Clamp(Mathf.CeilToInt((b.xMax-origin.x)/size.x*res),0,res-1);
   int z0=Mathf.Clamp(Mathf.FloorToInt((b.yMin-origin.z)/size.z*res),0,res-1),z1=Mathf.Clamp(Mathf.CeilToInt((b.yMax-origin.z)/size.z*res),0,res-1);
   int w=x1-x0+1,h=z1-z0+1,count=0;if(w<=1||h<=1)return 0;
   var a=data.GetAlphamaps(x0,z0,w,h);
   for(int j=0;j<h;j++){
    float z=origin.z+(z0+j+.5f)*size.z/res;
    for(int i=0;i<w;i++){
     float e=Mask.Weight(origin.x+(x0+i+.5f)*size.x/res,z);if(e<=0)continue;count++;
     for(int k=0;k<n;k++)a[j,i,k]=k==layer?e+(1-e)*a[j,i,k]:(1-e)*a[j,i,k];
    }
   }
   data.SetAlphamaps(x0,z0,a);return count;
  }
  public void Dispose(){
   if(terrain&&Shown)Use(original);if(grass&&Shown)grass.Restore();Shown=false;
   if(painted)Object.Destroy(painted);if(earth)Object.Destroy(earth);painted=null;earth=null;
   foreach(var layer in toned)if(layer)Object.Destroy(layer);toned.Clear();
  }
 }
}
