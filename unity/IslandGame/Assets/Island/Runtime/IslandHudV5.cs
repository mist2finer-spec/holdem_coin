using System;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace IslandGame {
 // Portrait battle HUD v5 (user-approved layout, maintenance/ui-hud-gesture-20261129/LAYOUT_B_20261129.md "확정 v5").
 // Presentation only: every action goes through the same IslandApp Hud* calls as the old bottom group (kernel decides).
 // Own root Canvas: CanvasScaler 390x844 (Expand), sorted under the main battle canvas so its menu / result popups cover this one.
 // The top 574 units are the game view (IslandBattleHud.Layout shrinks the battle stage to it); the bottom 270 is the control panel.
 // Everything is anchored to the bottom (panel) or to the game-view bottom edge (flasks, AUTO); left items to the left edge, right-thumb
 // items to the right edge, so other portrait ratios only widen the gap between the two groups.
 public sealed class IslandHudV5 {
  public const float RefW=390,RefH=844,GameH=574,PanelH=RefH-GameH;
  // Kernel slot behind each screen slot A-D. The kernel has 6 slots; 4 and 5 have no button here (keyboard 5/6 still cast them).
  public static readonly int[] KernelSlot={0,1,2,3};
  static readonly IslandHudGlyph.Kind[] Gesture={IslandHudGlyph.Kind.Line,IslandHudGlyph.Kind.V,IslandHudGlyph.Kind.Circle,IslandHudGlyph.Kind.DoubleTap};
  // v5 rectangles: x, y (top-left on 390x844), size.
  static readonly Vector3 OrbHP=new Vector3(10,584,72),OrbMP=new Vector3(99,584,72),Stick=new Vector3(12,668,160),Flasks=new Vector3(6,506,64),
   Jump=new Vector3(317,687,60),Dash=new Vector3(247,761,56),Auto=new Vector3(344,528,38),Grow=new Vector3(340,782,44);
  public static Vector3 StickFrame=>Stick;
  static readonly Vector3[] Skills={new Vector3(177,768,50),new Vector3(200,697,50),new Vector3(247,637,50),new Vector3(323,620,50)};
  // VesperFlasks types. kernel = the existing potion it drinks (null = display and charge count only; effects and charge rules are not
  // decided yet, systems-level-designer). Capacities are the temporary numbers from the layout note.
  public sealed class FlaskType{public string id,name,kernel;public int capacity;}
  public static readonly FlaskType[] Types={
   new FlaskType{id="Life",name="생명",kernel="health",capacity=5},new FlaskType{id="Mana",name="마나",kernel="mana",capacity=5},
   new FlaskType{id="Stamina",name="기력",capacity=4},new FlaskType{id="Ward",name="보호",capacity=3},
   new FlaskType{id="Swiftness",name="신속",capacity=3},new FlaskType{id="Focus",name="집중",capacity=3}};
  public readonly int[] FlaskSlots={0,1,3,4};// default: life, mana, ward, swiftness
  static readonly Color Ink=new Color(.95f,.92f,.85f),Gold=new Color(.79f,.65f,.38f),Rim=new Color(.56f,.49f,.33f),Dark=new Color(.17f,.18f,.22f),AutoOn=new Color(.89f,.75f,.42f);

  readonly IslandApp app;readonly TMP_FontAsset font;readonly Action<string,Action> dispatch;readonly RectTransform stage;readonly IslandHudV5Art art;
  GameObject root;Canvas canvas;RectTransform area,panel;
  public IslandHudStick StickControl{get;private set;}
  public GameObject Root=>root;
  public HudLiquidFx LiquidFx=>liquidFx;
  readonly Button[] skill=new Button[4];readonly Image[] sweep=new Image[4];readonly TextMeshProUGUI[] cdText=new TextMeshProUGUI[4];readonly GameObject[] locks=new GameObject[4];
  Button jump,dash,auto,grow;Image dashSweep;TextMeshProUGUI autoText;IslandHudArt autoArt;RectTransform dropup;
  Component hpOrb,mpOrb;IslandHudArt hpOrbFallback,mpOrbFallback;float hpShown=-1,mpShown=-1;
  HudLiquidFx liquidFx;int hpFx=-1,mpFx=-1;readonly int[] flaskFx={-1,-1,-1,-1};// liquid motion (HudLiquid/)
  readonly Button[] flask=new Button[4];readonly Vesper.UI.VesperFlask[] flaskArt=new Vesper.UI.VesperFlask[4];readonly TextMeshProUGUI[] flaskText=new TextMeshProUGUI[4];readonly CanvasGroup[] flaskGroup=new CanvasGroup[4];
  readonly int[] localCharges=new int[4],shownCharges={-1,-1,-1,-1},shownCapacity={-1,-1,-1,-1};readonly int[] kernelCapacity={3,3,3,3};
  IslandHudGlyph reticle;int reticleMob=-1;Vector2 reticlePoint;float reticleUntil;int pendingSlot=-1;float pendingUntil;int lastAimAttack=-1;
  Rect oldSafe;Vector2 oldScreen;int autoShown=-1;
  public bool DropupOpen=>dropup&&dropup.gameObject.activeSelf;
  public bool ReticleVisible=>reticle&&reticle.gameObject.activeSelf;
  public string LastAim{get;private set;}

  public IslandHudV5(IslandApp app,TMP_FontAsset font,Action<string,Action> dispatch,RectTransform stage){this.app=app;this.font=font;this.dispatch=dispatch;this.stage=stage;art=IslandHudV5Art.Load();}

  public void Build(Transform parent){
   root=new GameObject("RpgHudV5Canvas",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));root.transform.SetParent(parent,false);
   canvas=root.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=19;liquidFx=new HudLiquidFx(canvas);
   var scaler=root.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(RefW,RefH);scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
   // Panel backing: the bottom 270 plus whatever lies under the safe area (gesture bar) — opaque, the battle camera does not draw here.
   panel=Rect("ControlPanel",root.transform);panel.anchorMin=Vector2.zero;panel.anchorMax=new Vector2(1,0);panel.pivot=new Vector2(.5f,0);
   var back=panel.gameObject.AddComponent<Image>();back.color=new Color(.137f,.169f,.114f);back.raycastTarget=true;
   var line=Rect("TopLine",panel);line.anchorMin=new Vector2(0,1);line.anchorMax=Vector2.one;line.pivot=new Vector2(.5f,1);line.sizeDelta=new Vector2(0,1);line.gameObject.AddComponent<Image>().color=new Color(.56f,.49f,.33f);
   area=Rect("SafeArea",root.transform);
   BuildOrbs();BuildStick();BuildFlasks();BuildSkills();BuildButtons();BuildGrow();
   reticle=Rect("SkillAim",stage).gameObject.AddComponent<IslandHudGlyph>();reticle.kind=IslandHudGlyph.Kind.Reticle;reticle.color=new Color(1,.88f,.54f);reticle.raycastTarget=false;
   var rr=reticle.rectTransform;rr.anchorMin=rr.anchorMax=new Vector2(0,1);rr.pivot=new Vector2(.5f,.5f);rr.sizeDelta=new Vector2(60,60);reticle.gameObject.SetActive(false);
   for(int i=0;i<4;i++)localCharges[i]=Types[FlaskSlots[i]].capacity;
   Layout();root.SetActive(false);
  }

  void BuildOrbs(){
   hpOrb=Orb("HealthOrb",art?art.healthOrb:null,OrbHP,new Color(.86f,.2f,.28f),out hpOrbFallback);
   mpOrb=Orb("ManaOrb",art?art.manaOrb:null,OrbMP,new Color(.22f,.5f,.95f),out mpOrbFallback);
   if(hpOrb)hpFx=liquidFx.Attach(hpOrb.gameObject,HudVesselShape.Circle);if(mpOrb)mpFx=liquidFx.Attach(mpOrb.gameObject,HudVesselShape.Circle);
  }
  Component Orb(string name,GameObject prefab,Vector3 v,Color color,out IslandHudArt fallback){
   fallback=null;var slot=PlaceL(Rect(name,area),v.x,v.y,v.z,v.z);
   if(prefab){var go=UnityEngine.Object.Instantiate(prefab,slot,false);var r=(RectTransform)go.transform;r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;r.localScale=Vector3.one;
    foreach(var g in go.GetComponentsInChildren<Graphic>(true))g.raycastTarget=false;return go.GetComponent<GlassOrbUI.GlassOrbHUD>();}
   fallback=slot.gameObject.AddComponent<IslandHudArt>();fallback.shape=IslandHudArt.Kind.Orb;fallback.liquid=color;fallback.raycastTarget=false;return null;
  }
  void BuildStick(){
   var r=PlaceL(Rect("MovementStick",area),Stick.x,Stick.y,Stick.z,Stick.z);
   var g=SpriteOr(r,art?art.stickBase:null,IslandHudArt.Kind.Round,new Color(.05f,.08f,.1f,.38f));g.raycastTarget=true;
   StickControl=r.gameObject.AddComponent<IslandHudStick>();StickControl.app=app;
   var knob=Rect("Knob",r);knob.anchorMin=knob.anchorMax=knob.pivot=Vector2.one*.5f;knob.sizeDelta=Vector2.one*Mathf.Round(Stick.z*.39f);
   SpriteOr(knob,art?art.stickThumb:null,IslandHudArt.Kind.Round,new Color(.12f,.16f,.2f,.85f)).raycastTarget=false;StickControl.knob=knob;
  }
  // VesperFlasks: square slots of 64 overlapping at a 0.7 pitch (45), left to right; later slots draw (and take touches) on top.
  void BuildFlasks(){
   float size=Flasks.z,pitch=Mathf.Round(size*.7f);var belt=PlaceL(Rect("FlaskBelt",area),Flasks.x,Flasks.y,size+3*pitch,size);
   for(int i=0;i<4;i++){int n=i;var type=Types[FlaskSlots[i]];var r=Rect("Flask"+i,belt);r.anchorMin=r.anchorMax=r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(i*pitch,0);r.sizeDelta=new Vector2(size,size);
    var hit=r.gameObject.AddComponent<Image>();hit.color=new Color(0,0,0,0);hit.raycastTarget=true;
    flask[i]=r.gameObject.AddComponent<Button>();flask[i].targetGraphic=hit;flask[i].transition=Selectable.Transition.None;flask[i].navigation=new Navigation{mode=Navigation.Mode.None};
    flask[i].onClick.AddListener(()=>dispatch("flask:"+n,()=>Drink(n)));flaskGroup[i]=r.gameObject.AddComponent<CanvasGroup>();
    var prefab=art&&art.flasks!=null&&FlaskSlots[i]<art.flasks.Length?art.flasks[FlaskSlots[i]]:null;
    if(prefab){var go=UnityEngine.Object.Instantiate(prefab,r,false);var fr=(RectTransform)go.transform;fr.anchorMin=Vector2.zero;fr.anchorMax=Vector2.one;fr.offsetMin=fr.offsetMax=Vector2.zero;fr.localScale=Vector3.one;
     foreach(var g in go.GetComponentsInChildren<Graphic>(true))g.raycastTarget=false;flaskArt[i]=go.GetComponent<Vesper.UI.VesperFlask>();
     flaskFx[i]=liquidFx.Attach(go,HudVesselShape.Chamber);}
    else{var a=Rect("Fallback",r);Stretch(a);var f=a.gameObject.AddComponent<IslandHudArt>();f.shape=IslandHudArt.Kind.Flask;f.liquid=type.kernel=="mana"?new Color(.25f,.55f,.95f):new Color(.86f,.24f,.32f);f.raycastTarget=false;}
    var label=Label(r,"Charges","",9,TextAlignmentOptions.Center);var lr=(RectTransform)label.transform;lr.anchorMin=new Vector2(.5f,0);lr.anchorMax=new Vector2(.5f,0);lr.pivot=new Vector2(.5f,0);lr.anchoredPosition=new Vector2(0,-1);lr.sizeDelta=new Vector2(30,12);
    var pill=Rect("ChargesBack",r);pill.SetSiblingIndex(label.transform.GetSiblingIndex());pill.anchorMin=lr.anchorMin;pill.anchorMax=lr.anchorMax;pill.pivot=lr.pivot;pill.anchoredPosition=lr.anchoredPosition;pill.sizeDelta=new Vector2(26,11);pill.gameObject.AddComponent<Image>().color=new Color(.06f,.07f,.09f,.82f);
    flaskText[i]=label;}
  }
  void BuildSkills(){
   for(int i=0;i<4;i++){int n=i;var v=Skills[i];var r=PlaceR(Rect("Skill"+KernelSlot[i],area),v.x,v.y,v.z,v.z);
    var sprite=art&&art.skills!=null&&i<art.skills.Length?art.skills[i]:null;var g=SpriteOr(r,sprite,IslandHudArt.Kind.Round,new Color(.07f,.1f,.13f,.92f));g.raycastTarget=true;
    var b=r.gameObject.AddComponent<Button>();b.targetGraphic=g;b.navigation=new Navigation{mode=Navigation.Mode.None};
    if(sprite){b.transition=Selectable.Transition.SpriteSwap;b.spriteState=new SpriteState{pressedSprite=At(art.skillsPressed,i),disabledSprite=At(art.skillsDisabled,i),highlightedSprite=null,selectedSprite=null};}
    b.onClick.AddListener(()=>dispatch("skill:"+KernelSlot[n],()=>Cast(n)));skill[i]=b;
    var s=Rect("Cooldown",r);Stretch(s);s.offsetMin=s.offsetMax=Vector2.zero;sweep[i]=s.gameObject.AddComponent<Image>();sweep[i].sprite=art&&art.round?art.round:null;sweep[i].color=new Color(0,0,0,.62f);
    sweep[i].type=Image.Type.Filled;sweep[i].fillMethod=Image.FillMethod.Radial360;sweep[i].fillOrigin=2;sweep[i].fillClockwise=false;sweep[i].raycastTarget=false;sweep[i].gameObject.SetActive(false);
    cdText[i]=Label(r,"CooldownText","",17,TextAlignmentOptions.Center);Stretch((RectTransform)cdText[i].transform);cdText[i].fontStyle=FontStyles.Bold;cdText[i].gameObject.SetActive(false);
    var l=Rect("skill_slot_lock",r);l.anchorMin=l.anchorMax=l.pivot=Vector2.one*.5f;l.sizeDelta=Vector2.one*24;var la=l.gameObject.AddComponent<IslandHudArt>();la.shape=IslandHudArt.Kind.IconLock;la.liquid=new Color(.75f,.76f,.78f);la.raycastTarget=false;locks[i]=l.gameObject;l.gameObject.SetActive(false);
    // Gesture mark on the lower-right rim (badge 20).
    var badge=Rect("Gesture",r);badge.anchorMin=badge.anchorMax=new Vector2(1,0);badge.pivot=new Vector2(.5f,.5f);badge.anchoredPosition=new Vector2(-4,4);badge.sizeDelta=Vector2.one*20;
    var bb=badge.gameObject.AddComponent<IslandHudArt>();bb.shape=IslandHudArt.Kind.Round;bb.liquid=new Color(.11f,.13f,.16f);bb.edge=new Color(.79f,.70f,.49f);bb.edgeWidth=1.5f;bb.raycastTarget=false;
    var gl=Rect("Mark",badge);Stretch(gl);var glyph=gl.gameObject.AddComponent<IslandHudGlyph>();glyph.kind=Gesture[i];glyph.color=new Color(.96f,.91f,.76f);glyph.raycastTarget=false;}
  }
  void BuildButtons(){
   jump=SpriteButton("Jump",Jump,art?art.jump:null,art?art.jumpPressed:null,art?art.jumpDisabled:null,"점프",()=>app.HudJump());
   // Dash: the kernel {dash:true} command (rpg-hero-dash.ts), not the dodge/roll. It aims with the stick, else the nearest enemy.
   dash=SpriteButton("Dash",Dash,art?art.dash:null,art?art.dashPressed:null,art?art.dashDisabled:null,"대시",()=>app.HudDash());
   dashSweep=CooldownCover((RectTransform)dash.transform);
   var r=PlaceR(Rect("Auto",area),Auto.x,Auto.y,Auto.z,Auto.z);autoArt=r.gameObject.AddComponent<IslandHudArt>();autoArt.shape=IslandHudArt.Kind.Round;autoArt.edgeWidth=2;autoArt.raycastTarget=true;
   auto=r.gameObject.AddComponent<Button>();auto.targetGraphic=autoArt;auto.navigation=new Navigation{mode=Navigation.Mode.None};auto.onClick.AddListener(()=>dispatch("auto",app.HudAuto));
   autoText=Label(r,"AutoText","AUTO",10,TextAlignmentOptions.Center);Stretch((RectTransform)autoText.transform);autoText.fontStyle=FontStyles.Bold;autoText.characterSpacing=4;
  }
  Button SpriteButton(string name,Vector3 v,Sprite normal,Sprite pressed,Sprite disabled,string caption,Action action){
   var r=PlaceR(Rect(name,area),v.x,v.y,v.z,v.z);var g=SpriteOr(r,normal,IslandHudArt.Kind.Round,new Color(.05f,.08f,.1f,.6f));g.raycastTarget=true;
   var b=r.gameObject.AddComponent<Button>();b.targetGraphic=g;b.navigation=new Navigation{mode=Navigation.Mode.None};b.onClick.AddListener(()=>dispatch(name,action));
   if(normal){b.transition=Selectable.Transition.SpriteSwap;b.spriteState=new SpriteState{pressedSprite=pressed,disabledSprite=disabled};}
   else{var t=Label(r,"Caption",caption,13,TextAlignmentOptions.Center);Stretch((RectTransform)t.transform);}
   return b;
  }
  // Growth drop-up: the items are not decided yet, so it holds four empty places.
  void BuildGrow(){
   var r=PlaceR(Rect("GrowMenu",area),Grow.x,Grow.y,Grow.z,Grow.z);var a=r.gameObject.AddComponent<IslandHudArt>();a.shape=IslandHudArt.Kind.Plate;a.liquid=Dark;a.edge=Rim;a.edgeWidth=2;a.raycastTarget=true;
   grow=r.gameObject.AddComponent<Button>();grow.targetGraphic=a;grow.navigation=new Navigation{mode=Navigation.Mode.None};grow.onClick.AddListener(()=>{app.GetComponent<RpgAudio>()?.Click();SetDropup(!DropupOpen);});
   var ch=Rect("Chevron",r);ch.anchorMin=ch.anchorMax=new Vector2(.5f,1);ch.pivot=new Vector2(.5f,1);ch.anchoredPosition=new Vector2(0,-6);ch.sizeDelta=Vector2.one*16;var cg=ch.gameObject.AddComponent<IslandHudGlyph>();cg.kind=IslandHudGlyph.Kind.ChevronUp;cg.thickness=.19f;cg.color=new Color(.96f,.91f,.76f);cg.raycastTarget=false;
   var t=Label(r,"GrowText","성장",10,TextAlignmentOptions.Center);var tr=(RectTransform)t.transform;tr.anchorMin=new Vector2(0,0);tr.anchorMax=new Vector2(1,0);tr.pivot=new Vector2(.5f,0);tr.anchoredPosition=new Vector2(0,5);tr.sizeDelta=new Vector2(0,14);
   // Column above the button, right edges aligned, 6 apart (tuner: flex column-reverse, bottom = button top + 6).
   dropup=Rect("GrowDropup",area);dropup.anchorMin=dropup.anchorMax=dropup.pivot=new Vector2(1,0);dropup.anchoredPosition=new Vector2(-(RefW-Grow.x-Grow.z),RefH-Grow.y+6);dropup.sizeDelta=new Vector2(64,4*40+3*6);
   for(int i=0;i<4;i++){var item=Rect("GrowSlot"+i,dropup);item.anchorMin=item.anchorMax=item.pivot=new Vector2(1,0);item.anchoredPosition=new Vector2(0,i*46);item.sizeDelta=new Vector2(64,40);
    var ia=item.gameObject.AddComponent<IslandHudArt>();ia.shape=IslandHudArt.Kind.Plate;ia.liquid=new Color(.08f,.09f,.11f,.94f);ia.edge=Rim;ia.edgeWidth=1.5f;ia.raycastTarget=true;
    var ib=item.gameObject.AddComponent<Button>();ib.targetGraphic=ia;ib.navigation=new Navigation{mode=Navigation.Mode.None};ib.onClick.AddListener(()=>SetDropup(false));
    var it=Label(item,"Text","빈 칸",12,TextAlignmentOptions.Center);Stretch((RectTransform)it.transform);it.color=new Color(.62f,.6f,.55f);}
   dropup.gameObject.SetActive(false);
  }
  // The flask belt and AUTO sit on the game view, where the main canvas (drawn above this one) has the tap-to-attack surface.
  // IslandHudStageHole on that surface lets touches on them through to this canvas.
  public bool CoversGameViewControl(Vector2 screen){
   if(!root||!root.activeInHierarchy)return false;var belt=area.Find("FlaskBelt") as RectTransform;
   return belt&&belt.gameObject.activeInHierarchy&&RectTransformUtility.RectangleContainsScreenPoint(belt,screen,null)||auto&&auto.gameObject.activeInHierarchy&&RectTransformUtility.RectangleContainsScreenPoint((RectTransform)auto.transform,screen,null);
  }
  // remaining / total seconds of the dash cooldown (from DashHudView); 0 hides the cover.
  public void DashCooldown(float remaining,float total){bool on=remaining>0&&total>0;if(dashSweep.gameObject.activeSelf!=on)dashSweep.gameObject.SetActive(on);if(on)dashSweep.fillAmount=Mathf.Clamp01(remaining/total);}
  Image CooldownCover(RectTransform parent){var s=Rect("Cooldown",parent);Stretch(s);var img=s.gameObject.AddComponent<Image>();img.sprite=art&&art.round?art.round:null;img.color=new Color(0,0,0,.62f);img.type=Image.Type.Filled;img.fillMethod=Image.FillMethod.Radial360;img.fillOrigin=2;img.fillClockwise=false;img.raycastTarget=false;s.gameObject.SetActive(false);return img;}
  public void SetDropup(bool open){if(dropup&&dropup.gameObject.activeSelf!=open)dropup.gameObject.SetActive(open);}

  // Skill tap: the kernel aims (skillAim -> skillTarget: the nearest living target within the skill's reach, else straight ahead).
  // It has no pack target, so the aim mark shows the nearest living enemy at the moment the cast starts (see Tick).
  void Cast(int i){pendingSlot=KernelSlot[i];pendingUntil=Time.unscaledTime+1.5f;app.HudSkill(KernelSlot[i]);}
  void Drink(int i){var type=Types[FlaskSlots[i]];
   if(type.kernel!=null){app.HudDrink(type.kernel);return;}
   if(localCharges[i]<=0)return;localCharges[i]--;}
  public void ResetLocalCharges(){for(int i=0;i<4;i++)localCharges[i]=Types[FlaskSlots[i]].capacity;}

  public void SetVisible(bool on){if(!root||root.activeSelf==on)return;root.SetActive(on);if(!on){SetDropup(false);if(StickControl)StickControl.ResetInput();reticle.gameObject.SetActive(false);pendingSlot=-1;}}

  // Screen pixels taken by the panel (from the screen bottom up to the game-view edge): the safe-area inset + 270 units.
  public float PanelScreenHeight(){float s=Mathf.Min(Screen.width/RefW,Screen.height/RefH);return Screen.safeArea.y+PanelH*s;}

  public void Layout(){
   var safe=Screen.safeArea;var screen=new Vector2(Screen.width,Screen.height);if(safe==oldSafe&&screen==oldScreen)return;oldSafe=safe;oldScreen=screen;
   area.anchorMin=new Vector2(safe.x/Screen.width,safe.y/Screen.height);area.anchorMax=new Vector2(safe.xMax/Screen.width,safe.yMax/Screen.height);area.offsetMin=area.offsetMax=Vector2.zero;
   float s=Mathf.Min(Screen.width/RefW,Screen.height/RefH);panel.sizeDelta=new Vector2(0,PanelH+safe.y/s);panel.anchoredPosition=Vector2.zero;
  }

  // Every frame: what can be pressed (same rules as the old buttons).
  public void RefreshInput(JObject state,bool active){
   for(int i=0;i<4;i++)skill[i].interactable=active&&RpgContracts.CanCast(state,KernelSlot[i]);
   jump.interactable=active&&(bool?)state?["jumpReady"]==true;auto.interactable=active;grow.interactable=active;
   var dashView=DashHudView.Read(state);dash.interactable=active&&dashView.Available;DashCooldown(dashView.Cooldown,dashView.Total);
   var r=state?["resources"] as JObject;var hero=state?["hero"] as JObject;
   for(int i=0;i<4;i++){var type=Types[FlaskSlots[i]];bool ok;
    if(type.kernel!=null){float count=N(r?["potions"]?[type.kernel]),cd=N(r?["potionCooldowns"]?[type.kernel]);
     double ratio=type.kernel=="health"?RpgContracts.Ratio(hero?["hp"],hero?["maxHP"]):RpgContracts.Ratio(r?["mana"],r?["maxMana"]);ok=r!=null&&count>0&&cd<=0&&ratio<1;}
    else ok=localCharges[i]>0;
    flask[i].interactable=active&&ok;}
  }

  // Throttled with the main HUD text refresh.
  public void RefreshVisuals(JObject state,RpgSession session){
   var hero=state?["hero"] as JObject;var r=state?["resources"] as JObject;
   float hp=(float)RpgContracts.Ratio(hero?["hp"],hero?["maxHP"]),mp=r==null?0:(float)RpgContracts.Ratio(r["mana"],r["maxMana"]);
   SetOrb(hpOrb,hpOrbFallback,hp,ref hpShown,hpFx);SetOrb(mpOrb,mpOrbFallback,mp,ref mpShown,mpFx);
   for(int i=0;i<4;i++){int slot=KernelSlot[i];bool equipped=RpgContracts.SkillEnabled(state,slot);
    float cd=N(state?["cooldowns"]?[slot]),total=N(state?["cooldownTotals"]?[slot],cd);bool cooling=equipped&&cd>0;
    if(sweep[i].gameObject.activeSelf!=cooling)sweep[i].gameObject.SetActive(cooling);if(cooling)sweep[i].fillAmount=total>0?Mathf.Clamp01(cd/total):0;
    if(cdText[i].gameObject.activeSelf!=cooling)cdText[i].gameObject.SetActive(cooling);if(cooling)cdText[i].text=cd<1?cd.ToString("0.0"):Mathf.CeilToInt(cd).ToString();
    bool locked=!equipped&&!session.ReferencePreview;if(locks[i].activeSelf!=locked)locks[i].SetActive(locked);}
   for(int i=0;i<4;i++){var type=Types[FlaskSlots[i]];int count,capacity;float cd=0;
    if(type.kernel!=null){count=Mathf.RoundToInt(N(r?["potions"]?[type.kernel]));cd=N(r?["potionCooldowns"]?[type.kernel]);kernelCapacity[i]=Mathf.Max(kernelCapacity[i],count);capacity=kernelCapacity[i];}
    else{count=localCharges[i];capacity=type.capacity;}
    if(count!=shownCharges[i]||capacity!=shownCapacity[i]){bool first=shownCharges[i]<0;
     float was=shownCapacity[i]>0?(float)shownCharges[i]/shownCapacity[i]:0,now=capacity>0?(float)count/capacity:0;
     if(!first)liquidFx.Splash(flaskFx[i],now-was,Time.unscaledTime);
     shownCharges[i]=count;shownCapacity[i]=capacity;
     if(flaskArt[i]){if(first)flaskArt[i].SetFillImmediate(capacity>0?(float)count/capacity:0);else flaskArt[i].SetCharges(count,capacity);}}
    flaskText[i].text=cd>0?Mathf.CeilToInt(cd)+"s":count+"/"+capacity;flaskGroup[i].alpha=count<=0?.55f:1;}
   int on=session.Auto?1:0;if(on!=autoShown){autoShown=on;autoArt.SetColors(on==1?AutoOn:new Color(.17f,.18f,.22f),new Color(.79f,.70f,.49f));autoText.color=on==1?new Color(.11f,.09f,.06f):Ink;}
  }
  void SetOrb(Component orb,IslandHudArt fallback,float value,ref float shown,int fx){
   if(Mathf.Abs(value-shown)<.0005f)return;bool first=shown<0;if(!first)liquidFx.Splash(fx,value-shown,Time.unscaledTime);shown=value;
   if(orb is GlassOrbUI.GlassOrbHUD g){if(first)g.SetNormalizedImmediate(value);else g.SetNormalized(value);}else if(fallback)fallback.SetFill(value);
  }

  // Every frame: the aim mark. A manual tap arms it; when the kernel starts that slot's skill, the mark goes on the nearest living
  // enemy (what skillTarget picks when it is in reach) and follows it for 1.2 s. With no enemy it marks the cast centre.
  public void Tick(JObject state,NativeBattle battle,JObject map){
   if(!root||!root.activeInHierarchy)return;float now=Time.unscaledTime;
   liquidFx.Tick(HudLiquidView.Read(state),now,Time.unscaledDeltaTime);
   var hero=state?["hero"] as JObject;var motion=hero?["motion"] as JObject;
   if(pendingSlot>=0&&now>pendingUntil)pendingSlot=-1;
   if(pendingSlot>=0&&(string)motion?["kind"]=="skill"&&(int?)motion["slot"]==pendingSlot&&(int?)motion["attackId"]!=lastAimAttack){
    lastAimAttack=(int?)motion["attackId"]??-1;pendingSlot=-1;reticleUntil=now+1.2f;reticleMob=-1;
    float hx=N(hero["x"]),hy=N(hero["y"]),best=float.MaxValue;
    foreach(var m in state?["mobs"] as JArray??new JArray()){if(N(m["hp"])<=0)continue;float d=Mathf.Pow(N(m["x"])-hx,2)+Mathf.Pow(N(m["y"])-hy,2);if(d<best){best=d;reticleMob=(int?)m["id"]??-1;}}
    var t=motion["target"];reticlePoint=new Vector2(N(t?["x"],hx),N(t?["y"],hy));
    LastAim=reticleMob>=0?"mob:"+reticleMob:"point:"+reticlePoint;}
   bool show=now<reticleUntil&&battle;
   if(show){float x=reticlePoint.x,y=reticlePoint.y,elevation=N(hero?["elevation"]);bool unityBoss=false;
    if(reticleMob>=0){JToken mob=null;foreach(var m in state?["mobs"] as JArray??new JArray())if((int?)m["id"]==reticleMob){mob=m;break;}
     if(mob!=null){x=N(mob["x"]);y=N(mob["y"]);elevation=N(mob["elevation"],elevation);unityBoss=(bool?)mob["unityBoss"]==true;}}
    bool depthLane=(bool?)state?["mountSunday"]==true||unityBoss;float depth=depthLane?y-N(map?["laneY"],unityBoss?192:5000):0;
    var p=battle.ViewPoint(x,elevation+35,depth);show=p.x>=0&&p.x<=1&&p.y>=0&&p.y<=1;
    if(show){float age=1.2f-(reticleUntil-now),pulse=1+.25f*Mathf.Clamp01(1-age/.25f);var rr=reticle.rectTransform;rr.anchoredPosition=new Vector2(p.x*stage.rect.width,-p.y*stage.rect.height);rr.localScale=Vector3.one*pulse;
     var c=reticle.color;c.a=Mathf.Clamp01((reticleUntil-now)/.3f);reticle.color=c;}}
   if(reticle.gameObject.activeSelf!=show)reticle.gameObject.SetActive(show);
  }

  public void Dispose(){liquidFx?.Dispose();if(root)UnityEngine.Object.Destroy(root);if(reticle)UnityEngine.Object.Destroy(reticle.gameObject);}

  static Sprite At(Sprite[] list,int i)=>list!=null&&i<list.Length?list[i]:null;
  static float N(JToken t,float fallback=0)=>t==null||t.Type==JTokenType.Null?fallback:t.Value<float>();
  static RectTransform Rect(string name,Transform parent){var go=new GameObject(name,typeof(RectTransform));go.transform.SetParent(parent,false);return (RectTransform)go.transform;}
  static void Stretch(RectTransform r){r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;}
  // Left group: kept at its distance from the left and bottom edges. Right group: from the right and bottom edges.
  static RectTransform PlaceL(RectTransform r,float x,float y,float w,float h){r.anchorMin=r.anchorMax=r.pivot=Vector2.zero;r.anchoredPosition=new Vector2(x,RefH-y-h);r.sizeDelta=new Vector2(w,h);return r;}
  static RectTransform PlaceR(RectTransform r,float x,float y,float w,float h){r.anchorMin=r.anchorMax=r.pivot=new Vector2(1,0);r.anchoredPosition=new Vector2(-(RefW-x-w),RefH-y-h);r.sizeDelta=new Vector2(w,h);return r;}
  Graphic SpriteOr(RectTransform r,Sprite sprite,IslandHudArt.Kind kind,Color body){
   if(sprite){var img=r.gameObject.AddComponent<Image>();img.sprite=sprite;img.preserveAspect=true;img.raycastTarget=false;return img;}
   var a=r.gameObject.AddComponent<IslandHudArt>();a.shape=kind;a.liquid=body;a.edge=Gold;a.raycastTarget=false;return a;
  }
  TextMeshProUGUI Label(Transform parent,string name,string text,float size,TextAlignmentOptions align){
   var r=Rect(name,parent);var t=r.gameObject.AddComponent<TextMeshProUGUI>();t.font=font;t.fontSize=size;t.text=text;t.alignment=align;t.color=Ink;t.raycastTarget=false;t.textWrappingMode=TextWrappingModes.NoWrap;t.overflowMode=TextOverflowModes.Overflow;return t;
  }
 }
}
