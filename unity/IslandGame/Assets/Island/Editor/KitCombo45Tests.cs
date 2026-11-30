using NUnit.Framework;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace IslandGame.Tests {
 // Pink Glass rows 4-5 (pinkglass-combo45, 2026-11-30): the kit clip table, the shipped kit asset and the slash profile.
 // The kernel side (row times, chain, AUTO) is tested in scripts/rpg/test-hero-iai.ts and test-kit-tempo.ts.
 public sealed class KitCombo45Tests {
  const float Frame = 1f / 60;

  static Battle3DAssets Kit(bool rows45) {
   var a = ScriptableObject.CreateInstance<Battle3DAssets>(); a.kit = "pink-iai";
   AnimationClip C(string n) => new AnimationClip { name = n };
   a.idle = C("idle"); a.iai1 = C("i1"); a.iai2 = C("i2"); a.iai3 = C("i3");
   a.iaiRecover = C("r3"); a.iaiRecoverFrom1 = C("r1"); a.iaiRecoverFrom2 = C("r2");
   if (rows45) { a.iai4 = C("i4"); a.iai5 = C("i5"); a.iaiRecoverFrom4 = C("r4"); }
   return a;
  }

  [Test] public void Rows_4_and_5_and_the_recover_after_row_4_have_their_clips() {
   var a = Kit(true);
   try {
    Assert.AreEqual("i4", a.HeroClip("iai4").name); Assert.AreEqual("i5", a.HeroClip("iai5").name);
    Assert.AreEqual("r4", a.HeroClip("iai_recover", "iai4").name, "row 4 ends in its own pose");
    Assert.AreEqual("r3", a.HeroClip("iai_recover", "iai5").name, "row 5 ends in row 3's last pose: the plain recover");
    Assert.AreEqual("r3", a.HeroClip("iai_recover", "iai3").name);
    Assert.AreEqual("r1", a.HeroClip("iai_recover", "iai1").name); Assert.AreEqual("r2", a.HeroClip("iai_recover", "iai2").name);
   } finally { Object.DestroyImmediate(a); }
  }

  [Test] public void A_kit_without_rows_4_and_5_still_draws_something() {
   var a = Kit(false);
   try {
    Assert.AreEqual("i3", a.HeroClip("iai4").name); Assert.AreEqual("i3", a.HeroClip("iai5").name);
    Assert.AreEqual("r3", a.HeroClip("iai_recover", "iai4").name);
    Assert.IsFalse(a.KitComplete, "test kit has no hero"); // rows 4-5 are not part of KitComplete
   } finally { Object.DestroyImmediate(a); }
  }

  [Test] public void Shipped_kit_asset_carries_the_v2b_clips_at_the_kernel_lengths() {
   var k = Battle3DAssets.LoadKit(); Assert.IsNotNull(k, "kit asset");
   Assert.AreEqual("PG_iai4", k.iai4 ? k.iai4.name : null); Assert.AreEqual("PG_iai5", k.iai5 ? k.iai5.name : null);
   Assert.AreEqual("PG_iai_recover_from4", k.iaiRecoverFrom4 ? k.iaiRecoverFrom4.name : null);
   // kernel rows: iai4 F(40), iai5 F(64); the clips are one frame shorter (the display holds the last frame, as rows 1-3)
   Assert.AreEqual(40 * Frame, k.iai4.length, Frame + 1e-4f); Assert.AreEqual(64 * Frame, k.iai5.length, Frame + 1e-4f);
   Assert.AreEqual(k.iaiRecover.length, k.iaiRecoverFrom4.length, 1e-4f, "same recover length and sheathe time as the plain recover");
   Assert.AreEqual(60f, k.iai4.frameRate); Assert.AreEqual(60f, k.iai5.frameRate);
  }

  [Test] public void Slash_profile_has_a_window_for_rows_4_and_5_inside_the_row() {
   var text = Resources.Load<TextAsset>("IaiVfx/IaiSlashProfile"); Assert.IsNotNull(text);
   var motions = JObject.Parse(text.text)["motions"] as JObject; Assert.IsNotNull(motions);
   // kernel active windows (clip seconds): iai4 F(14)-F(17), iai5 F(13)-F(16); the slash window must overlap them
   foreach (var (key, from, to) in new[] { ("iai4", 14 * Frame, 17 * Frame), ("iai5", 13 * Frame, 16 * Frame) }) {
    var w = motions[key]?["window"] as JArray; Assert.IsNotNull(w, key + " window");
    float a = (float)w[0], b = (float)w[1];
    Assert.Less(a, b, key); Assert.LessOrEqual(a, to, key + " starts before the hit ends"); Assert.GreaterOrEqual(b, from, key + " ends after the hit starts");
    Assert.IsNotNull(motions[key]["ember"], key + " ember pose"); Assert.IsNotNull(motions[key]["C"], key + " C pose");
   }
  }
 }
}
