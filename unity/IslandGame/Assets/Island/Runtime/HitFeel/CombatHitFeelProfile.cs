using System;
using UnityEngine;
namespace IslandGame {
 // skill-vfx-hitfeel-20261129: display-only hit feel of the hero's hits on mobs (normal zones). Nothing here changes kernel time,
 // damage, contact or input: the hero pose is never held, only the hit mob's display is (see CombatHitFeel).
 // One asset, Resources/CombatHitFeel. preset picks one of the named rows; enabled = false is the look before this work.
 [CreateAssetMenu(menuName="Island/Combat hit feel profile")]
 public sealed class CombatHitFeelProfile:ScriptableObject {
  public const string ResourceName="CombatHitFeel";
  public bool enabled=true;
  [Tooltip("0 = 약하게, 1 = 기본, 2 = 강하게")] public int preset=1;
  public HitFeelTuning[] presets=HitFeelTuning.Defaults();
  // Shaders of the white overlay and of the kill burst (kept here so a build includes them).
  public Shader overlayShader,burstShader;
  // hitfeel-death-20261130: styled mob deaths (null = MobDeathTable code defaults) and the goo drop shader of the pop.
  public MobDeathTable deaths;public Shader gooShader;
  public HitFeelTuning Tuning=>presets!=null&&presets.Length>0?presets[Mathf.Clamp(preset,0,presets.Length-1)]:HitFeelTuning.Standard;
  // Skill effect sizes for ElectricErtelVfx / ReferenceCombatVfx (identity when the hit feel is off = the look before).
  public SkillVfxLook Look=>enabled?SkillVfxLook.From(Tuning):SkillVfxLook.Identity;
  public static CombatHitFeelProfile Load(){
   var p=Resources.Load<CombatHitFeelProfile>(ResourceName);
   if(p)return p;
   p=CreateInstance<CombatHitFeelProfile>();p.name="CombatHitFeel (code defaults)";p.hideFlags=HideFlags.DontSave;return p;
  }
 }
 // Size / brightness multipliers of the existing skill effects (1 = as before). Passed by Battle3DView each frame (SetLook).
 public struct SkillVfxLook {
  public float hit,storm,ball,arc,water,glow;
  public static SkillVfxLook Identity=>new SkillVfxLook{hit=1,storm=1,ball=1,arc=1,water=1,glow=1};
  public static SkillVfxLook From(in HitFeelTuning t)=>new SkillVfxLook{hit=Pos(t.hitDischargeScale),storm=Pos(t.stormScale),ball=Pos(t.ballScale),
    arc=Pos(t.arcScale),water=Pos(t.waterScale),glow=Pos(t.skillGlow)};
  static float Pos(float v)=>v>0?v:1;
 }
 [Serializable]
 public struct HitFeelTuning {
  public string name;
  [Header("맞음 · 흰 번쩍임 (가산)")]
  [Tooltip("s")] public float flashSeconds;
  [Tooltip("share of flashSeconds held at full white before the fade")] [Range(0,1)] public float flashWhiteShare;
  [Tooltip("added white, 1 = full white on the dark battle camera")] public float flashPeak;
  [Header("맞음 · 표시 홀드와 흔들림")]
  [Tooltip("s, the hit mob's pose stays; the kernel keeps running")] public float holdSeconds;
  [Tooltip("m, shake along the hit direction during the hold")] public float jitterMeters;
  [Tooltip("Hz of that shake (30 = one flip per 60 fps frame)")] public float jitterHz;
  [Tooltip("m, display push along the hit direction after the hold")] public float pushMeters;
  [Tooltip("s, the push of a live mob eases back to its kernel place")] public float returnSeconds;
  [Header("처치 · 빛과 파편")]
  [Tooltip("m, glow diameter")] public float burstGlowMeters;
  [Tooltip("s")] public float burstSeconds;
  public int shardCount;
  [Tooltip("m/s")] public float shardSpeed;
  [Tooltip("m")] public float shardSize;
  [Header("카메라 · 여러 마리 동시 처치")]
  [Tooltip("off in every preset (user 2026-11-30: no camera shake, a mob death instead); on = the 2026-11-29 shake")]
  public bool multiKillShake;
  public int multiKillCount;
  [Tooltip("s, kills this close together count as one moment")] public float multiKillWindow;
  [Tooltip("m")] public float shakeMeters;
  [Tooltip("s")] public float shakeSeconds;
  [Header("스킬 이펙트 · 세로 전장")]
  [Tooltip("Electric_HitDischarge size on each electric hit (1 = before)")] public float hitDischargeScale;
  [Tooltip("lightning strike (Electric_StormSkill) size (1 = before)")] public float stormScale;
  [Tooltip("lightning ball size (1 = before)")] public float ballScale;
  [Tooltip("arc mine discharge size (1 = before)")] public float arcScale;
  [Tooltip("water droplet size (1 = before)")] public float waterScale;
  [Tooltip("brightness of those electric skill effects (1 = before)")] public float skillGlow;

  public static HitFeelTuning Light=>new HitFeelTuning{name="약하게",flashSeconds=.09f,flashWhiteShare=.35f,flashPeak=.75f,holdSeconds=.05f,
    jitterMeters=.02f,jitterHz=30,pushMeters=.06f,returnSeconds=.14f,
   burstGlowMeters=.7f,burstSeconds=.14f,shardCount=6,shardSpeed=2.6f,shardSize=.055f,multiKillShake=false,multiKillCount=5,multiKillWindow=.12f,
     shakeMeters=.015f,shakeSeconds=.10f,
   hitDischargeScale=1.15f,stormScale=1.1f,ballScale=1.15f,arcScale=1.1f,waterScale=1.15f,skillGlow=1.1f};
  public static HitFeelTuning Standard=>new HitFeelTuning{name="기본",flashSeconds=.12f,flashWhiteShare=.45f,flashPeak=1f,holdSeconds=.07f,
    jitterMeters=.03f,jitterHz=30,pushMeters=.10f,returnSeconds=.16f,
   burstGlowMeters=.95f,burstSeconds=.17f,shardCount=9,shardSpeed=3.2f,shardSize=.07f,multiKillShake=false,multiKillCount=3,multiKillWindow=.12f,
     shakeMeters=.03f,shakeSeconds=.12f,
   hitDischargeScale=1.35f,stormScale=1.2f,ballScale=1.35f,arcScale=1.25f,waterScale=1.3f,skillGlow=1.2f};
  public static HitFeelTuning Strong=>new HitFeelTuning{name="강하게",flashSeconds=.15f,flashWhiteShare=.5f,flashPeak=1.25f,holdSeconds=.09f,
    jitterMeters=.045f,jitterHz=30,pushMeters=.15f,returnSeconds=.18f,
   burstGlowMeters=1.2f,burstSeconds=.2f,shardCount=12,shardSpeed=3.8f,shardSize=.085f,multiKillShake=false,multiKillCount=3,multiKillWindow=.12f,
     shakeMeters=.05f,shakeSeconds=.14f,
   hitDischargeScale=1.55f,stormScale=1.3f,ballScale=1.5f,arcScale=1.4f,waterScale=1.45f,skillGlow=1.3f};
  public static HitFeelTuning[] Defaults()=>new[]{Light,Standard,Strong};
 }
}
