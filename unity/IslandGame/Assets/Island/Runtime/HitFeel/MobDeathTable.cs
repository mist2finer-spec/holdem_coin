using System;
using UnityEngine;
namespace IslandGame {
 // hitfeel-death-20261130 (user 2026-11-30: no camera shake on kills; a mob death instead). How a mob killed by the hero dies in a
 // normal zone, display only: pushed off and squashed along the last hit, a white swell, then it pops into goo and essence motes.
 // One asset referenced by CombatHitFeelProfile.deaths. A new mob kind is a new entry (species id range; the first match wins).
 // level picks 약하게 / 기본 / 강하게 of every entry. enabled = false is the death before this work (squash or electric burn).
 [CreateAssetMenu(menuName="Island/Mob death table")]
 public sealed class MobDeathTable:ScriptableObject {
  public const int LevelCount=3;
  public bool enabled=true;
  [Tooltip("0 = 약하게, 1 = 기본, 2 = 강하게")] public int level=1;
  public MobDeathEntry[] entries=MobDeathEntry.Defaults();
  // The death of a species at a level (-1 = the table level). false = no styled death (the look before).
  // burnOnElectric: an electric kill keeps the burn (BurnDissolve) after the launch instead of the pop.
  public bool Find(int species,int levelOverride,out MobDeathTuning tuning,out Color goo,out Color essence,out bool burnOnElectric){
   tuning=default;goo=essence=Color.white;burnOnElectric=false;
   if(!enabled||entries==null)return false;
   int pick=Mathf.Clamp(levelOverride>=0?levelOverride:level,0,LevelCount-1);
   for(int i=0;i<entries.Length;i++){
    var e=entries[i];
    if(species<e.speciesMin||species>e.speciesMax||e.levels==null||e.levels.Length==0)continue;
    tuning=e.levels[Mathf.Min(pick,e.levels.Length-1)];goo=e.goo;essence=e.essence;burnOnElectric=e.burnOnElectric;return true;
   }
   return false;
  }
  public static MobDeathTable CodeDefaults(){
   var t=CreateInstance<MobDeathTable>();t.name="MobDeathTable (code defaults)";t.hideFlags=HideFlags.DontSave;return t;
  }
 }
 [Serializable]
 public struct MobDeathEntry {
  public string name;
  [Tooltip("kernel species id range (inclusive)")] public int speciesMin,speciesMax;
  [Tooltip("goo drops")] public Color goo;
  [Tooltip("essence motes rising from the pop")] public Color essence;
  [Tooltip("off: an electric kill pops like the others (element glow). on: pushed off, then the electric burn of 2026-11-23")]
  public bool burnOnElectric;
  [Tooltip("약하게 / 기본 / 강하게")] public MobDeathTuning[] levels;
  // Slimes (1001-1049: slimes and slime bosses); every other species also uses the slime look (the normal-zone 3D view draws a slime).
  public static MobDeathEntry[] Defaults()=>new[]{Slime("슬라임",1001,1049),Slime("그 밖 (슬라임 모습)",int.MinValue,int.MaxValue)};
  static MobDeathEntry Slime(string name,int from,int to)=>new MobDeathEntry{name=name,speciesMin=from,speciesMax=to,
   goo=new Color(.42f,.86f,.24f,1),essence=new Color(1,.93f,.62f,1),levels=MobDeathTuning.Defaults()};
 }
 [Serializable]
 public struct MobDeathTuning {
  public string name;
  [Header("몸 · 튕겨 나감 (마지막 타 방향)")]
  [Tooltip("s, after the hit hold")] public float launchSeconds;
  [Tooltip("m along the hit direction")] public float launchMeters;
  [Tooltip("m, top of the small hop")] public float hopMeters;
  [Tooltip("impact squash: width +stretch, height -0.6 x stretch, easing out over the launch")] public float stretch;
  [Tooltip("deg, tips away from the hero")] public float tiltDegrees;
  [Header("몸 · 부풀며 하얘짐")]
  [Tooltip("s")] public float swellSeconds;
  [Tooltip("body scale at the end of the swell")] public float swellScale;
  [Tooltip("landing squash at the start of the swell (height -x)")] public float landSquash;
  [Tooltip("added white at the end of the swell")] public float whitePeak;
  [Header("몸 · 터짐")]
  [Tooltip("s, the body spreads flat and is gone")] public float popSeconds;
  [Header("터짐 입자")]
  [Tooltip("m, element glow diameter")] public float glowMeters;
  [Tooltip("s")] public float glowSeconds;
  public int gooCount;
  [Tooltip("m/s")] public float gooSpeed;
  [Tooltip("m")] public float gooSize;
  public int essenceCount;
  [Tooltip("m/s up")] public float essenceRise;
  [Tooltip("m")] public float essenceSize;
  [Tooltip("s")] public float essenceSeconds;

  public static MobDeathTuning Light=>new MobDeathTuning{name="약하게",launchSeconds=.10f,launchMeters=.28f,hopMeters=.08f,stretch=.18f,tiltDegrees=10,
   swellSeconds=.06f,swellScale=1.1f,landSquash=.22f,whitePeak=.75f,popSeconds=.05f,
   glowMeters=1f,glowSeconds=.18f,gooCount=7,gooSpeed=2.4f,gooSize=.12f,essenceCount=5,essenceRise=1f,essenceSize=.1f,essenceSeconds=.55f};
  public static MobDeathTuning Standard=>new MobDeathTuning{name="기본",launchSeconds=.12f,launchMeters=.45f,hopMeters=.15f,stretch=.28f,tiltDegrees=18,
   swellSeconds=.07f,swellScale=1.18f,landSquash=.32f,whitePeak=1,popSeconds=.05f,
   glowMeters=1.3f,glowSeconds=.22f,gooCount=12,gooSpeed=3f,gooSize=.16f,essenceCount=8,essenceRise=1.2f,essenceSize=.13f,essenceSeconds=.7f};
  public static MobDeathTuning Strong=>new MobDeathTuning{name="강하게",launchSeconds=.14f,launchMeters=.65f,hopMeters=.24f,stretch=.38f,tiltDegrees=28,
   swellSeconds=.08f,swellScale=1.3f,landSquash=.42f,whitePeak=1.25f,popSeconds=.06f,
   glowMeters=1.7f,glowSeconds=.26f,gooCount=18,gooSpeed=3.6f,gooSize=.2f,essenceCount=12,essenceRise=1.4f,essenceSize=.16f,essenceSeconds=.85f};
  public static MobDeathTuning[] Defaults()=>new[]{Light,Standard,Strong};
 }
}
