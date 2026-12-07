using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IslandGame {
 // Chapter run HUD (1d, maintenance/chapter1-design-20261129/BRIEF_1D_KO.md), built under the battle stage of IslandBattleHud
 // (main canvas, old 390-wide design units, the game view above the v5 control panel). Presentation only: a fork button sends
 // {fork:n} like every other HUD command (kernel decides), nothing here changes the run.
 // - top bar strings for IslandBattleHud (chapter name, region, objective, gauge) instead of "촛불 미궁 / CHAMBER",
 // - fork panel: three picture buttons while a fork waits with AUTO off (AUTO on: the kernel picks, a short notice shows the pick),
 // - result screen when the run ends (trial exit or dead): time, kills, branches, settled tickets (practice: nothing paid), restart.
 public sealed class ChapterBattleHud {
  static readonly Color Ink=new Color(.95f,.92f,.85f),Muted=new Color(.74f,.71f,.66f),Gold=new Color(.91f,.79f,.54f),Rim=new Color(.56f,.49f,.33f),
   Dark=new Color(.10f,.11f,.14f,.94f),Rose=new Color(.86f,.66f,.60f);
  // Fork panel under the top bar and the development rows (y 186 of the 574 game view): the hero stands in the lower part of the
  // field view (camera lead), so the panel leaves the hero and the ground round the fork visible. PressHold = the pressed card stays lit.
  const float CardW=116,CardH=120,CardGap=8,ForkTop=186,PressHold=.25f,ToastTop=196,ToastSeconds=2.6f,ResultW=330,ResultH=370,ResultTop=186;
  const int TicketRows=4;
  sealed class Card{public Button button;public IslandHudArt plate,disk;public ChapterBranchGlyph glyph;public TextMeshProUGUI number,name,trait,reward;
   public GameObject alignment;public CanvasGroup group;public int choice;}

  readonly IslandApp app;readonly TMP_FontAsset font;readonly RectTransform stage;readonly ChapterHudData data;
  readonly ChapterTopBar top=new ChapterTopBar();readonly ChapterPickWatch picks=new ChapterPickWatch();
  readonly Card[] cards=new Card[3];readonly TextMeshProUGUI[] tickets=new TextMeshProUGUI[TicketRows];
  RectTransform root,fork,toast,result;CanvasGroup toastGroup;ChapterBranchGlyph toastGlyph;
  TextMeshProUGUI forkHeader,toastText,resultTitle,resultSub,resultTime,resultKills,resultBranch,ticketTotal,ticketOdds;
  RectTransform villagePanel;
  TextMeshProUGUI villageMessage;
  Button villageRetry;
  Battle3DView villageView;
  static readonly string[] VillageMessages={"별가림쉼터 불러오는 중","별가림쉼터 불러오는 중 ·","별가림쉼터 불러오는 중 ··","별가림쉼터 불러오는 중 ···"};
  int cardCount,pendingChoice;bool forkFilled,resultFilled,lastPickAuto;float toastUntil,pressHoldUntil;

  public ChapterBattleHud(IslandApp app,TMP_FontAsset font,RectTransform stage){this.app=app;this.font=font;this.stage=stage;data=ChapterHudData.Load();}
  public ChapterHudData Data=>data;
  public bool ForkButtonsShown=>fork&&fork.gameObject.activeSelf;
  public bool ResultShown=>result&&result.gameObject.activeSelf;
  public bool ToastShown=>toast&&toast.gameObject.activeSelf;
  public int PendingChoice=>pendingChoice;
  public string ToastText=>toastText?toastText.text:"";
  // The old connection / result overlay stays hidden while this owns the end of a chapter run.
  public bool OwnsEnd(JObject state)=>ChapterHudRules.ShowResult(state);

  public void Build(){
   root=Rect("ChapterHud",stage);Stretch(root);root.SetAsLastSibling();BuildFork();BuildToast();BuildResult();BuildVillagePanel();root.gameObject.SetActive(false);
  }

  // Top bar (called from the throttled HUD refresh): false outside a chapter run, the old strings stay.
  public bool TopBar(JObject state,out string title,out string plate,out string objective,out float gauge){
   title=plate=objective=null;gauge=0;if(!top.Update(state,data))return false;
   title=top.Title;plate=top.Plate;objective=top.Objective;gauge=ChapterHudRules.Gauge(state,data);
   if(ChapterSnapshotView.RegionId(state)=="boss"&&state["mobs"] is JArray mobs){
    foreach(var mob in mobs)if((int?)mob["species"]==ChapterCreature.Hillock){
     gauge=Mathf.Clamp01(NativeCombatPresentation.N(mob["hp"])/Mathf.Max(1,NativeCombatPresentation.N(mob["maxHP"])));
     objective=gauge>0?"닻등 거인 힐록 · 체력 "+Mathf.CeilToInt(gauge*100)+"%":"힐록 처치 · 별가림쉼터로";
     break;
    }
   }
   return true;
  }

  // Every frame: fork buttons, pick notice, result screen.
  public void Tick(JObject state,bool sessionAuto){
   bool chapter=ChapterSnapshotView.IsChapter(state);if(root.gameObject.activeSelf!=chapter)root.gameObject.SetActive(chapter);
   if(!chapter){picks.Update(state,out _,out _,out _);forkFilled=resultFilled=false;pendingChoice=0;return;}
   UpdateVillagePanel(state);
   bool ended=ChapterHudRules.ShowResult(state);
   bool waiting=!ended&&ChapterHudRules.ShowForkButtons(state,sessionAuto);
   bool shown=waiting||!ended&&pendingChoice!=0&&Time.unscaledTime<pressHoldUntil;
   if(waiting&&!forkFilled)FillFork(state);if(!shown){forkFilled=false;pendingChoice=0;}
   SetActive(fork,shown);if(waiting&&pendingChoice==0)ForkKeys();
   if(picks.Update(state,out var choice,out var region,out var auto))ShowPick(choice,region,auto);
   float left=toastUntil-Time.unscaledTime;bool toastOn=!ended&&!shown&&left>0;SetActive(toast,toastOn);if(toastOn)toastGroup.alpha=Mathf.Clamp01(left/.4f);
   if(ended&&!resultFilled)FillResult(state);if(!ended)resultFilled=false;SetActive(result,ended);
  }

  void BuildVillagePanel(){
   villagePanel=Rect("VillageLoading",root);
   villagePanel.anchorMin=villagePanel.anchorMax=villagePanel.pivot=new Vector2(.5f,.5f);
   villagePanel.sizeDelta=new Vector2(252,46);
   var back=Plate(villagePanel,Dark,Rim,1.5f);
   villageRetry=villagePanel.gameObject.AddComponent<Button>();
   villageRetry.targetGraphic=back;
   villageRetry.transition=Selectable.Transition.None;
   villageRetry.navigation=new Navigation{mode=Navigation.Mode.None};
   villageRetry.onClick.AddListener(()=>villageView?.Chapter?.Tile.LoadVillage());
   villageMessage=Label(villagePanel,"Message","",16,TextAlignmentOptions.Center);
   Stretch(villageMessage.rectTransform);
   villagePanel.gameObject.SetActive(false);
  }
  void UpdateVillagePanel(JObject state){
   bool loading=ChapterSnapshotView.RegionId(state)=="hub"&&ChapterSnapshotView.Phase(state)=="loading";
   SetActive(villagePanel,loading);
   if(!loading)return;
   if(!villageView)villageView=Object.FindFirstObjectByType<Battle3DView>();
   bool failed=villageView&&villageView.Chapter?.Tile.VillageLoadFailed==true;
   villageRetry.interactable=failed;
   villageRetry.targetGraphic.raycastTarget=failed;
   villageMessage.text=failed?"마을 로딩 실패 · 눌러서 다시 시도":VillageMessages[(int)(Time.unscaledTime*3)%VillageMessages.Length];
  }

  // ---- fork ----
  void BuildFork(){
   float w=3*CardW+2*CardGap+16,h=CardH+58;fork=Rect("ForkPanel",root);fork.anchorMin=fork.anchorMax=fork.pivot=new Vector2(.5f,1);
   fork.anchoredPosition=new Vector2(0,-ForkTop);fork.sizeDelta=new Vector2(w,h);
   var back=Plate(fork,new Color(.05f,.06f,.08f,.80f),new Color(Rim.r,Rim.g,Rim.b,.7f),1.5f);back.raycastTarget=true;
   forkHeader=Label(fork,"Header","갈림 · 갈 길을 고르세요",15,TextAlignmentOptions.Center);forkHeader.fontStyle=FontStyles.Bold;forkHeader.color=Ink;
   TopBox(forkHeader.rectTransform,0,7,w,20);
   var warn=Label(fork,"NoReturn","한 번 고르면 돌아갈 수 없습니다",11,TextAlignmentOptions.Center);warn.color=Rose;TopBox(warn.rectTransform,0,28,w,16);
   for(int i=0;i<3;i++)cards[i]=BuildCard(i,8+i*(CardW+CardGap),50);
   fork.gameObject.SetActive(false);
  }
  Card BuildCard(int i,float x,float y){
   var c=new Card();var r=Rect("Branch"+(i+1),fork);TopLeft(r,x,y,CardW,CardH);c.group=r.gameObject.AddComponent<CanvasGroup>();
   c.plate=Plate(r,Dark,Rim,2);c.plate.raycastTarget=true;
   c.button=r.gameObject.AddComponent<Button>();c.button.targetGraphic=c.plate;c.button.transition=Selectable.Transition.None;
   c.button.navigation=new Navigation{mode=Navigation.Mode.None};int n=i;c.button.onClick.AddListener(()=>Press(n));
   var disk=Rect("Icon",r);disk.anchorMin=disk.anchorMax=disk.pivot=new Vector2(.5f,1);disk.anchoredPosition=new Vector2(0,-8);disk.sizeDelta=Vector2.one*50;
   c.disk=Art(disk,IslandHudArt.Kind.Round,new Color(.06f,.07f,.09f),Rim,2);
   var g=Rect("Glyph",disk);Stretch(g);g.offsetMin=Vector2.one*6;g.offsetMax=-Vector2.one*6;c.glyph=g.gameObject.AddComponent<ChapterBranchGlyph>();
    c.glyph.raycastTarget=false;
   var badge=Rect("Number",r);badge.anchorMin=badge.anchorMax=badge.pivot=new Vector2(0,1);badge.anchoredPosition=new Vector2(8,-8);
    badge.sizeDelta=Vector2.one*22;
   Art(badge,IslandHudArt.Kind.Round,new Color(.15f,.13f,.10f),Gold,1.5f);
   c.number=Label(badge,"Digit","",12,TextAlignmentOptions.Center);c.number.fontStyle=FontStyles.Bold;c.number.color=Gold;Stretch(c.number.rectTransform);
   // 성향(선·악) slot: kept empty and hidden until the kernel sends a value (alignmentSlot is null for now).
   var align=Rect("AlignmentSlot",r);align.anchorMin=align.anchorMax=align.pivot=new Vector2(1,1);align.anchoredPosition=new Vector2(-8,-8);
    align.sizeDelta=Vector2.one*20;
   Art(align,IslandHudArt.Kind.Round,new Color(.06f,.07f,.09f),Rim,1.5f);c.alignment=align.gameObject;align.gameObject.SetActive(false);
   c.name=Label(r,"Name","",15,TextAlignmentOptions.Center);c.name.fontStyle=FontStyles.Bold;c.name.color=Ink;TopBox(c.name.rectTransform,0,60,CardW,20);
   c.trait=Label(r,"Trait","",10.5f,TextAlignmentOptions.Center);c.trait.color=Muted;TopBox(c.trait.rectTransform,4,81,CardW-8,16);Fit(c.trait);
   c.reward=Label(r,"Reward","",10.5f,TextAlignmentOptions.Center);c.reward.color=Gold;TopBox(c.reward.rectTransform,4,98,CardW-8,16);Fit(c.reward);
   return c;
  }
  void FillFork(JObject state){
   forkFilled=true;pendingChoice=0;cardCount=Mathf.Min(3,ChapterSnapshotView.ForkChoiceCount(state));
   for(int i=0;i<3;i++){var c=cards[i];string icon=null,name=null;bool on=i<cardCount&&ChapterSnapshotView.ForkChoice(state,i,out c.choice,out icon,out name);
    c.button.gameObject.SetActive(on);if(!on)continue;
    var region=RegionAt(state,i);c.glyph.Set(icon);c.number.text=c.choice.ToString();c.name.text=name??"";
    c.trait.text=data!=null?data.TraitLine(c.choice,region):"";c.reward.text=data!=null?data.RewardLine(c.choice):"";
    c.alignment.SetActive(ChapterSnapshotView.ForkAlignment(state,i)!=null);Highlight(c,false,true);}
  }
  // The region id of choice i: the snapshot's fork choice name is the region name; the id is read through the view.
  static string RegionAt(JObject state,int i)=>ChapterSnapshotView.ForkRegion(state,i);
  void ForkKeys(){for(int i=0;i<cardCount;i++)if(Input.GetKeyDown(KeyCode.Alpha1+i)||Input.GetKeyDown(KeyCode.Keypad1+i))Press(i);}
  // Button press: one {fork:n}; the pressed card lights up and the others dim until the kernel leaves the fork (next snapshot).
  public void Press(int i){
   if(i<0||i>=cardCount||pendingChoice!=0)return;var session=app?app.HudSession:null;
   if(session==null||!app.HudCanInput||!ChapterSnapshotView.ForkWaiting(session.State))return;
   pendingChoice=cards[i].choice;pressHoldUntil=Time.unscaledTime+PressHold;app.GetComponent<RpgAudio>()?.Click();
   session.Command("tick",new JObject{{"fork",pendingChoice}});
   for(int k=0;k<cardCount;k++)Highlight(cards[k],k==i,false);
  }
  static void Highlight(Card c,bool pressed,bool open){
   c.plate.SetColors(pressed?new Color(.22f,.19f,.13f,.97f):Dark,pressed?Gold:Rim);c.disk.SetColors(new Color(.06f,.07f,.09f),pressed?Gold:Rim);
   c.group.alpha=open||pressed?1:.45f;c.button.interactable=open;
  }

  // ---- pick notice ----
  void BuildToast(){
   toast=Rect("PickNotice",root);toast.anchorMin=toast.anchorMax=toast.pivot=new Vector2(.5f,1);toast.anchoredPosition=new Vector2(0,-ToastTop);
    toast.sizeDelta=new Vector2(270,36);
   toastGroup=toast.gameObject.AddComponent<CanvasGroup>();toastGroup.blocksRaycasts=false;toastGroup.interactable=false;
   Plate(toast,new Color(.06f,.07f,.09f,.88f),Gold,1.5f);
   var g=Rect("Glyph",toast);g.anchorMin=g.anchorMax=g.pivot=new Vector2(0,.5f);g.anchoredPosition=new Vector2(8,0);g.sizeDelta=Vector2.one*28;
   toastGlyph=g.gameObject.AddComponent<ChapterBranchGlyph>();toastGlyph.raycastTarget=false;
   toastText=Label(toast,"Text","",13,TextAlignmentOptions.MidlineLeft);toastText.color=Ink;var tr=toastText.rectTransform;
   tr.anchorMin=Vector2.zero;tr.anchorMax=Vector2.one;tr.offsetMin=new Vector2(42,0);tr.offsetMax=new Vector2(-8,0);Fit(toastText);
   toast.gameObject.SetActive(false);
  }
  void ShowPick(int choice,string region,bool auto){
   lastPickAuto=auto;var name=data!=null?data.RegionName(region):region;var b=data?.BranchOf(choice);
   toastGlyph.Set(b?.icon);toastText.text=(auto?"AUTO 선택 · ":"")+ChapterHudRules.Circled(choice)+" "+name+(auto?"":" · 이제 돌아갈 수 없다");
   toastUntil=Time.unscaledTime+ToastSeconds;
  }

  // ---- result ----
  void BuildResult(){
   result=Rect("Result",root);Stretch(result);var dim=result.gameObject.AddComponent<Image>();dim.color=new Color(.02f,.03f,.04f,.62f);dim.raycastTarget=true;
   var p=Rect("Panel",result);p.anchorMin=p.anchorMax=p.pivot=new Vector2(.5f,1);p.anchoredPosition=new Vector2(0,-ResultTop);
    p.sizeDelta=new Vector2(ResultW,ResultH);Plate(p,Dark,Rim,2);
   resultTitle=Label(p,"Title","",24,TextAlignmentOptions.Center);resultTitle.color=Gold;resultTitle.fontStyle=FontStyles.Bold;
    TopBox(resultTitle.rectTransform,0,16,ResultW,34);
   resultSub=Label(p,"Subtitle","",12,TextAlignmentOptions.Center);resultSub.color=Muted;TopBox(resultSub.rectTransform,0,52,ResultW,18);
   Divider(p,80);resultTime=Row(p,"걸린 시간",90);resultKills=Row(p,"처치",114);resultBranch=Row(p,"고른 갈래",138);Divider(p,168);
   var head=Label(p,"TicketHead","정산 티켓 · 연습판이라 지급 없음",12,TextAlignmentOptions.MidlineLeft);head.color=Gold;TopBox(head.rectTransform,22,176,ResultW-44,18);
   for(int i=0;i<TicketRows;i++){tickets[i]=Label(p,"Ticket"+i,"",11,TextAlignmentOptions.MidlineLeft);tickets[i].color=Muted;
    TopBox(tickets[i].rectTransform,30,198+i*17,ResultW-52,17);Fit(tickets[i]);}
   ticketTotal=Label(p,"TicketTotal","",12.5f,TextAlignmentOptions.MidlineLeft);ticketTotal.color=Ink;ticketTotal.fontStyle=FontStyles.Bold;Fit(ticketTotal);
   ticketOdds=Label(p,"TicketOdds","",11,TextAlignmentOptions.MidlineLeft);ticketOdds.color=Muted;Fit(ticketOdds);
   
   ResultButton(p,"Restart","다시 시작",22,316,170,40,new Color(.30f,.24f,.13f,.97f),Gold,Restart);
   ResultButton(p,"Lobby","로비로",204,316,104,40,new Color(.09f,.11f,.14f,.97f),Rim,Lobby);
   result.gameObject.SetActive(false);
  }
  void FillResult(JObject state){
   resultFilled=true;var r=ChapterResultText.From(state,data,lastPickAuto);
   resultTitle.text=r.Title;resultSub.text=r.Subtitle;resultTime.text=r.Time;resultKills.text=r.Kills;resultBranch.text=r.Branches;
   for(int i=0;i<TicketRows;i++){bool on=i<r.TicketRows.Count;tickets[i].gameObject.SetActive(on);if(on)tickets[i].text=r.TicketRows[i];}
   ticketTotal.text=r.TicketTotal;ticketOdds.text=r.TicketOdds;
   // Sum and odds right under the last ticket row shown.
   float y=198+Mathf.Min(TicketRows,r.TicketRows.Count)*17+4;TopBox(ticketTotal.rectTransform,22,y,ResultW-44,19);
    TopBox(ticketOdds.rectTransform,22,y+20,ResultW-44,17);
  }
  // "다시 시작" restarts chapter 1 from where this run was entered (lobby 시작 = field, 보스 = boss region, 마을 = hub).
  public void Restart(){if(!app)return;app.GetComponent<RpgAudio>()?.Click();lastPickAuto=false;app.RestartChapterTrial();}
  void Lobby(){if(!app)return;app.GetComponent<RpgAudio>()?.Click();app.HudMenu("lobby");}

  // ---- building blocks ----
  TextMeshProUGUI Row(RectTransform p,string key,float y){
   var k=Label(p,key,key,13,TextAlignmentOptions.MidlineLeft);k.color=Muted;TopBox(k.rectTransform,22,y,110,22);
   var v=Label(p,key+"Value","",14,TextAlignmentOptions.MidlineRight);v.color=Ink;v.fontStyle=FontStyles.Bold;TopBox(v.rectTransform,110,y,ResultW-132,22);
    Fit(v);return v;
  }
  void Divider(RectTransform p,float y){var d=Rect("Divider",p);TopBox(d,22,y,ResultW-44,1);
   d.gameObject.AddComponent<Image>().color=new Color(Rim.r,Rim.g,Rim.b,.6f);}
  void ResultButton(RectTransform p,string id,string text,float x,float y,float w,float h,Color body,Color edge,UnityEngine.Events.UnityAction action){
   var r=Rect(id,p);TopBox(r,x,y,w,h);var a=Plate(r,body,edge,2);a.raycastTarget=true;var b=r.gameObject.AddComponent<Button>();b.targetGraphic=a;
   b.navigation=new Navigation{mode=Navigation.Mode.None};b.onClick.AddListener(action);
   var t=Label(r,"Text",text,15,TextAlignmentOptions.Center);t.fontStyle=FontStyles.Bold;t.color=edge==Gold?Gold:Ink;Stretch(t.rectTransform);
  }
  static IslandHudArt Plate(RectTransform r,Color body,Color edge,float width)=>Art(r,IslandHudArt.Kind.Plate,body,edge,width);
  static IslandHudArt Art(RectTransform r,IslandHudArt.Kind kind,Color body,Color edge,float width){
   var a=r.gameObject.AddComponent<IslandHudArt>();a.shape=kind;a.liquid=body;a.edge=edge;a.edgeWidth=width;a.raycastTarget=false;return a;
  }
  TextMeshProUGUI Label(Transform parent,string name,string text,float size,TextAlignmentOptions align){
   var r=Rect(name,parent);var t=r.gameObject.AddComponent<TextMeshProUGUI>();t.font=font;t.fontSize=size;t.text=text;t.alignment=align;t.color=Ink;
   t.raycastTarget=false;t.textWrappingMode=TextWrappingModes.NoWrap;t.overflowMode=TextOverflowModes.Overflow;return t;
  }
  static void Fit(TextMeshProUGUI t){t.enableAutoSizing=true;t.fontSizeMax=t.fontSize;t.fontSizeMin=Mathf.Max(7,t.fontSize*.7f);}
  static void SetActive(RectTransform r,bool on){if(r&&r.gameObject.activeSelf!=on)r.gameObject.SetActive(on);}
  static RectTransform Rect(string name,Transform parent){var go=new GameObject(name,typeof(RectTransform));go.transform.SetParent(parent,false);
   return (RectTransform)go.transform;}
  static void Stretch(RectTransform r){r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;}
  // x, y from the parent's top-left corner.
  static void TopLeft(RectTransform r,float x,float y,float w,float h){r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x,-y);
   r.sizeDelta=new Vector2(w,h);}
  static void TopBox(RectTransform r,float x,float y,float w,float h)=>TopLeft(r,x,y,w,h);
  public void Dispose(){if(root)Object.Destroy(root.gameObject);}
 }
}
