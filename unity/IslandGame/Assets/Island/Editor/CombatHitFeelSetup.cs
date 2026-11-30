using UnityEditor;
using UnityEngine;

namespace IslandGame {
 // skill-vfx-hitfeel-20261129: creates (or refreshes the shader slots of) Resources/CombatHitFeel.asset with the three presets.
 // Existing preset values are kept; only a missing asset gets the code defaults.
 // hitfeel-death-20261130: also creates Resources/MobDeathTable.asset (slime death, three levels) and links it with the goo shader.
 public static class CombatHitFeelSetup {
  public const string AssetPath="Assets/Island/Resources/CombatHitFeel.asset";
  public const string DeathTablePath="Assets/Island/Resources/MobDeathTable.asset";
  [MenuItem("Tools/Island/Combat Hit Feel/Create or Refresh Profile")]
  public static string CreateOrRefresh(){
   if(EditorApplication.isPlayingOrWillChangePlaymode)return "REFUSED: play mode";
   var p=AssetDatabase.LoadAssetAtPath<CombatHitFeelProfile>(AssetPath);bool created=!p;
   if(created){p=ScriptableObject.CreateInstance<CombatHitFeelProfile>();p.presets=HitFeelTuning.Defaults();AssetDatabase.CreateAsset(p,AssetPath);}
   p.overlayShader=Shader.Find("Island/Hit Flash Overlay");p.burstShader=Shader.Find("Island/Hit Burst");p.gooShader=Shader.Find("Island/Death Goo");
   var table=AssetDatabase.LoadAssetAtPath<MobDeathTable>(DeathTablePath);bool tableCreated=!table;
   if(tableCreated){table=ScriptableObject.CreateInstance<MobDeathTable>();table.entries=MobDeathEntry.Defaults();AssetDatabase.CreateAsset(table,DeathTablePath);}
   p.deaths=table;
   EditorUtility.SetDirty(p);AssetDatabase.SaveAssets();
   return (created?"created ":"refreshed ")+AssetPath+" overlay="+(p.overlayShader?p.overlayShader.name:"MISSING")
    +" burst="+(p.burstShader?p.burstShader.name:"MISSING")+" goo="+(p.gooShader?p.gooShader.name:"MISSING")
    +" deaths="+(tableCreated?"created ":"kept ")+DeathTablePath;
  }
 }
}
