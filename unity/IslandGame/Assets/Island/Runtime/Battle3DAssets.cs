using UnityEngine;
using Newtonsoft.Json.Linq;

namespace IslandGame {
 [CreateAssetMenu(menuName="Island/Battle 3D Assets")]
 public sealed class Battle3DAssets : ScriptableObject {
  public GameObject hero, slime;
  public Material heroMaterial, slimeMaterial;
  public AnimationClip idle, run, walk, jumpStart, jumpLoop, jumpLand, roll, slide, death, hit;
  public AnimationClip attack1, attack2, attack3, combo, heavy, dash, spell, slimeIdle;
  public float heroHeight=1.3f, slimeHeight=.62f;
  public float heroYaw=90;
  [Header("Optional hero kit (empty = the original hero)")]
  // Kernel kit id sent in the boot JSON ("pink-iai"). Only a kit asset found under KitResource sets it.
  public string kit;
  // Keep the model's own materials (cel + outline slots) instead of heroMaterial.
  public bool keepModelMaterials;
  // Metres of one run-clip cycle. 0 = the original rule (3.8 m per clip second).
  public float runStrideMeters;
  // Blade bone of the model (tip/guard in its local space) used for the blade trail.
  public string bladeBone;public Vector3 bladeTipLocal, bladeGuardLocal;
  // Bone whose height (root space, idle pose) is the model height. Empty = skinned bounds.
  public string heightBone;
  public AnimationClip iai1, iai2, iai3, iaiRecover, iaiRecoverFrom1, iaiRecoverFrom2, skill, avoid, knockback;
  // Rows 4-5 (pinkglass-combo45, 2026-11-30) and the recover after row 4. Optional: a kit without them shows row 3 / the plain recover.
  public AnimationClip iai4, iai5, iaiRecoverFrom4;
  // Row 6 (combo6, 2026-11-30: PG_c6_6 = the old row 3 cut, faster wind-up). Optional: a kit without it shows row 3.
  // The six-cut kit sets rows 3-5 to PG_c6_3..5 and leaves iaiRecoverFrom4 empty (PG_c6_4 does not end in PG_iai4's last pose).
  public AnimationClip iai6;
  // Clips that keep their feet on the ground by the lowest bone (body clips, kernel owns height and travel).
  public AnimationClip[] groundedClips;
  // quarter-run-v1 (2026-11-23): the run of the QuarterView (Planar) display. Side25D keeps run (PG_dash_loop). Empty = run in both views.
  // PG_quarter_run = art #32 v3 (legs, hips, torso) + reference-jog arms, baked on the kit tracks; one cycle = runQuarterStrideMeters (game metres).
  public AnimationClip runQuarter;public float runQuarterStrideMeters;
  // Walk (2026-12-01, MotionBricks b): walk = PG_walk_loop_mb2b (QuarterView), walkSide = PG_walk_loop_side_mb2b (Side25D, same motion);
  // body = MB 50% walk, katana/scabbard at the waist as in PG_walk_loop, both hands free (scabbard-grip walk archived).
  // One cycle of either = walkStrideMeters (game metres). Picked over the run by HeroGait from the stick's requested speed.
  public AnimationClip walkSide;public float walkStrideMeters;
  public bool IsKit=>!string.IsNullOrEmpty(kit);
  public bool KitComplete=>IsKit&&hero&&slime&&slimeIdle&&idle&&run&&iai1&&iai2&&iai3&&iaiRecover&&skill;

