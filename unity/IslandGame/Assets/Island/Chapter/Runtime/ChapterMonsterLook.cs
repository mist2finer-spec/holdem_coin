using UnityEngine;

namespace IslandGame {
 // Proposal A on one chapter monster: swaps its skin to the smoothed mesh and the PG character-layer materials (with the PG-style
 // outline slot) while ChapterLookSettings.monsterRule is on; the tone B prefab look otherwise. Refresh re-reads the switch.
 public sealed class ChapterMonsterLook : MonoBehaviour {
  ChapterLookSettings settings;
  ChapterLookSettings.Monster entry;
  SkinnedMeshRenderer skin;
  Mesh firstMesh;
  Material[] firstMaterials;

  public void Initialize(ChapterLookSettings look, string species) {
   settings = look;
   entry = look ? look.Find(species) : null;
   skin = GetComponentInChildren<SkinnedMeshRenderer>(true);
   if (!skin) return;
   firstMesh = skin.sharedMesh;
   firstMaterials = skin.sharedMaterials;
   Refresh();
  }

  public bool Active => settings && settings.monsterRule && entry != null && entry.mesh && entry.materials.Length > 0;

  public void Refresh() {
   if (!skin) return;
   bool on = Active;
   skin.sharedMesh = on ? entry.mesh : firstMesh;
   skin.sharedMaterials = on ? entry.materials : firstMaterials;
  }
 }
}
