using System;using System.Collections.Generic;using UnityEngine;using UnityEngine.Rendering;using UnityEngine.Rendering.Universal;
namespace IslandGame {
 // Presentation only. Existing Battle3DView owns camera, lights, terrain and the simulation clock.
 // Conversion runs only for created/streamed branches; no frame-wide scans, mesh baking or pose edits.
 [DisallowMultipleComponent]
 public sealed class BattleDioramaLook:MonoBehaviour {
  public bool BloomEnabled=true,DepthOfFieldEnabled,VignetteEnabled,RimEnabled,OutlineEnabled,LowQuality;
  public int ConvertedMaterials=>converted.Count;public int TrackedRenderers=>originals.Count;
  public bool Active=>settings!=null&&!disposed;
  BattleDioramaSettings settings;Camera camera;UniversalAdditionalCameraData cameraData;Volume volume;VolumeProfile profile;BattleForegroundOcclusion occlusion;bool disposed;
  Material heroSource,bossSource;readonly Dictionary<Material,Material> converted=new Dictionary<Material,Material>();
  readonly Dictionary<Renderer,Material[]> originals=new Dictionary<Renderer,Material[]>();readonly List<Renderer> scratch=new List<Renderer>(1024);
  readonly List<UnityEngine.Object> owned=new List<UnityEngine.Object>();Terrain terrain;TerrainData oldTerrain;Material oldTerrainMaterial;bool oldInstanced;
  readonly List<Material> animatedSources=new List<Material>(),animatedTargets=new List<Material>();
  AmbientMode oldAmbient;Color oldSky,oldEquator,oldGround,oldFogColor,oldCameraColor;bool oldFog,oldHDR,oldPost,oldProtect;Transform oldOcclusionTarget;FogMode oldFogMode;float oldFogStart,oldFogEnd,oldReflection;int oldVolumeMask,flags=-1;
  bool townDaylight;
  // Willowford grades in the existing URP color pass, including the low-cost presentation tier.
  public void SetTownDaylight(bool on){townDaylight=on;flags=-1;Tick(occlusion?occlusion.additionalTarget:null);}
  Bloom bloom;DepthOfField dof;Vignette vignette;
  public void Initialize(Transform world,Camera view){
   if(settings&&!disposed)return;disposed=false;flags=-1;settings=Resources.Load<BattleDioramaSettings>("BattleDioramaSettings");if(!settings||!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset)){settings=null;return;}
   camera=view;heroSource=Resources.Load<Battle3DAssets>("Battle3DAssets").heroMaterial;bossSource=Resources.Load<UnityBossAssets>("UnityBossAssets").bossMaterial;
   oldAmbient=RenderSettings.ambientMode;oldSky=RenderSettings.ambientSkyColor;oldEquator=RenderSettings.ambientEquatorColor;oldGround=RenderSettings.ambientGroundColor;oldFog=RenderSettings.fog;oldFogMode=RenderSettings.fogMode;oldFogStart=RenderSettings.fogStartDistance;oldFogEnd=RenderSettings.fogEndDistance;oldFogColor=RenderSettings.fogColor;oldReflection=RenderSettings.reflectionIntensity;oldHDR=camera.allowHDR;oldCameraColor=camera.backgroundColor;
   RenderSettings.ambientMode=AmbientMode.Trilight;RenderSettings.ambientSkyColor=settings.sky;RenderSettings.ambientEquatorColor=settings.equator;RenderSettings.ambientGroundColor=settings.ground;RenderSettings.reflectionIntensity=.75f;RenderSettings.fogMode=FogMode.Linear;RenderSettings.fogStartDistance=settings.fogStart;RenderSettings.fogEndDistance=settings.fogEnd;RenderSettings.fogColor=settings.farColor;camera.backgroundColor=settings.farColor;camera.allowHDR=true;
   foreach(var light in world.GetComponentsInChildren<Light>()){bool key=light.name.Contains("warm key");light.intensity=key?settings.keyIntensity:settings.fillIntensity;light.color=key?settings.keyColor:settings.fillColor;light.shadows=key?LightShadows.Soft:LightShadows.None;}
   var rig=camera.GetComponentInParent<BattleCameraController>();if(rig){occlusion=rig.GetComponent<BattleForegroundOcclusion>();oldProtect=occlusion.protectSideView;oldOcclusionTarget=occlusion.additionalTarget;occlusion.protectSideView=true;}
   terrain=world.GetComponentInChildren<Terrain>(true);if(terrain){oldTerrain=terrain.terrainData;oldTerrainMaterial=terrain.materialTemplate;oldInstanced=terrain.drawInstanced;if(settings.groundPalette)terrain.terrainData=settings.groundPalette;terrain.materialTemplate=settings.terrain;terrain.drawInstanced=true;}
   cameraData=camera.GetUniversalAdditionalCameraData();oldPost=cameraData.renderPostProcessing;oldVolumeMask=cameraData.volumeLayerMask;cameraData.volumeLayerMask=1<<30;
   var go=new GameObject("Battle diorama optional effects");go.transform.SetParent(world,false);go.layer=30;volume=go.AddComponent<Volume>();volume.isGlobal=true;volume.priority=20;profile=ScriptableObject.CreateInstance<VolumeProfile>();owned.Add(profile);foreach(var c in settings.volume.components){var copy=Instantiate(c);profile.components.Add(copy);owned.Add(copy);}volume.sharedProfile=profile;profile.TryGet(out bloom);profile.TryGet(out dof);profile.TryGet(out vignette);
   ApplyBranch(world);Tick(null);DynamicGI.UpdateEnvironment();
  }
  public void ApplyBranch(Transform branch){if(!Active||!branch)return;scratch.Clear();branch.GetComponentsInChildren(true,scratch);foreach(var r in scratch){if(originals.ContainsKey(r)||r is LineRenderer)continue;var source=r.sharedMaterials;originals.Add(r,source);var target=new Material[source.Length];for(int i=0;i<source.Length;i++)target[i]=Convert(source[i]);r.sharedMaterials=target;}scratch.Clear();}
  public void ForgetBranch(Transform branch){if(!Active||!branch)return;scratch.Clear();branch.GetComponentsInChildren(true,scratch);foreach(var r in scratch)if(originals.TryGetValue(r,out var source)){r.sharedMaterials=source;originals.Remove(r);}scratch.Clear();}
  Material Convert(Material source){if(!source)return source;if(converted.TryGetValue(source,out var cached))return cached;
   // Kit character materials (cel + outline) keep their own shader; matched by name only.
   string shader=source.shader.name;if(shader.StartsWith("Island/Source/")||shader.StartsWith("LocalRev2/"))return source;bool character=source==heroSource||source==bossSource,transparent=source.renderQueue>=3000||shader.Contains("Particles")||shader.Contains("Sprites"),cutout=source.IsKeywordEnabled("_ALPHATEST_ON")||shader.Contains("Cutout")||source.GetTag("RenderType",false)=="TransparentCutout";
   var template=character?(source==bossSource?settings.boss:settings.hero):transparent?settings.transparent:cutout?settings.cutout:source.HasProperty("_BumpMap")&&source.GetTexture("_BumpMap")?settings.normal:settings.lit;
   var m=new Material(template){name=source.name+" · approved diorama",enableInstancing=true};Texture texture=source.HasProperty("_MainTex")?source.GetTexture("_MainTex"):null;if(!texture&&source.HasProperty("_BaseMap"))texture=source.GetTexture("_BaseMap");if(!texture&&source.HasProperty("_BaseTexture"))texture=source.GetTexture("_BaseTexture");if(!texture&&source.HasProperty("_BASETEXTURE"))texture=source.GetTexture("_BASETEXTURE");m.SetTexture("_BaseMap",texture);m.SetColor("_BaseColor",source.HasProperty("_Color")?source.GetColor("_Color"):Color.white);
   if(source.HasProperty("_MainTex")){m.SetTextureScale("_BaseMap",source.GetTextureScale("_MainTex"));m.SetTextureOffset("_BaseMap",source.GetTextureOffset("_MainTex"));}
   if(!character&&m.HasProperty("_Metallic")){m.SetFloat("_Metallic",source.HasProperty("_Metallic")?source.GetFloat("_Metallic"):0);m.SetFloat("_Smoothness",.16f);}
   if(source.HasProperty("_BumpMap")&&m.HasProperty("_BumpMap")){var normal=source.GetTexture("_BumpMap");if(normal){m.SetTexture("_BumpMap",normal);m.EnableKeyword("_NORMALMAP");}}
   if(cutout){m.SetFloat("_Cutoff",source.HasProperty("_Cutoff")?source.GetFloat("_Cutoff"):.5f);m.SetOverrideTag("RenderType","TransparentCutout");}if(m.HasProperty("_Cull"))m.SetFloat("_Cull",cutout||shader.Contains("Vegetation")?0:2);
   if(source.HasProperty("_DeepColor")&&source.HasProperty("_ShallowColor")){var water=Color.Lerp(source.GetColor("_DeepColor"),source.GetColor("_ShallowColor"),.3f);water.a=.65f;m.SetColor("_BaseColor",water);m.SetFloat("_Cull",0);}
   if(character){m.SetFloat("_RimStrength",RimEnabled?.13f:0);m.SetFloat("_RimWidth",.3f);m.SetFloat("_OutlineWidth",OutlineEnabled?.35f:0);m.SetShaderPassEnabled("Outline",OutlineEnabled);m.SetFloat("_ReceiveShadowMappingAmount",.85f);m.SetColor("_IndirectLightMinColor",new Color(.04f,.05f,.065f));}
   if(transparent&&source.HasProperty("_Color")){animatedSources.Add(source);animatedTargets.Add(m);}converted.Add(source,m);owned.Add(m);return m;
  }
  public void ProtectAttack(Vector3 right,Vector3 left,Transform warning,bool active){if(occlusion){occlusion.protectAttack=active;occlusion.rightHand=right;occlusion.leftHand=left;occlusion.warningTarget=warning;}}
  public void Tick(Transform boss){if(!Active)return;if(occlusion)occlusion.additionalTarget=boss;for(int i=0;i<animatedSources.Count;i++)if(animatedSources[i])animatedTargets[i].SetColor("_BaseColor",animatedSources[i].color);int level=IslandFrameBudget.Current?IslandFrameBudget.Current.Policy.Level:0;bool low=LowQuality||level>=1;int next=(townDaylight?64:0)|(BloomEnabled&&!low&&!townDaylight?1:0)|(DepthOfFieldEnabled&&!low&&!townDaylight?2:0)|(VignetteEnabled&&!low&&!townDaylight?4:0)|(RimEnabled?8:0)|(OutlineEnabled?16:0)|((LowQuality||level>=2)&&!townDaylight?32:0);if(flags==next)return;flags=next;
   if(bloom)bloom.active=(flags&1)!=0;if(dof)dof.active=(flags&2)!=0;if(vignette)vignette.active=(flags&4)!=0;cameraData.renderPostProcessing=(flags&(7|64))!=0;RenderSettings.fog=(flags&32)==0;
   foreach(var m in converted.Values)if(m.HasProperty("_RimStrength")){m.SetFloat("_RimStrength",RimEnabled?.13f:0);m.SetFloat("_OutlineWidth",OutlineEnabled?.35f:0);m.SetShaderPassEnabled("Outline",OutlineEnabled);}
  }
  public void Dispose(){if(disposed)return;disposed=true;if(!settings)return;foreach(var p in originals)if(p.Key)p.Key.sharedMaterials=p.Value;originals.Clear();converted.Clear();animatedSources.Clear();animatedTargets.Clear();if(terrain){terrain.terrainData=oldTerrain;terrain.materialTemplate=oldTerrainMaterial;terrain.drawInstanced=oldInstanced;}if(occlusion){occlusion.protectSideView=oldProtect;occlusion.additionalTarget=oldOcclusionTarget;occlusion.protectAttack=false;occlusion.warningTarget=null;}if(camera){camera.allowHDR=oldHDR;camera.backgroundColor=oldCameraColor;}if(cameraData){cameraData.renderPostProcessing=oldPost;cameraData.volumeLayerMask=oldVolumeMask;}if(volume)Destroy(volume.gameObject);foreach(var o in owned)if(o)Destroy(o);owned.Clear();RenderSettings.ambientMode=oldAmbient;RenderSettings.ambientSkyColor=oldSky;RenderSettings.ambientEquatorColor=oldEquator;RenderSettings.ambientGroundColor=oldGround;RenderSettings.fog=oldFog;RenderSettings.fogMode=oldFogMode;RenderSettings.fogStartDistance=oldFogStart;RenderSettings.fogEndDistance=oldFogEnd;RenderSettings.fogColor=oldFogColor;RenderSettings.reflectionIntensity=oldReflection;}
  void OnDestroy(){Dispose();}
 }
}
