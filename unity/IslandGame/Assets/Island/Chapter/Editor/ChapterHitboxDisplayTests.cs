using NUnit.Framework;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace IslandGame.Tests {
 // The field cut (motion.shape, mode "wide") is drawn with the debug lines; the review (motion.review) wins over it, and only
 // the modes that hide the game slash (ChapterHitboxModes) draw the pink edge.
 public sealed class ChapterHitboxDisplayTests {
  static JObject Spec(string mode,float reach)=>new JObject{{"mode",mode},{"reach",new JArray(20,reach)},{"sweep",new JArray(-75,75)},
   {"width",9},{"height",new JArray(25.9,101.2)}};
  static JObject State(JObject shape,JObject review){
   var motion=new JObject{{"kind","attack"},{"comboStep",1},{"start",0},{"duration",1},{"dir",new JObject{{"x",1},{"y",0}}},
    {"timeline",new JObject{{"active",new JArray(new JObject{{"from",.4},{"to",.5}})}}},{"hitIds",new JArray(3,4)}};
   if(shape!=null)motion["shape"]=shape;if(review!=null)motion["review"]=review;
   return new JObject{{"elapsed",.45},{"hero",new JObject{{"x",100},{"y",5000},{"elevation",0},{"motion",motion}}}};
  }
  static void With(System.Action<ChapterHitboxDisplay> body){
   var parent=new GameObject("hitbox display test");
   try{body(new ChapterHitboxDisplay(parent.transform));}finally{Object.DestroyImmediate(parent);}
  }

  [Test] public void Field_wide_shape_draws_only_with_the_debug_lines()=>With(d=>{
   var wide=Spec("wide",195);
   d.Draw(State(wide,null),5000,false);Assert.IsFalse(d.HasGeometry);
   d.Draw(State(wide,null),5000,true);Assert.IsTrue(d.HasGeometry);
   StringAssert.StartsWith("D · 1타  195 cm",d.LastSwing);StringAssert.EndsWith("2명 적중",d.LastSwing);
  });
  [Test] public void Review_selection_wins_over_the_field_shape()=>With(d=>{
   d.Draw(State(Spec("wide",195),Spec("long-sector",164.64f)),5000,true);StringAssert.StartsWith("C · 1타",d.LastSwing);
   d.Draw(State(null,null),5000,true);Assert.IsFalse(d.HasGeometry);
  });
  [Test] public void Wide_review_keeps_the_game_slash_so_without_the_area_nothing_is_drawn()=>With(d=>{
   // B / C hide the game slash and draw their own pink edge even with the area off; D (wide) does not.
   d.Draw(State(null,Spec("sector",137.2f)),5000,false);Assert.IsTrue(d.HasGeometry);
   d.Draw(State(null,Spec("wide",195)),5000,false);Assert.IsFalse(d.HasGeometry);
  });
  [Test] public void Mode_table_gives_letter_and_slash_rule_per_mode(){
   foreach(var m in new[]{"line","sector","long-sector","wide"})Assert.IsTrue(ChapterHitboxModes.IsValid(m),m);
   Assert.IsFalse(ChapterHitboxModes.IsValid(null));Assert.IsFalse(ChapterHitboxModes.IsValid("ring"));
   Assert.AreEqual("A",ChapterHitboxModes.Letter("line"));Assert.AreEqual("B",ChapterHitboxModes.Letter("sector"));
   Assert.AreEqual("C",ChapterHitboxModes.Letter("long-sector"));Assert.AreEqual("D",ChapterHitboxModes.Letter("wide"));
   Assert.IsFalse(ChapterHitboxModes.HidesGameSlash(null));Assert.IsFalse(ChapterHitboxModes.HidesGameSlash("line"));
   Assert.IsTrue(ChapterHitboxModes.HidesGameSlash("sector"));Assert.IsTrue(ChapterHitboxModes.HidesGameSlash("long-sector"));
   Assert.IsFalse(ChapterHitboxModes.HidesGameSlash("wide"));
  }
 }
}
