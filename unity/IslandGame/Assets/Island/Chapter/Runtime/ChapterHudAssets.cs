using UnityEngine;

namespace IslandGame {
 // Asset bundle of the chapter HUD (1d, OOP rule 7: the one Resources path of this feature). Filled by Island > Chapter > Rebuild HUD
 // Data (ChapterHudAssetsSetup): chapterData = Assets/Island/Chapter/Data/chapter1.json, a copy of the kernel's chapter JSON.
 public sealed class ChapterHudAssets:ScriptableObject {
  public const string ResourcePath="IslandHud/Chapter/ChapterHudAssets";
  public TextAsset chapterData;
  public static ChapterHudAssets Load()=>Resources.Load<ChapterHudAssets>(ResourcePath);
 }
}
