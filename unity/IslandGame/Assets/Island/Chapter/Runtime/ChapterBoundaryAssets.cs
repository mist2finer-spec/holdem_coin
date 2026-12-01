using System;
using UnityEngine;

namespace IslandGame {
 // Asset bundle of the chapter's visible walk boundary (U3, phone feedback #4; OOP rule 7: the one Resources path of this feature).
 // Each template is a placed prop of the plain itself (a root child of a NatureAuthoredChunks prefab, picked by Island > Chapter >
 // Rebuild Boundary Templates, ChapterBoundaryAssetsSetup): the same meshes, materials and LODs as the props around it. Not a copy.
 public sealed class ChapterBoundaryAssets:ScriptableObject {
  public const string ResourcePath="ChapterBoundaryAssets";
  [Serializable] public struct Template{public string source;public GameObject prefab;}
  public Template[] templates=Array.Empty<Template>();
  public static ChapterBoundaryAssets Load()=>Resources.Load<ChapterBoundaryAssets>(ResourcePath);
  // The template of a source prop name (data.json boundary[].source), null when missing.
  public GameObject Find(string source){
   if(templates==null||string.IsNullOrEmpty(source))return null;
   foreach(var t in templates)if(t.source==source)return t.prefab;return null;
  }
 }
}
