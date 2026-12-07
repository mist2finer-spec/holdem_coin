using UnityEngine;

namespace IslandGame {
 // Proposal C in the chapter field: the diorama's directional key and fill take the shared key / fill colour of
 // ChapterLookSettings while commonLight is on (the town uses the same colours through WillowfordStageLook). Lives on its own
 // child of the field root; destroying it puts the diorama colours back.
 public sealed class ChapterCommonLight : MonoBehaviour {
  ChapterLookSettings settings;
  Light[] lights;
  Color[] first;
  bool[] key;

  public static ChapterCommonLight Attach(Transform root, ChapterLookSettings look) {
   var go = new GameObject("Chapter common light");
   go.transform.SetParent(root, false);
   var common = go.AddComponent<ChapterCommonLight>();
   common.Initialize(root, look);
   return common;
  }

  void Initialize(Transform root, ChapterLookSettings look) {
   settings = look;
   var found = root.GetComponentsInChildren<Light>();
   int count = 0;
   foreach (var light in found) if (light.type == LightType.Directional) count++;
   lights = new Light[count];
   first = new Color[count];
   key = new bool[count];
   count = 0;
   foreach (var light in found) {
    if (light.type != LightType.Directional) continue;
    lights[count] = light;
    first[count] = light.color;
    key[count] = light.name.Contains("warm key") || light == RenderSettings.sun;
    count++;
   }
   Refresh();
  }

  public void Refresh() {
   bool on = settings && settings.commonLight;
   for (int i = 0; i < lights.Length; i++) {
    if (!lights[i]) continue;
    lights[i].color = !on ? first[i] : key[i] ? settings.keyColor : settings.fillColor;
   }
  }

  void OnDestroy() {
   if (lights == null) return;
   for (int i = 0; i < lights.Length; i++) if (lights[i]) lights[i].color = first[i];
  }
 }
}
