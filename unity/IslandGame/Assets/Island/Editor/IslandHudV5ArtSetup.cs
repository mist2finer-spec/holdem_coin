using System.IO;
using UnityEditor;
using UnityEngine;
namespace IslandGame {
 // Builds Resources/IslandHud/v5/HudV5Art.asset (IslandHudV5Art) from the user's UI packages under Assets/ThirdParty.
 // Run once after the packages change: Island > HUD v5 > Rebuild Art Asset. Missing files stay empty (procedural fallback).
 public static class IslandHudV5ArtSetup {
  const string AssetPath="Assets/Island/Resources/IslandHud/v5/HudV5Art.asset";
  const string Vesper="Assets/ThirdParty/VesperHUD/",Flasks="Assets/ThirdParty/VesperFlasks/Prefabs/";
  [MenuItem("Island/HUD v5/Rebuild Art Asset")]
  public static string Rebuild(){
   if(EditorApplication.isPlayingOrWillChangePlaymode)return "REFUSED: play mode";
   Directory.CreateDirectory(Path.GetDirectoryName(AssetPath));
   var art=AssetDatabase.LoadAssetAtPath<IslandHudV5Art>(AssetPath);bool created=!art;
   if(created)art=ScriptableObject.CreateInstance<IslandHudV5Art>();
   art.healthOrb=Load<GameObject>(Vesper+"Prefabs/Resources/HealthOrb.prefab");art.manaOrb=Load<GameObject>(Vesper+"Prefabs/Resources/ManaOrb.prefab");
   string[] flasks={"Life","Mana","Stamina","Ward","Swiftness","Focus"};art.flasks=new GameObject[flasks.Length];
   for(int i=0;i<flasks.Length;i++)art.flasks[i]=Load<GameObject>(Flasks+flasks[i]+".prefab");
   string[] skills={"Ember","Frost","Gale","Storm"};art.skills=new Sprite[4];art.skillsPressed=new Sprite[4];art.skillsDisabled=new Sprite[4];
   for(int i=0;i<4;i++){art.skills[i]=Load<Sprite>(Vesper+"Art/Buttons/Skills/"+skills[i]+".png");art.skillsPressed[i]=Load<Sprite>(Vesper+"Art/Buttons/States/Skills/"+skills[i]+"_Pressed.png");art.skillsDisabled[i]=Load<Sprite>(Vesper+"Art/Buttons/States/Skills/"+skills[i]+"_Disabled.png");}
   art.jump=Load<Sprite>(Vesper+"Art/Buttons/Combat/Jump.png");art.jumpPressed=Load<Sprite>(Vesper+"Art/Buttons/States/Combat/Jump_Pressed.png");art.jumpDisabled=Load<Sprite>(Vesper+"Art/Buttons/States/Combat/Jump_Disabled.png");
   art.dash=Load<Sprite>(Vesper+"Art/Buttons/Combat/Dash.png");art.dashPressed=Load<Sprite>(Vesper+"Art/Buttons/States/Combat/Dash_Pressed.png");art.dashDisabled=Load<Sprite>(Vesper+"Art/Buttons/States/Combat/Dash_Disabled.png");
   art.stickBase=Load<Sprite>(Vesper+"Art/HUD/Layers/StickBase.png");art.stickThumb=Load<Sprite>(Vesper+"Art/HUD/Layers/StickThumb.png");
   art.round=Load<Sprite>(Vesper+"Art/Buttons/Layers/Round.png");art.skillRim=Load<Sprite>(Vesper+"Art/Buttons/Layers/SkillRim.png");
   if(created)AssetDatabase.CreateAsset(art,AssetPath);else EditorUtility.SetDirty(art);AssetDatabase.SaveAssets();
   int missing=0;foreach(var f in typeof(IslandHudV5Art).GetFields()){var v=f.GetValue(art);if(v is Object o&&!o)missing++;if(v is Object[] list)foreach(var x in list)if(!x)missing++;}
   return (created?"created ":"updated ")+AssetPath+" missing="+missing;
  }
  static T Load<T>(string path) where T:Object{var o=AssetDatabase.LoadAssetAtPath<T>(path);if(!o)Debug.LogWarning("HUD v5 art missing: "+path);return o;}
 }
}
