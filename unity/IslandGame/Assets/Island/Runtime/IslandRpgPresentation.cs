using System;
using System.Collections.Generic;
using UnityEngine;
using Newtonsoft.Json.Linq;

namespace IslandGame {
 // 2026-12-07 cleanup 2: the old OnGUI hunt screen and its growth / equipment / summon / skill tree panels are gone with the
 // server hunt. What stays: the gem catalog the battle HUD reads (skill icons) and the combat input helpers of the HUD bridge.
 public sealed partial class IslandApp {
  UnityDisplayNames displayNames;
  JObject catalog;string rpgPanel="";[NonSerialized] Font rpgFont;[NonSerialized] GUISkin rpgSkin;
  readonly Dictionary<string,JObject> gems=new Dictionary<string,JObject>();
  void EnsureCatalog(){if(catalog!=null)return;var asset=Resources.Load<TextAsset>("RpgCatalog");if(!asset)return;catalog=JObject.Parse(asset.text);var names=Resources.Load<TextAsset>("UnityDisplayNames");displayNames=new UnityDisplayNames(names?JObject.Parse(names.text):null);catalog=displayNames.ApplyCatalog(catalog);
   foreach(var kind in new[]{"active","support"})foreach(var gem in catalog[kind] as JArray??new JArray()){var copy=(JObject)gem.DeepClone();copy["kind"]=kind;gems[(string)copy["id"]]=copy;}
   rpgFont=IslandFonts.CreateGuiFont();
  }
  JObject Gem(string id){JObject result;return id!=null&&gems.TryGetValue(id,out result)?result:null;}
  void SetPanel(string panel){rpgPanel=panel;rpg.Paused=panel!="";rpg.Move=0;rpg.ClearInput();}
  // Combat input is the battle HUD's (HudPage). Off the battle page the session gets no movement.
  void UpdateRpgInput(){if(rpg==null||BattleHudEnabled&&HudPage)return;rpg.Paused=rpgPanel!="";rpg.Move=0;}
  void Cast(int index){if(rpgPanel==""&&rpg.Active&&RpgContracts.CanCast(rpg.State,index))rpg.Command("tick",new JObject{{"skill",index}});}
  void Jump(string branch){rpg.Command("tick",new JObject{{"jump",true},{"branch",branch}});}
  void Evade(int direction){rpg.Command("tick",new JObject{{"dodge",true},{"x",direction}});}
  void Drink(string kind){rpg.Command("tick",new JObject{{"potion",kind}});}
  // Fallback only: the battle page is drawn by the battle HUD; this shows a way back if the HUD is ever off.
  void DrawRpg(){Button("로비",10,35,65,30,Lobby);}
 }
}
