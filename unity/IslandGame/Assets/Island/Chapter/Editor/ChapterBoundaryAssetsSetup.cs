using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace IslandGame {
 // Island > Chapter > Rebuild Boundary Templates (U3, phone feedback #4): fills ChapterBoundaryAssets with, for each boundary source,
 // one placed prop of the plain itself: a root child of a NatureAuthoredChunks prefab named "<source>(Clone)", the upright one
 // (no pitch / roll) with its scale closest to 1. The template is referenced inside the chunk prefab, never copied.
 public static class ChapterBoundaryAssetsSetup {
  public const string AssetPath="Assets/Island/Resources/ChapterBoundaryAssets.asset",ChunkFolder="Assets/Island/Resources/NatureAuthoredChunks";
  public static readonly string[] Sources={"PT_Generic_Shrub_01_green","PT_Generic_Shrub_01_dead","PT_Ore_Rock_01","PT_Ore_Rock_01_split",
   "PT_Menhir_Rock_02","PT_Fruit_Tree_01_logs","PT_Fruit_Tree_01_dead","PT_Pine_Tree_03_stump","PT_Pine_Tree_03_green","PT_River_Rock_Pile_02"};
  [MenuItem("Island/Chapter/Rebuild Boundary Templates")]
  public static void RebuildMenu()=>Debug.Log(Rebuild());
  public static string Rebuild(){
   if(EditorApplication.isPlayingOrWillChangePlaymode)return "refused: Play mode";
   var best=new Dictionary<string,(GameObject go,float score,string chunk)>();
   foreach(var guid in AssetDatabase.FindAssets("t:Prefab",new[]{ChunkFolder})){
    var path=AssetDatabase.GUIDToAssetPath(guid);var chunk=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(!chunk)continue;
    foreach(Transform child in chunk.transform){var source=SourceName(child.name);if(System.Array.IndexOf(Sources,source)<0)continue;
     var e=child.localEulerAngles;float tilt=Mathf.Abs(Mathf.DeltaAngle(0,e.x))+Mathf.Abs(Mathf.DeltaAngle(0,e.z));
     float score=tilt*10+Mathf.Abs(child.localScale.x-1)+Mathf.Abs(child.localScale.y-1)+Mathf.Abs(child.localScale.z-1);
     if(!best.TryGetValue(source,out var b)||score<b.score)best[source]=(child.gameObject,score,Path.GetFileNameWithoutExtension(path));}
   }
   var asset=AssetDatabase.LoadAssetAtPath<ChapterBoundaryAssets>(AssetPath);
   if(!asset){asset=ScriptableObject.CreateInstance<ChapterBoundaryAssets>();AssetDatabase.CreateAsset(asset,AssetPath);}
   var list=new List<ChapterBoundaryAssets.Template>();var log=new List<string>();
   foreach(var s in Sources){best.TryGetValue(s,out var b);list.Add(new ChapterBoundaryAssets.Template{source=s,prefab=b.go});
    log.Add(s+(b.go?" <- chunk "+b.chunk+" score "+b.score.ToString("0.000"):" MISSING"));}
   asset.templates=list.ToArray();EditorUtility.SetDirty(asset);AssetDatabase.SaveAssets();
   return "ChapterBoundaryAssets: "+string.Join("; ",log);
  }
  // "PT_Ore_Rock_01(Clone)" / "PT_Ore_Rock_01 (3)" -> "PT_Ore_Rock_01".
  public static string SourceName(string name){
   var n=name.Replace("(Clone)","").Trim();int p=n.LastIndexOf(" (",System.StringComparison.Ordinal);
   if(p>0&&n.EndsWith(")")&&int.TryParse(n.Substring(p+2,n.Length-p-3),out _))n=n.Substring(0,p);return n;
  }
 }
}
