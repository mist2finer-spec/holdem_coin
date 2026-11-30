using UnityEngine;
namespace IslandGame {
 // Art references for the portrait HUD v5 (maintenance/ui-hud-gesture-20261129). The user's UI packages live under Assets/ThirdParty
 // (VesperHUD, GlassOrbHUD, VesperFlasks); this asset (Resources/IslandHud/v5/HudV5Art) points at them so the runtime-built HUD can use
 // them. Filled by Island > HUD v5 > Rebuild Art Asset (IslandHudV5ArtSetup). Any empty field falls back to the procedural IslandHudArt.
 public sealed class IslandHudV5Art:ScriptableObject {
  public const string ResourcePath="IslandHud/v5/HudV5Art";
  [Header("Orbs (GlassOrbUI.GlassOrbHUD prefabs)")]
  public GameObject healthOrb;public GameObject manaOrb;
  [Header("Flasks (Vesper.UI.VesperFlask prefabs: Life, Mana, Stamina, Ward, Swiftness, Focus)")]
  public GameObject[] flasks=new GameObject[6];
  [Header("Skill slots A-D (Ember, Frost, Gale, Storm) + pressed/disabled")]
  public Sprite[] skills=new Sprite[4];public Sprite[] skillsPressed=new Sprite[4];public Sprite[] skillsDisabled=new Sprite[4];
  [Header("Buttons")]
  public Sprite jump,jumpPressed,jumpDisabled,dash,dashPressed,dashDisabled;
  [Header("Stick and shapes")]
  public Sprite stickBase,stickThumb,round,skillRim;
  public static IslandHudV5Art Load()=>Resources.Load<IslandHudV5Art>(ResourcePath);
 }
}
