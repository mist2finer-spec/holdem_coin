using NUnit.Framework;
using UnityEngine;

namespace IslandGame.Tests {
 // Look pass 2026-12-06 (technical-artist): the adopted "Willowford strong" REV2 proposal on the Deep town palette.
 public sealed class WillowfordDeepPaletteTests {
  static Material Paint(float surface) {
   var m = new Material(Resources.Load<Shader>("WillowfordDay/TownPaint"));
   m.SetFloat("_Surface", surface);
   return m;
  }

  [Test] public void Bridge_stone_keeps_its_warm_lit_face_and_cools_its_shade() {
   var m = Paint(2);
   m.mainTexture = new Texture2D(1, 1) { name = "chalk" };
   m.SetVector("_StoneLight", new Vector4(.93f, .85f, .71f, 1));
   m.SetVector("_StoneShade", new Vector4(.69f, .60f, .76f, 1));
   WillowfordDeepPalette.Apply(m);
   var lit = m.GetVector("_StoneLight");
   var shade = m.GetVector("_StoneShade");
   Assert.Greater(lit.x, .93f, "lit face stays warm (red kept or raised)");
   Assert.Greater(lit.x - lit.z, .93f - .71f - .01f);
   Assert.Less(shade.x, .69f, "shade loses red");
   Assert.Greater(shade.z, .76f, "shade gains blue");
   Assert.AreEqual(1, shade.w);
  }

  [Test] public void River_goes_bluer_and_other_surfaces_stay() {
   var water = Paint(3);
   water.SetColor("_BaseColor", Color.white);
   WillowfordDeepPalette.Apply(water);
   var c = water.GetColor("_BaseColor");
   Assert.Greater(c.b, c.r + .2f);

   var ground = Paint(1);
   ground.SetColor("_BaseColor", Color.white);
   ground.SetVector("_StoneLight", new Vector4(.5f, .5f, .5f, 1));
   WillowfordDeepPalette.Apply(ground);
   Assert.AreEqual(Color.white, ground.GetColor("_BaseColor"));
   Assert.AreEqual(new Vector4(.5f, .5f, .5f, 1), ground.GetVector("_StoneLight"));

   var unpainted = Paint(2);
   unpainted.SetColor("_BaseColor", Color.white);
   WillowfordDeepPalette.Apply(unpainted);
   Assert.AreEqual(new Vector4(0, 0, 0, 0), unpainted.GetVector("_StoneLight"), "masonry without a stone swatch stays");
  }
 }
}
