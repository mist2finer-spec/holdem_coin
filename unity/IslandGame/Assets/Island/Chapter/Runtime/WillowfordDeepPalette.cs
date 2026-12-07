using UnityEngine;

namespace IslandGame {
 // REV2 colour proposal "Willowford strong" (adopted 2026-12-06): on the Deep palette the warm lit faces of the bridge stones stay,
 // their shade (and the rails) go cooler and the river goes bluer. Gains are the numbers of the sandbox preview
 // (maintenance/ggxrd-rev2-color-restore-20261205/round2/color), applied to our own town paint materials.
 public static class WillowfordDeepPalette {
  public struct StoneGain {
   public Vector3 light, shade;
   public StoneGain(Vector3 light, Vector3 shade) { this.light = light; this.shade = shade; }
  }

  static readonly StoneGain Pale = new StoneGain(new Vector3(1.057f, 1.050f, 1.015f), new Vector3(.79f, .88f, 1.04f));
  static readonly StoneGain Grey = new StoneGain(new Vector3(.99f, 1.01f, 1.04f), new Vector3(.80f, .90f, 1.06f));
  static readonly StoneGain Other = new StoneGain(new Vector3(1.01f, 1.035f, 1.045f), new Vector3(.83f, .94f, 1.05f));
  public static readonly Vector3 Water = new Vector3(.88f, 1.02f, 1.14f);

  const float MasonryLow = 1.5f, MasonryHigh = 2.5f, WaterHigh = 3.5f;

  public static StoneGain StoneGains(string swatch) {
   if (swatch == "chalk" || swatch == "limestone") return Pale;
   return swatch == "grey stone" ? Grey : Other;
  }

  // deep: a Deep clone of a Town Paint material. Masonry with a painted stone swatch and the river change; everything else stays.
  public static void Apply(Material deep) {
   if (!deep || !deep.HasProperty("_Surface")) return;
   float family = deep.GetFloat("_Surface");
   if (family > MasonryLow && family < MasonryHigh && deep.GetVector("_StoneLight").w > .5f) {
    var gain = StoneGains(deep.mainTexture ? deep.mainTexture.name : "");
    deep.SetVector("_StoneLight", Scale(deep.GetVector("_StoneLight"), gain.light));
    deep.SetVector("_StoneShade", Scale(deep.GetVector("_StoneShade"), gain.shade));
   } else if (family > MasonryHigh && family < WaterHigh) {
    var c = deep.GetColor("_BaseColor");
    deep.SetColor("_BaseColor", new Color(c.r * Water.x, c.g * Water.y, c.b * Water.z, c.a));
   }
  }

  static Vector4 Scale(Vector4 v, Vector3 g) => new Vector4(v.x * g.x, v.y * g.y, v.z * g.z, v.w);
 }
}
