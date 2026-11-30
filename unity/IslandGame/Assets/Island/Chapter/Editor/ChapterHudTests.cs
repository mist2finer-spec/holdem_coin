using System.IO;
using NUnit.Framework;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace IslandGame.Tests {
 // Chapter HUD 1d (maintenance/chapter1-design-20261129/BRIEF_1D_KO.md): when the fork picture buttons show, which strings the top bar,
 // the fork cards, the pick notice and the result screen choose. Snapshots here are hand-made in the island-chapter-v1 shape; the
 // kernel-run checks are in ChapterSnapshotViewTests.
 public sealed class ChapterHudTests {
  static JObject Choice(int n,string icon,string region,string name)=>
   new JObject{{"choice",n},{"icon",icon},{"region",region},{"name",name},{"alignmentSlot",null}};
  static JObject Fork(bool auto,string status="playing")=>new JObject{{"chapterRun",true},{"status",status},{"phase","fork"},{"auto",auto},{"tile","A"},
   {"chapter",new JObject{{"id","windward_field"}}},{"region",new JObject{{"id","ridge"},{"name","새풀고개"},{"mobLevel",2}}},
   {"objective",new JObject{{"kind","fork"}}},{"route",new JObject{{"taken",new JArray()},{"settled",new JArray()}}},
   {"fork",new JObject{{"id","A"},{"choices",new JArray(Choice(1,"stone","a1","납작돌길"),Choice(2,"leaf","a2","눕나무골"),Choice(3,"stakes","a3","말뚝비탈"))}}}};
  static JObject Pack(int left,int total,int mobsLeft,int mobsTotal)=>new JObject{{"chapterRun",true},{"status","playing"},{"phase","combat"},{"auto",true},
   {"tile","A"},{"region",new JObject{{"id","ridge"},{"name","새풀고개"},{"mobLevel",2}}},
   {"objective",new JObject{{"kind","pack"},{"left",left},{"total",total},{"mobsLeft",mobsLeft},{"mobsTotal",mobsTotal}}}};
  static ChapterHudData Data(){var d=ChapterHudData.Load();Assert.IsNotNull(d,"Resources/IslandHud/Chapter/ChapterHudAssets with chapter data");return d;}

  [Test] public void Fork_buttons_show_only_while_a_fork_waits_with_AUTO_off(){
   Assert.IsTrue(ChapterHudRules.ShowForkButtons(Fork(false),false));
   Assert.IsFalse(ChapterHudRules.ShowForkButtons(Fork(true),false),"AUTO on in the run: the kernel picks");
   Assert.IsFalse(ChapterHudRules.ShowForkButtons(Fork(false),true),"AUTO switched on: hidden before the kernel's next tick");
   var walking=Fork(false);walking["phase"]="combat";Assert.IsFalse(ChapterHudRules.ShowForkButtons(walking,false),"walking into a branch never picks");
   var noFork=Fork(false);noFork.Remove("fork");Assert.IsFalse(ChapterHudRules.ShowForkButtons(noFork,false));
   Assert.IsFalse(ChapterHudRules.ShowForkButtons(Fork(false,"won"),false),"run ended");
   var old=Fork(false);old.Remove("chapterRun");Assert.IsFalse(ChapterHudRules.ShowForkButtons(old,false),"old modes keep their HUD");
   Assert.IsFalse(ChapterHudRules.ShowForkButtons(null,false));
  }

  [Test] public void Result_shows_when_a_chapter_run_ends(){
   Assert.IsFalse(ChapterHudRules.ShowResult(Fork(false)));Assert.IsTrue(ChapterHudRules.ShowResult(Fork(false,"won")));
   Assert.IsTrue(ChapterHudRules.ShowResult(Fork(false,"dead")));
   Assert.IsFalse(ChapterHudRules.ShowResult(new JObject{{"status","won"},{"mountCampaign",true}}),"old escape popup stays");
  }

  [Test] public void Objective_text_follows_the_objective_kind(){
   var t=new ChapterHudText();
   Assert.IsTrue(t.Update(Pack(2,2,19,19)));Assert.AreEqual("무리 정리 0/2 · 남은 몹 19",t.Objective);
   Assert.IsTrue(t.Update(Pack(1,2,6,19)));Assert.AreEqual("무리 정리 1/2 · 남은 몹 6",t.Objective);
   Assert.IsTrue(t.Update(Fork(false)));Assert.AreEqual("갈림 · 갈 길을 고르세요",t.Objective);
   Assert.IsTrue(t.Update(Fork(true)));Assert.AreEqual("갈림 · AUTO가 길을 고릅니다",t.Objective);
   var exit=Pack(0,2,0,19);exit["objective"]=new JObject{{"kind","exit"}};Assert.IsTrue(t.Update(exit));Assert.AreEqual("출구로",t.Objective);
   var done=Fork(false,"won");done["objective"]=new JObject{{"kind","complete"}};Assert.IsTrue(t.Update(done));Assert.AreEqual("A 시험 완주",t.Objective);
   Assert.IsFalse(t.Update(new JObject{{"status","playing"}}),"not a chapter run: the old top bar text stays");
  }

  [Test] public void Top_bar_reads_chapter_name_region_and_level_from_data_and_snapshot(){
   var d=Data();Assert.AreEqual("1장 「바람이 누운 들」",d.Title);
   var bar=new ChapterTopBar();Assert.IsTrue(bar.Update(Pack(2,2,19,19),d));
   StringAssert.StartsWith("「바람이 누운 들」 · ",bar.Title);StringAssert.Contains("새풀고개",bar.Title);Assert.AreEqual("1장\nLv.2",bar.Plate);
   Assert.AreEqual(0f,ChapterHudRules.Gauge(Pack(2,2,19,19),d),1e-5f);Assert.AreEqual(1-6/19f,ChapterHudRules.Gauge(Pack(1,2,6,19),d),1e-5f);
   var ev=new JObject{{"chapterRun",true},{"region",new JObject{{"id","a2"}}},{"objective",new JObject{{"kind","event"},{"state","running"},{"remaining",3}}}};
   Assert.AreEqual(.75f,ChapterHudRules.Gauge(ev,d),1e-5f,"a2 event = 12 s in the chapter data");
  }

  [Test] public void Fork_card_lines_come_from_the_chapter_data(){
   var d=Data();
   Assert.AreEqual("stone",d.BranchOf(1).icon);Assert.AreEqual("leaf",d.BranchOf(2).icon);Assert.AreEqual("stakes",d.BranchOf(3).icon);
   Assert.AreEqual("약한 몹 Lv.2",d.TraitLine(1,"a1"));Assert.AreEqual("보상 ×0.75",d.RewardLine(1));
   Assert.AreEqual("몹 Lv.3 · 사건 · 정예",d.TraitLine(2,"a2"));Assert.AreEqual("보상 ×2.4",d.RewardLine(2));
   Assert.AreEqual("강한 몹 Lv.5",d.TraitLine(3,"a3"));Assert.AreEqual("레어 ×6 · 보상 ×0.55",d.RewardLine(3));
   Assert.AreEqual(ChapterBranchGlyph.Kind.Leaf,ChapterBranchGlyph.KindOf("leaf"));
    Assert.AreEqual(ChapterBranchGlyph.Kind.None,ChapterBranchGlyph.KindOf("unknown"));
  }

  [Test] public void Data_copy_matches_the_kernel_chapter_json(){
   var source=ChapterHudAssetsSetup.KernelDataFile;if(!File.Exists(source))Assert.Ignore("kernel source not beside this project: "+source);
   Assert.AreEqual(File.ReadAllText(source).Replace("\r\n","\n"),File.ReadAllText(ChapterHudAssetsSetup.DataPath).Replace("\r\n","\n"),
    "stale copy: run Island > Chapter > Rebuild HUD Data");
  }

  [Test] public void A_pick_is_announced_once_and_a_new_run_starts_clean(){
   var w=new ChapterPickWatch();var s=Fork(false);Assert.IsFalse(w.Update(s,out _,out _,out _),"first sight sets the count");
   var picked=Fork(true);picked["phase"]="combat";((JArray)picked["route"]["taken"]).Add(new JObject{{"fork","A"},{"choice",2},{"region","a2"}});
   Assert.IsTrue(w.Update(picked,out var c,out var r,out var auto));Assert.AreEqual(2,c);Assert.AreEqual("a2",r);Assert.IsTrue(auto);
   Assert.IsFalse(w.Update(picked,out _,out _,out _),"once");
   Assert.IsFalse(w.Update(Fork(false),out _,out _,out _),"new run (fewer picks): no notice");
  }

  [Test] public void Result_text_sums_the_settled_tickets_and_pays_nothing(){
   var d=Data();var s=Fork(false,"won");s["phase"]="complete";s["terminal"]="trial-exit";s["elapsed"]=59.16f;s["kills"]=50;
   ((JArray)s["route"]["taken"]).Add(new JObject{{"fork","A"},{"choice",2},{"region","a2"}});
   JObject T(string region,int xp,int gold,int rolls,float itemP,float rareP)=>
    new JObject{{"region",region},{"xp",xp},{"gold",gold},{"rolls",rolls},{"itemP",itemP},{"rareP",rareP}};
   var settled=(JArray)s["route"]["settled"];settled.Add(T("ridge",1050,20,1,.25f,.08f));settled.Add(T("a2",1920,96,4,.55f,.08f));
    settled.Add(T("joinA",620,16,1,.3f,.08f));
   var r=ChapterResultText.From(s,d,true);
   Assert.AreEqual("A 시험 완주",r.Title);Assert.AreEqual("0:59.2",r.Time);Assert.AreEqual("50",r.Kills);Assert.AreEqual("② 눕나무골 (AUTO)",r.Branches);
   Assert.AreEqual(3,r.TicketRows.Count);Assert.AreEqual("눕나무골  경험치 1,920 · 골드 96",r.TicketRows[1]);
   Assert.AreEqual("합계  경험치 3,590 · 골드 132",r.TicketTotal);
   float none=Mathf.Pow(1-.25f*.08f,1)*Mathf.Pow(1-.55f*.08f,4)*Mathf.Pow(1-.3f*.08f,1);
   Assert.AreEqual("장비 기대 2.75개 · 레어 1개 이상 "+((1-none)*100).ToString("0.0",System.Globalization.CultureInfo.InvariantCulture)+"%",r.TicketOdds);
   StringAssert.Contains("연습판",r.Subtitle);
   s["status"]="dead";Assert.AreEqual("전투 불능",ChapterResultText.From(s,d,false).Title);
  }

  [Test] public void Runtime_font_draws_the_chapter_hud_marks(){
   var font=IslandFonts.CreateSdfFont();
   try{Assert.IsTrue(font.HasCharacters("「」×①②③·갈림돌아갈수없다",out var missing,true,true),"missing: "+string.Join(",",missing??new uint[0]));}
   finally{Object.DestroyImmediate(font);}
  }

  [Test] public void Hud_panels_follow_the_snapshot(){
   var canvas=new GameObject("chapter hud test",typeof(RectTransform),typeof(Canvas));var font=IslandFonts.CreateSdfFont();
   try{var stage=(RectTransform)canvas.transform;stage.sizeDelta=new Vector2(390,574);
    var hud=new ChapterBattleHud(null,font,stage);hud.Build();
    hud.Tick(Fork(false),false);Assert.IsTrue(hud.ForkButtonsShown);Assert.IsFalse(hud.ResultShown);
    var name=stage.Find("ChapterHud/ForkPanel/Branch2/Name").GetComponent<TMPro.TextMeshProUGUI>();Assert.AreEqual("눕나무골",name.text);
    Assert.AreEqual("몹 Lv.3 · 사건 · 정예",stage.Find("ChapterHud/ForkPanel/Branch2/Trait").GetComponent<TMPro.TextMeshProUGUI>().text);
    Assert.IsFalse(stage.Find("ChapterHud/ForkPanel/Branch2/AlignmentSlot").gameObject.activeSelf,"성향 slot kept empty");
    hud.Press(1);Assert.AreEqual(0,hud.PendingChoice,"no app / no input: nothing sent");
    hud.Tick(Fork(false),true);Assert.IsFalse(hud.ForkButtonsShown,"AUTO switch");
    var picked=Fork(true);picked["phase"]="combat";((JArray)picked["route"]["taken"]).Add(new JObject{{"fork","A"},{"choice",3},{"region","a3"}});
    hud.Tick(picked,true);Assert.IsTrue(hud.ToastShown);Assert.AreEqual("AUTO 선택 · ③ 말뚝비탈",hud.ToastText);
    var end=Fork(false,"won");end["terminal"]="trial-exit";hud.Tick(end,false);Assert.IsTrue(hud.ResultShown);Assert.IsFalse(hud.ForkButtonsShown);
     Assert.IsTrue(hud.OwnsEnd(end));
    hud.Tick(new JObject{{"status","playing"}},false);Assert.IsFalse(stage.Find("ChapterHud").gameObject.activeSelf,"other modes: hidden");
   }finally{Object.DestroyImmediate(canvas);Object.DestroyImmediate(font);}
  }
 }
}
