using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;
namespace IslandGame {
 // skill-vfx-hitfeel-20261129 (user 2026-11-29: "스킬 이펙트·타격감 업데이트"; reference: rea REPORT "맞음과 처치").
 // Display-only reaction of mobs to the hero's hits in a normal zone:
 //  - hit: an additive white overlay (HitFlashOverlay), a short pose hold of that mob (its animation is not sampled), a shake along the
 //    hit direction during the hold, then a small push (a live mob eases back; the kernel position never changes).
 //  - kill: the death (squash or electric burn) starts when the hold ends; light + shards burst there in the element colour.
 //  - several kills at one moment: a weak, short camera shake through CombatFeedbackRouter.AddImpact (toggle + amount in the profile).
 // The kernel clock, the hero pose, input and damage are untouched (input first: the hero never waits for a hold).
 public sealed class CombatHitFeel:IDisposable {
  sealed class Mob{public float hitAt=-100,holdAt=-100,killAt=-100;public Vector3 dir=Vector3.right;public Color color;public bool killed,burst;}
  sealed class Skin{public Renderer[] renderers;public Material[][] plain,flashed;public Material overlay;public bool on;public float shown=-1;}
  static readonly int FlashColorId=Shader.PropertyToID("_FlashColor");
  readonly CombatHitFeelProfile profile;readonly HitFeelBurstVfx burst;
  readonly Dictionary<string,Mob> mobs=new Dictionary<string,Mob>();readonly Dictionary<Transform,Skin> looks=new Dictionary<Transform,Skin>();
  readonly HashSet<int> seen=new HashSet<int>();readonly float[] kills=new float[16];int killCursor;float lastShake=-100;string session;float lastTime=-1;
  // QA / review: this instance only (the asset stays as it is). -1 = the profile's preset; Off = the look before.
  int presetOverride=-1;bool off;
  public void Override(int preset,bool turnOff){presetOverride=preset;off=turnOff;if(off)ResetState();}
  public bool Enabled=>profile&&profile.enabled&&!off;
  public HitFeelTuning Tuning=>!profile?HitFeelTuning.Standard:presetOverride>=0&&profile.presets!=null
    &&presetOverride<profile.presets.Length?profile.presets[presetOverride]:profile.Tuning;
  public SkillVfxLook Look=>Enabled?SkillVfxLook.From(Tuning):SkillVfxLook.Identity;
  // QA counters.
  public int Hits{get;private set;}public int Kills{get;private set;}public int Shakes{get;private set;}public int Bursts=>burst.Bursts;
  public CombatHitFeel(Transform parent,CombatHitFeelProfile profile){
   this.profile=profile;burst=new HitFeelBurstVfx(parent,profile?profile.burstShader:null);ClearKills();
  }
  void ClearKills(){for(int i=0;i<kills.Length;i++)kills[i]=float.NaN;}
  // Once per frame before the mobs are drawn (Battle3DView.PreparePresentation). heroPosition: the hero root (hit direction origin).
  public void Ingest(JObject state,float time,Vector3 heroPosition,CombatFeedbackRouter router){
   if(!Enabled||state==null)return;
   string id=HitFeelSnapshot.Session(state);if(id!=session||time<lastTime-.5f){ResetState();session=id;}lastTime=time;
   var t=Tuning;bool any=false;var fx=HitFeelSnapshot.Fx(state);int count=fx?.Count??0;
   for(int i=0;i<count;i++){
    var e=fx[i];if(!HitFeelSnapshot.HeroHitOnMob(e,out int eventId,out string target,out float contact))continue;
    // A hit is taken up to Lead before its contact: the snapshot can already show the mob dead while the shown time is just before it.
    if(contact-time>HitFeelTiming.Lead||seen.Contains(eventId))continue;seen.Add(eventId);if(time-contact>.45f)continue;
    if(!mobs.TryGetValue(target,out var m)){m=new Mob();mobs.Add(target,m);}
    m.hitAt=contact;if(HitFeelTiming.RestartsHold(contact,m.holdAt,t.holdSeconds))m.holdAt=contact;
    var d=HitFeelSnapshot.Point(e)-heroPosition;d.y=0;m.dir=d.sqrMagnitude>1e-4f?d.normalized:new Vector3(HitFeelSnapshot.HeroFacing(state)<0?-1:1,0,0);
    m.color=ElementColor(HitFeelSnapshot.Element(e));Hits++;any=true;
   }
   if(seen.Count>2048)seen.Clear();
   // The snapshot can bring the hp drop a tick after the damage fx: hit mobs stay candidates for .3 s.
   if(any||candidates>0)FindKills(state,time);
   if(t.multiKillShake&&router!=null&&time-lastShake>t.multiKillWindow&&HitFeelTiming.MultiKill(kills,time,t.multiKillWindow,t.multiKillCount)){
    lastShake=time;Shakes++;router.AddImpact(time,t.shakeMeters,t.shakeSeconds);ClearKills();
   }
  }
  int candidates;readonly List<string> stale=new List<string>();
  void FindKills(JObject state,float time){
   candidates=0;stale.Clear();
   foreach(var pair in mobs){var m=pair.Value;
    if(m.killed||time-m.hitAt>.3f){if(time-m.hitAt>3)stale.Add(pair.Key);continue;}
    if(!HitFeelSnapshot.Dead(state,pair.Key)){candidates++;continue;}
    m.killed=true;m.killAt=m.hitAt;m.holdAt=m.hitAt;Kills++;kills[killCursor++%kills.Length]=m.killAt;
   }
   for(int i=0;i<stale.Count;i++)mobs.Remove(stale[i]);
  }
  // Per mob draw (Battle3DView.Draw, after the root is placed): overlay, offset, burst. true = hold this mob's pose this frame.
  public bool Present(string id,Transform presentationRoot,Transform model,float time){
   if(!presentationRoot)return false;
   if(!Enabled||!mobs.TryGetValue(id,out var m)){Rest(presentationRoot,model);return false;}
   var t=Tuning;var look=LookOf(model);
   float holdEnd=m.holdAt+t.holdSeconds,flashSeconds=m.killed?Mathf.Min(t.flashSeconds,holdEnd-m.hitAt):t.flashSeconds;
   SetOverlay(look,HitFeelTiming.Flash(time-m.hitAt,flashSeconds,t.flashWhiteShare)*t.flashPeak);
   presentationRoot.localPosition=m.dir*HitFeelTiming.Offset(time-m.holdAt,t,m.killed);
   if(m.killed&&!m.burst&&time>=HitFeelTiming.BurstAt(m.killAt,t.holdSeconds)){
    m.burst=true;var at=look!=null&&look.renderers.Length>0&&look.renderers[0]?look.renderers[0].bounds.center:model.position+Vector3.up*.2f;
    bool low=IslandFrameBudget.Current&&IslandFrameBudget.Current.Policy.Level>=1;burst.Play(at,m.color,m.dir,t,!low);
   }
   return m.killed?HitFeelTiming.HoldsDeath(time-m.holdAt,t.holdSeconds):HitFeelTiming.Holding(time-m.holdAt,t.holdSeconds);
  }
  // A drawn mob without a reaction (or a pooled visual reused for a new id): no offset, no overlay.
  void Rest(Transform presentationRoot,Transform model){
   if(presentationRoot.localPosition!=Vector3.zero)presentationRoot.localPosition=Vector3.zero;
   if(model&&looks.TryGetValue(model,out var look))SetOverlay(look,0);
  }
  Skin LookOf(Transform model){
   if(!model)return null;if(looks.TryGetValue(model,out var look))return look;
   var list=new List<Renderer>();foreach(var r in model.GetComponentsInChildren<Renderer>(true))if(r is SkinnedMeshRenderer||r is MeshRenderer)list.Add(r);
   var shader=profile&&profile.overlayShader?profile.overlayShader:Shader.Find("Island/Hit Flash Overlay");
   look=new Skin{renderers=list.ToArray(),plain=new Material[list.Count][],flashed=new Material[list.Count][],overlay=shader?new Material(shader){
     name="Hit flash overlay · "+model.parent?.parent?.name}:null};
   looks.Add(model,look);return look;
  }
  // amount = added white (0 = off). The overlay slot is added / removed by swapping prepared arrays (none built per frame).
  void SetOverlay(Skin look,float amount){
   if(look==null||!look.overlay)return;bool want=amount>.001f;
   if(want){if(Mathf.Abs(amount-look.shown)>.002f){look.overlay.SetColor(FlashColorId,new Color(amount,amount,amount,1));look.shown=amount;}}
   if(want==look.on)return;
   for(int i=0;i<look.renderers.Length;i++){var r=look.renderers[i];if(!r)continue;
    if(want){var current=r.sharedMaterials;if(look.plain[i]==null||!Same(look.plain[i],current)){look.plain[i]=current;
      look.flashed[i]=new Material[current.Length+1];Array.Copy(current,look.flashed[i],current.Length);look.flashed[i][current.Length]=look.overlay;}
     r.sharedMaterials=look.flashed[i];}
    else if(look.plain[i]!=null)r.sharedMaterials=look.plain[i];
   }
   look.on=want;if(!want)look.shown=-1;
  }
  static bool Same(Material[] a,Material[] b){if(a.Length!=b.Length)return false;for(int i=0;i<a.Length;i++)if(a[i]!=b[i])return false;return true;}
  // Element colours of the existing skill effects (ReferenceCombatVfx.EffectColor): electric / lightning violet, water cyan,
  // otherwise the warm blade colour.
  public static Color ElementColor(string element)=>
   ElectricErtelVfx.IsElectricElement(element)?ReferenceCombatVfx.EffectColor(2)
   :element=="water"?ReferenceCombatVfx.EffectColor(6):ReferenceCombatVfx.EffectColor(0);
  void ResetState(){foreach(var look in looks.Values)SetOverlay(look,0);mobs.Clear();seen.Clear();ClearKills();lastShake=-100;burst.Clear();}
  public void Dispose(){
   foreach(var pair in looks){SetOverlay(pair.Value,0);if(pair.Value.overlay)UnityEngine.Object.Destroy(pair.Value.overlay);}
   looks.Clear();mobs.Clear();burst.Dispose();
  }
 }
 // The kernel snapshot fields the hit feel reads (rule 3: only here).
 public static class HitFeelSnapshot {
  public static string Session(JObject state)=>(string)state["id"];
  public static JArray Fx(JObject state)=>state["fx"] as JArray;
  public static float HeroFacing(JObject state)=>NativeCombatPresentation.N(state["hero"]?["facing"],1);
  // A damage fx of the hero on a mob ("mob<id>") with its contact time.
  public static bool HeroHitOnMob(JToken e,out int eventId,out string target,out float contact){
   eventId=0;target=null;contact=0;
   if((string)e["kind"]!="damage"||e["contactAt"]==null)return false;
   target=(string)e["target"];if(target==null||!target.StartsWith("mob",StringComparison.Ordinal))return false;
   eventId=(int?)e["id"]??0;contact=NativeCombatPresentation.N(e["contactAt"]);return true;
  }
  public static string Element(JToken e)=>(string)e["element"];
  public static Vector3 Point(JToken e){var p=e["point"];return p==null?Vector3.zero:new Vector3(NativeCombatPresentation.N(p["x"])/100,
    NativeCombatPresentation.N(p["y"])/100,(NativeCombatPresentation.N(p["z"],5000)-5000)/100);}
  // The mob with display id "mob<id>" has hp <= 0 (dead or dying) in this snapshot.
  public static bool Dead(JObject state,string displayId){
   if(!(state["mobs"] is JArray list))return false;
   for(int i=0;i<list.Count;i++){var m=list[i];var id=m["id"]??m["slot"];if(id==null||!Matches(displayId,id))continue;
     return NativeCombatPresentation.N(m["hp"])<=0;}
   return false;
  }
  // "mob" + id without building the string.
  static bool Matches(string displayId,JToken id){
   if(id.Type==JTokenType.Integer){long v=(long)id;int n=displayId.Length-3;if(n<=0)return false;long parsed=0;for(int i=3;i<displayId.Length;i++){
     char c=displayId[i];if(c<'0'||c>'9')return false;parsed=parsed*10+(c-'0');}return parsed==v;}
   var s=(string)id;return s!=null&&displayId.Length==s.Length+3&&string.CompareOrdinal(displayId,3,s,0,s.Length)==0;
  }
 }
}
