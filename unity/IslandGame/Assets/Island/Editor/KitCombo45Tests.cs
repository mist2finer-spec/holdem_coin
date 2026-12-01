using NUnit.Framework;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace IslandGame.Tests {
 // Pink Glass rows 4-5 (pinkglass-combo45, 2026-11-30) and row 6 (combo6, 2026-11-30, rows 3-6 = PG_c6_3..6): the kit clip table,
 // the shipped kit asset and the slash profile.
 // The kernel side (row times, chain, AUTO) is tested in scripts/rpg/test-hero-iai.ts and test-kit-tempo.ts.
 public sealed class KitCombo45Tests {
  const float Frame = 1f / 60;

  static Battle3DAssets Kit(bool rows45) {
   var a = ScriptableObject.CreateInstance<Battle3DAssets>(); a.kit = "pink-iai";
   AnimationClip C(string n) => new AnimationClip { name = n };
   a.idle = C("idle"); a.iai1 = C("i1"); a.iai2 = C("i2"); a.iai3 = C("i3");
   a.iaiRecover = C("r3"); a.iaiRecoverFrom1 = C("r1"); a.iaiRecoverFrom2 = C("r2");
   if (rows45) { a.iai4 = C("i4"); a.iai5 = C("i5"); a.iaiRecoverFrom4 = C("r4"); a.iai6 = C("i6"); }
   return a;
  }

  [Test] public void Rows_4_and_5_and_the_recover_after_row_4_have_their_clips() {
   var a = Kit(true);
   try {
    Assert.AreEqual("i4", a.HeroClip("iai4").name); Assert.AreEqual("i5", a.HeroClip("iai5").name); Assert.AreEqual("i6", a.HeroClip("iai6").name);
    Assert.AreEqual("r3", a.HeroClip("iai_recover", "iai6").name, "row 6 ends in the plain recover's first pose");
    Assert.AreEqual("r4", a.HeroClip("iai_recover", "iai4").name, "row 4 ends in its own pose");
    Assert.AreEqual("r3", a.HeroClip("iai_recover", "iai5").name, "row 5 ends in row 3's last pose: the plain recover");
    Assert.AreEqual("r3", a.HeroClip("iai_recover", "iai3").name);
    Assert.AreEqual("r1", a.HeroClip("iai_recover", "iai1").name); Assert.AreEqual("r2", a.HeroClip("iai_recover", "iai2").name);
   } finally { Object.DestroyImmediate(a); }
  }

  [Test] public void A_kit_without_rows_4_and_5_still_draws_something() {
   var a = Kit(false);
   try {
    Assert.AreEqual("i3", a.HeroClip("iai4").name); Assert.AreEqual("i3", a.HeroClip("iai5").name); Assert.AreEqual("i3", a.HeroClip("iai6").name);
    Assert.AreEqual("r3", a.HeroClip("iai_recover", "iai4").name);
    Assert.IsFalse(a.KitComplete, "test kit has no hero"); // rows 4-5 are not part of KitComplete
   } finally { Object.DestroyImmediate(a); }
  }

  // combo6: rows 3-6 = PG_c6_3..6 (33 / 19 / 14 / 35 kernel frames; each clip has that many frames, so it is one frame shorter in
  // seconds and the display holds the last frame until the hand-over, as before). Rows 1-2 keep PG_iai1/2; no recover_from4 (PG_c6_4
  // does not end in PG_iai4's last pose), so the recover after rows 3-6 is the plain one.
  [Test] public void Shipped_kit_asset_carries_the_six_cut_clips_at_the_kernel_lengths() {
   var k = Battle3DAssets.LoadKit(); Assert.IsNotNull(k, "kit asset");
   Assert.AreEqual("PG_iai1", k.iai1 ? k.iai1.name : null); Assert.AreEqual("PG_iai2", k.iai2 ? k.iai2.name : null);
   foreach (var (clip, name, frames) in new[] { (k.iai3, "PG_c6_3", 33), (k.iai4, "PG_c6_4", 19), (k.iai5, "PG_c6_5", 14), (k.iai6, "PG_c6_6", 35) }) {
    Assert.AreEqual(name, clip ? clip.name : null); Assert.AreEqual((frames - 1) * Frame, clip.length, 1e-4f, name); Assert.AreEqual(60f, clip.frameRate, name);
   }
   Assert.IsNull(k.iaiRecoverFrom4, "no recover_from4 for the six-cut row 4");
   Assert.AreEqual("PG_iai_recover", k.iaiRecover ? k.iaiRecover.name : null);
  }

  [Test] public void Slash_profile_has_a_window_for_rows_3_to_6_inside_the_row() {
   var text = Resources.Load<TextAsset>("IaiVfx/IaiSlashProfile"); Assert.IsNotNull(text);
   var motions = JObject.Parse(text.text)["motions"] as JObject; Assert.IsNotNull(motions);
   // kernel active windows (clip seconds, combo6): iai3 F(21)-F(23), iai4 F(8)-F(11), iai5 F(4)-F(7), iai6 F(13)-F(17); the slash window must overlap them
   foreach (var (key, from, to) in new[] { ("iai3", 21 * Frame, 23 * Frame), ("iai4", 8 * Frame, 11 * Frame), ("iai5", 4 * Frame, 7 * Frame), ("iai6", 13 * Frame, 17 * Frame) }) {
    var w = motions[key]?["window"] as JArray; Assert.IsNotNull(w, key + " window");
    float a = (float)w[0], b = (float)w[1];
    Assert.Less(a, b, key); Assert.LessOrEqual(a, to, key + " starts before the hit ends"); Assert.GreaterOrEqual(b, from, key + " ends after the hit starts");
    Assert.IsNotNull(motions[key]["ember"], key + " ember pose"); Assert.IsNotNull(motions[key]["C"], key + " C pose");
   }
  }
   // Phone ch1d (2026-12-01): no slash on rows 3-6. IaiBladeVfx took "the pose shows this row" from the clip name ending in the row key
  // (PG_iai3 ends in "iai3"); PG_c6_3..6 do not. The row is now matched with the kit's own clip for it (Battle3DAssets.HeroClip).
  [Test] public void Every_kit_row_counts_as_shown_with_its_own_clip() {
   var k = Battle3DAssets.LoadKit(); Assert.IsNotNull(k, "kit asset");
   var rows = IaiBladeVfx.RowClipNames(k); Assert.AreEqual(IaiBladeVfx.Rows, rows.Length);
   for (int i = 1; i <= IaiBladeVfx.Rows; i++) { string r = "iai" + i; Assert.IsTrue(IaiBladeVfx.ShowsRow(k.HeroClip(r).name, r, rows), r); }
   Assert.IsFalse(IaiBladeVfx.ShowsRow(k.HeroClip("iai3").name, "iai4", rows), "row 4 just began while the pose still holds row 3's clip");
   Assert.IsFalse(IaiBladeVfx.ShowsRow(k.iaiRecover.name, "iai6", rows), "the recover is not row 6");
   Assert.IsFalse(IaiBladeVfx.ShowsRow(null, "iai1", rows)); Assert.IsFalse(IaiBladeVfx.ShowsRow(k.iai1.name, null, rows));
   Assert.IsTrue(IaiBladeVfx.ShowsRow("PG_iai3", "iai3", null), "no kit table: the old name rule");
  }

  // 2026-12-01 user: row 4 is an upward cut (PG_c6_4: the tip goes from in front at the waist up over the head), but its Ember slash was
  // drawn as a downward chop. The Ember path (EmberCommon.cginc emberPath) is lit from u = 0 (tail) to u = 1 (head); placed with the
  // FixedSlot.Place transforms (root on the feet, facing / quarter yaw, H / heightM; body = pivot, rotation x roll about its Y, X mirror),
  // the head end must sit above the tail end for row 4 and below it for the downward rows 2 and 5, and the bright bend (u .59) in front.
  static Vector3 EmberPath(float u) { float a = .39f + 4.55f * u, r = (1.66f + .17f * Mathf.Sin(4.3f * u - .35f)) * 1.014f; return new Vector3(r * Mathf.Cos(a) + .075f * u, .10f * Mathf.Sin(a - .45f) + .068f * Mathf.Cos(a * 1.61f), r * .85f * Mathf.Sin(a)); }
  static Vector3 V3(JToken t) => new Vector3((float)t[0], (float)t[1], (float)t[2]);
  [Test] public void Ember_slash_of_each_vertical_row_sweeps_the_way_the_blade_goes() {
   var profile = JObject.Parse(Resources.Load<TextAsset>("IaiVfx/IaiSlashProfile").text); float heightM = (float)profile["C"]["heightM"], H = 1.2172658f;
   var root = new GameObject("ember root"); var body = new GameObject("ember body"); body.transform.SetParent(root.transform, false);
   try {
    foreach (var (key, up) in new[] { ("iai2", false), ("iai4", true), ("iai5", false) })
     foreach (float yaw in new[] { float.NaN, 35f }) foreach (float facing in new[] { 1f, -1f }) {
      if (!float.IsNaN(yaw) && facing < 0) continue;
      var em = profile["motions"][key]["ember"]; float k = H / heightM, size = (float)em["size"];
      root.transform.rotation = float.IsNaN(yaw) ? Quaternion.identity : Quaternion.Euler(0, yaw, 0); root.transform.localScale = new Vector3((float.IsNaN(yaw) ? facing : 1) * k, k, k);
      body.transform.localPosition = V3(em["pivotH"]) * heightM; body.transform.localRotation = Quaternion.Euler(V3(em["rotDeg"])) * Quaternion.AngleAxis((float)em["rollDeg"], Vector3.up);
      body.transform.localScale = new Vector3((bool)em["mirror"] ? -1 : 1, 1, 1);
      Vector3 P(float u) => body.transform.TransformPoint(EmberPath(u) * size);
      var forward = float.IsNaN(yaw) ? new Vector3(facing, 0, 0) : Quaternion.Euler(0, yaw, 0) * Vector3.right; var pivot = body.transform.position;
      float rise = P(.885f).y - P(.08f).y; string tag = key + " facing " + facing + " yaw " + yaw + ": rise " + rise.ToString("F2");
      if (up) Assert.Greater(rise, .5f * H, tag + " (head above the tail: an upward cut)"); else Assert.Less(rise, -.5f * H, tag + " (head below the tail: a downward cut)");
      Assert.Greater(Vector3.Dot(P(.59f) - pivot, forward), 0, tag + ": the bright bend is in front of the hero");
     }
   } finally { Object.DestroyImmediate(root); }
  }

  // The finish line + pool belongs to the closing cut only (combo6: row 6); rows 3-5 keep the heavy star but no finish.
  [Test] public void Only_the_closing_row_spawns_the_finish() {
   for (int i = 1; i < IaiBladeVfx.Rows; i++) Assert.IsFalse(IaiBladeVfx.ClosingRow("pink-iai-iai" + i), "row " + i);
   Assert.IsTrue(IaiBladeVfx.ClosingRow("pink-iai-iai6")); Assert.IsFalse(IaiBladeVfx.ClosingRow(null)); Assert.IsFalse(IaiBladeVfx.ClosingRow(""));
  }
 }
}
