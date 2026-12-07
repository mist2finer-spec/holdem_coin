using NUnit.Framework;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace IslandGame.Tests {
 // The field cut (motion.shape, mode "wide") is drawn with the debug lines. The A-D review (motion.review) was removed 2026-12-07.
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
  [Test] public void A_leftover_review_entry_is_ignored_and_the_field_shape_is_drawn()=>With(d=>{
   // The kernel no longer sends motion.review (hitboxReview removed 2026-12-07); an old one must not replace the field cut.
   d.Draw(State(Spec("wide",195),Spec("long-sector",164.64f)),5000,true);StringAssert.StartsWith("D · 1타",d.LastSwing);
   d.Draw(State(null,Spec("sector",137.2f)),5000,true);Assert.IsFalse(d.HasGeometry);
  });
  [Test] public void Mode_table_gives_a_letter_per_mode(){
   Assert.AreEqual("A",ChapterHitboxModes.Letter("line"));Assert.AreEqual("B",ChapterHitboxModes.Letter("sector"));
   Assert.AreEqual("C",ChapterHitboxModes.Letter("long-sector"));Assert.AreEqual("D",ChapterHitboxModes.Letter("wide"));
   Assert.AreEqual("?",ChapterHitboxModes.Letter(null));
  }
 }
}
