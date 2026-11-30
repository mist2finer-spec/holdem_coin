using System.IO;
using UnityEditor;
using UnityEngine;

namespace IslandGame {
 // Island > Chapter > Rebuild HUD Data: copies the kernel chapter JSON (repo src/lib/chapter/data/chapter1.json, written by
 // scripts/rpg/import-chapter-design.mjs) into Assets/Island/Chapter/Data and points Resources/IslandHud/Chapter/ChapterHudAssets at it.
 // Run after the chapter data changes; ChapterHudTests fails while the copy is stale.
 public static class ChapterHudAssetsSetup {
  public const string DataPath="Assets/Island/Chapter/Data/chapter1.json";
  const string AssetPath="Assets/Island/Resources/IslandHud/Chapter/ChapterHudAssets.asset";
  // Assets -> IslandGame -> unity -> repo root.
  public static string KernelDataFile=>Path.GetFullPath(Path.Combine(Application.dataPath,"../../../src/lib/chapter/data/chapter1.json"));
  [MenuItem("Island/Chapter/Rebuild HUD Data")]
  public static string Rebuild(){
   if(EditorApplication.isPlayingOrWillChangePlaymode)return "REFUSED: play mode";
   var source=KernelDataFile;if(!File.Exists(source))return "MISSING "+source;
   Directory.CreateDirectory(Path.GetDirectoryName(DataPath));File.Copy(source,DataPath,true);AssetDatabase.ImportAsset(DataPath);
   Directory.CreateDirectory(Path.GetDirectoryName(AssetPath));
   var assets=AssetDatabase.LoadAssetAtPath<ChapterHudAssets>(AssetPath);bool created=!assets;
    if(created)assets=ScriptableObject.CreateInstance<ChapterHudAssets>();
   assets.chapterData=AssetDatabase.LoadAssetAtPath<TextAsset>(DataPath);
   if(created)AssetDatabase.CreateAsset(assets,AssetPath);else EditorUtility.SetDirty(assets);AssetDatabase.SaveAssets();
   return (created?"created ":"updated ")+AssetPath+" data="+(assets.chapterData?assets.chapterData.text.Length:-1);
  }
 }
}