  // Loading. The kit lives in Assets/Island/Characters/PinkGlass (Resources/PinkGlassKit; moved out of LocalRev2Reconstruction 2026-11-23).
  public const string DefaultResource="Battle3DAssets",KitResource="PinkGlassKit/Battle3DAssets";
  public static string KitResourcePath=KitResource; // test hook: point at a missing name to see the fallback
  public static Battle3DAssets LoadKit(){var k=Resources.Load<Battle3DAssets>(KitResourcePath);return k&&k.KitComplete?k:null;}
  public static Battle3DAssets LoadDefault()=>Resources.Load<Battle3DAssets>(DefaultResource);
  public static Battle3DAssets LoadForBattle()=>LoadKit()??LoadDefault();
  // The one helper both boot builders use: the kit id when the kit asset is present, else null (no key).
  public static string HeroKitBootId(){var k=LoadKit();return k?k.kit:null;}
  // boss-kit-hero-20261121: the boss mode and the zone-10 boss take the kit hero too. The old hero of the boss fight is kept behind
  // one option (event maps later): BossHeroOverride="legacy" from code, or the dev pref island.dev.bossHero="legacy" (Editor /
  // development build). Then the boot carries bossHero:"legacy" and the boss mode carries no heroKit (kernel: the pre-kit boss).
  public const string DevBossHeroKey="island.dev.bossHero";
  public static string BossHeroOverride;
  public static bool BossHeroLegacy=>BossHeroOverride=="legacy"||BossHeroOverride==null&&DevControls&&PlayerPrefs.GetString(DevBossHeroKey,"")=="legacy";
  public static JObject WithHeroKit(JObject boot){if(boot==null)return boot;var mode=(string)boot["mode"];if(mode!="mount"&&mode!="boss")return boot;var id=HeroKitBootId();if(string.IsNullOrEmpty(id))return boot;
   if(BossHeroLegacy){boot["bossHero"]="legacy";if(mode=="boss")return boot;}boot["heroKit"]=id;return boot;}
  // Run options for both boot builders, called after WithHeroKit (U0). AUTO also casts the skill slots, left first (K1), in mount and boss modes.
  // A development build may carry the kit tempo stage chosen on the HUD (K6, 0/1/2); no choice = no key = the kernel default.
  // Forks stay off until U1 (same build as the MountZoneStream nextZone change).
  public const string DevKitTempoKey="island.dev.kitTempo";
  public static bool DevControls=>Debug.isDebugBuild||Application.isEditor;
  public static int DevKitTempo{
   get=>DevControls&&PlayerPrefs.HasKey(DevKitTempoKey)?PlayerPrefs.GetInt(DevKitTempoKey):-1;
   set{if(value<0)PlayerPrefs.DeleteKey(DevKitTempoKey);else PlayerPrefs.SetInt(DevKitTempoKey,value);PlayerPrefs.Save();}
  }
  // Boss beams test (2026-11-22): a development build may start the kit boss at a lower HP (pref island.dev.bossStartHP, e.g. 520 of
  // 2000 = just above the 25 % last-stand ring). No pref = no key = the kernel default. Kit boots only (legacy ignores it in the kernel).
  public const string DevBossStartHPKey="island.dev.bossStartHP";
  public static int DevBossStartHP{
   get=>DevControls&&PlayerPrefs.HasKey(DevBossStartHPKey)?PlayerPrefs.GetInt(DevBossStartHPKey):-1;
   set{if(value<=0)PlayerPrefs.DeleteKey(DevBossStartHPKey);else PlayerPrefs.SetInt(DevBossStartHPKey,value);PlayerPrefs.Save();}
  }
  public static JObject WithRunOptions(JObject boot){if(boot==null)return boot;boot["autoSkills"]=true;int tempo=DevKitTempo;if(tempo>=0&&boot["heroKit"]!=null)boot["kitTempo"]=tempo;int hp=DevBossStartHP;if(hp>0&&boot["heroKit"]!=null)boot["bossStartHP"]=hp;return boot;}

  public bool Loops(AnimationClip c)=>c&&(c==idle||c==run||c==walk||c==jumpLoop||c==slide||c==runQuarter||c==walkSide);
  // The clip the view shows: runQuarter replaces run in the QuarterView (planar) when present; walkSide replaces walk in the side view.
  public AnimationClip ViewClip(AnimationClip c,bool planar){
   if(!c)return c;if(planar&&runQuarter&&c==run)return runQuarter;
   return !planar&&walkSide&&c==walk?walkSide:c;
  }
  public bool IsRun(AnimationClip c)=>c&&(c==run||c==runQuarter);
  public bool IsWalk(AnimationClip c)=>c&&(c==walk||c==walkSide);
  // Run or walk: the gait clips (phase kept across a swap, clock driven by the distance walked).
  public bool IsGait(AnimationClip c)=>IsRun(c)||IsWalk(c);
  // Metres per clip second of a gait clip (gait sync): kit = one baked cycle per stride; the original hero 3.8.
  public float StridePerClipSecond(AnimationClip c){
   if(c&&c==runQuarter&&runQuarterStrideMeters>0)return runQuarterStrideMeters/Mathf.Max(.01f,c.length);
   if(IsWalk(c)&&walkStrideMeters>0)return walkStrideMeters/Mathf.Max(.01f,c.length);
   return runStrideMeters>0&&c?runStrideMeters/Mathf.Max(.01f,c.length):3.8f;
  }
  public bool Grounded(AnimationClip c){if(!c||groundedClips==null)return false;foreach(var g in groundedClips)if(g==c)return true;return false;}
  public AnimationClip HeroClip(string action,string after=null) {
   if(IsKit)return KitClip(action,after);
   if(string.IsNullOrEmpty(action))return idle;
   if(action.StartsWith("attack")) {
    if(action=="attack2")return attack2;
    if(action=="attack3")return attack3;
    if(action=="attack4")return heavy;
    if(action=="attack5")return combo;
    return attack1;
   }
   if(action=="walk")return walk?walk:run;
   if(action.StartsWith("run"))return run;
   if(action.StartsWith("jump"))return action=="jump1"?jumpStart:action=="jump5"?jumpLand:jumpLoop;
   if(action.StartsWith("sliding"))return slide;
   if(action.StartsWith("avoid")||action.StartsWith("dodge"))return roll;
   if(action=="dash"||action=="rush")return dash?dash:run;
   if(action=="skill1")return heavy?heavy:attack3;
   if(action.StartsWith("skill"))return spell;
   if(action.StartsWith("death")||action.StartsWith("die"))return death;
   if(action.StartsWith("defeat")||action.StartsWith("damage"))return hit;
   return idle;
  }
  // The recover clip after a row: rows 1, 2 (and 4 when iaiRecoverFrom4 is set) end in their own pose; the others take the plain
  // recover (row 6 ends in its first pose; rows 3-5 of the six-cut kit blend into it).
  AnimationClip KitRecover(string after){
   if(after=="iai1"&&iaiRecoverFrom1)return iaiRecoverFrom1;
   if(after=="iai2"&&iaiRecoverFrom2)return iaiRecoverFrom2;
   if(after=="iai4"&&iaiRecoverFrom4)return iaiRecoverFrom4;
   return iaiRecover;
  }
  // Kernel kit action names (KERNEL_KIT_CONTRACT §2). Every clip is baked 1:1 with kernel time.
  AnimationClip KitClip(string action,string after){
   if(string.IsNullOrEmpty(action)||action.StartsWith("stay"))return idle;
   if(action=="iai1")return iai1;if(action=="iai2")return iai2;if(action=="iai3")return iai3;
   if(action=="iai4")return iai4?iai4:iai3;if(action=="iai5")return iai5?iai5:iai3;if(action=="iai6")return iai6?iai6:iai3;
   if(action=="iai_recover")return KitRecover(after);
   if(action.StartsWith("run"))return run;
   if(action=="walk")return walk?walk:run;
   if(action=="dash"||action=="rush")return dash?dash:run;
   if(action.StartsWith("skill"))return skill;
   if(action.StartsWith("avoid")||action.StartsWith("dodge"))return avoid?avoid:run;
   if(action.StartsWith("jump"))return action=="jump1"?jumpStart:action=="jump5"?jumpLand:jumpLoop;
   if(action.StartsWith("sliding"))return slide;
   if(action=="knockback"||action=="knockdown"||action=="getup")return knockback?knockback:hit;
   if(action.StartsWith("death")||action.StartsWith("die"))return death;
   if(action.StartsWith("defeat")||action.StartsWith("damage"))return hit;
   if(action.StartsWith("attack"))return iai1;
   return idle;
  }
 }
}
