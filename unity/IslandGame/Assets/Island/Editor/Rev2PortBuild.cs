using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
namespace IslandGame.Editor {
 // Rev2 Android port test build (Development only). Queue() -> wait for compile/play -> BuildPlayer.
 // The APK carries local-only material (LocalOnlyAssetGate allows it for Development builds only) and stays on this PC and its devices.
 public static class Rev2PortBuild {
  static string Root=>Path.GetFullPath(Path.Combine(Application.dataPath,"../../../../../"));
  // Variant (kept in SessionState so it survives the reload between Queue and Build). Defaults = the 4b build.
  const string VariantKey="Island.Rev2PortBuild.Variant";
  static string[] Variant=>(SessionState.GetString(VariantKey,"")+"||||").Split('|');
  static string Pick(int i,string fallback){var v=Variant[i];return string.IsNullOrEmpty(v)?fallback:v;}
  static string Task=>Path.Combine(Root,Pick(0,"maintenance/rev2-android-port-20261119/build"));
  static string Apk=>Path.Combine(Root,"builds/"+Pick(1,"IslandGame-Rev2Port-20261119.apk"));
  // Kernel bundles: build-unity-training-kernel.cjs writes each bundle with a manifest (BuildMetadata/<name>.manifest.json, sha256 + bytes).
  // Preflight checks every bundle against its own manifest, so there is no hard-coded sha to go stale. The variant's kernel field is an
  // optional extra pin for TrainingCombatKernel (empty = manifest only).
  static string KernelPin=>Pick(2,"");
  static readonly string[] KernelBundles={"TrainingCombatKernel","ChapterCombatKernel"};
  static int VersionCode=>int.Parse(Pick(3,"2026111901"));
  static string VersionName=>Pick(4,"0.1.0-test.20261119.1");
  const string Pending="Island.Rev2PortBuild.Pending";
  const string AppId="com.mist2finer.islandgame.dev";
  const BuildOptions Options=BuildOptions.Development|BuildOptions.DetailedBuildReport;
  // Build scene order: Island first (it redirects a first launch to the tutorial), then the tutorial.
  // The MountZone01..10 scenes left with the 1-10 zone practice (2026-12-07 cleanup 4).
  static readonly string[] Expected={
   "Assets/Island/Scenes/Island.unity",
   "Assets/Island/Tutorial/TutorialSchool.unity",
  };
  [InitializeOnLoadMethod]static void Resume(){if(SessionState.GetBool(Pending,false)){EditorApplication.update-=AwaitReady;EditorApplication.update+=AwaitReady;}}
  public static string Queue(){if(EditorApplication.isPlaying||BuildPipeline.isBuildingPlayer)throw new InvalidOperationException("Stop play before building");SessionState.SetBool(Pending,true);Resume();return "Queued "+Apk+" code="+VersionCode;}
  // taskDir relative to the workspace root, apk file name under builds/, optional TrainingCombatKernel sha256 pin ("" = manifest only), version code, version name.
  public static string QueueVariant(string taskDir,string apkName,string kernelSha,int versionCode,string versionName){if(apkName.Contains("/")||apkName.Contains("\\")||!apkName.EndsWith(".apk"))throw new ArgumentException("apk name");SessionState.SetString(VariantKey,string.Join("|",taskDir,apkName,kernelSha,versionCode.ToString(),versionName));return Queue();}
  static void AwaitReady(){if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode||BuildPipeline.isBuildingPlayer)return;EditorApplication.update-=AwaitReady;SessionState.SetBool(Pending,false);Build();}
  static string Sha(string path){using var s=File.OpenRead(path);using var h=SHA256.Create();return string.Concat(h.ComputeHash(s).Select(b=>b.ToString("x2")));}
  static string Project(string rel)=>Path.Combine(Path.GetDirectoryName(Application.dataPath),rel);
  // Resources/<name>.js.txt must be the bundle build-unity-training-kernel.cjs wrote with BuildMetadata/<name>.manifest.json (sha256 and bytes).
  // Whether the bundle is stale against the TS sources is `node scripts/build-unity-training-kernel.cjs --check` (not run here).
  public static string CheckKernel(string name){
   string bundle=Project("Assets/Island/Resources/"+name+".js.txt"),manifestPath=Project("BuildMetadata/"+name+".manifest.json");
   if(!File.Exists(bundle))throw new Exception("Kernel bundle missing: "+bundle);
   if(!File.Exists(manifestPath))throw new Exception("Kernel manifest missing: "+manifestPath);
   var manifest=JsonConvert.DeserializeObject<Newtonsoft.Json.Linq.JObject>(File.ReadAllText(manifestPath));
   string sha=Sha(bundle),want=(string)manifest["sha256"];long bytes=new FileInfo(bundle).Length,wantBytes=(long?)manifest["bytes"]??-1;
   if(string.IsNullOrEmpty(want))throw new Exception(name+" manifest has no sha256");
   if(sha!=want||bytes!=wantBytes)throw new Exception(name+" bundle sha256 "+sha+" ("+bytes+" B) is not the manifest's "+want+" ("+wantBytes+" B)");
   return sha;
  }

  // Pre-build checks. Returns what was checked; throws on the first failure. Also callable alone (no build).
  public static string Preflight(){
   var scenes=EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path).ToArray();
   if(!scenes.SequenceEqual(Expected))throw new Exception("Expected Island + TutorialSchool, got: "+string.Join(",",scenes));
   if(PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android)!=AppId)throw new Exception("Unexpected application identifier");
   if((Options&BuildOptions.Development)==0)throw new Exception("Not a Development build");
   var kit=Battle3DAssets.LoadKit();if(!kit||kit.kit!="pink-iai")throw new Exception("Kit asset Resources/"+Battle3DAssets.KitResource+" missing or incomplete");
   var kernels=KernelBundles.ToDictionary(n=>n,CheckKernel);
   var kernel=kernels["TrainingCombatKernel"];var chapterKernel=kernels["ChapterCombatKernel"];
   if(!string.IsNullOrEmpty(KernelPin)&&kernel!=KernelPin)throw new Exception("TrainingCombatKernel sha256 "+kernel+" is not the pinned "+KernelPin);
   var pixelText=File.ReadAllText(Project("Assets/Island/Resources/PixelArtSettings.asset"));var pixel=Resources.Load<PixelArtSettings>("PixelArtSettings");
   if(!Regex.IsMatch(pixelText,@"^\s*enabled:\s*0\s*$",RegexOptions.Multiline)||!pixel||pixel.enabled)throw new Exception("PixelArtSettings.enabled is not 0");
   var gate=LocalOnlyAssetGate.Evaluate(scenes,true,PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Android).Split(';'),"preflight");if(gate.result!="PASS")throw new Exception("Gate: "+string.Join("; ",gate.reasons));
   return JsonConvert.SerializeObject(new{scenes=scenes.Length,appId=AppId,development=true,kit=kit.kit,kitClips=new[]{kit.idle,kit.run,kit.iai1,kit.iai2,kit.iai3,kit.iaiRecover,kit.skill}.Count(c=>c),kernelSha=kernel,chapterKernelSha=chapterKernel,pixelEnabled=pixel.enabled,gate=gate.result,gateLocalOnly=gate.localOnlyCount});
  }

  static void Build(){string version=PlayerSettings.bundleVersion;int code=PlayerSettings.Android.bundleVersionCode;
   string settings=Project("ProjectSettings/ProjectSettings.asset"),pipeline=Project("ProjectSettings/Packages/com.unity.pipeline/EditorPipelineConfig.json");
   string settingsBefore=Sha(settings),pipelineBefore=File.Exists(pipeline)?Sha(pipeline):null;
   try{Directory.CreateDirectory(Task);foreach(var f in new[]{"build-result.json","build-error.txt"})if(File.Exists(Path.Combine(Task,f)))File.Delete(Path.Combine(Task,f));
    if(File.Exists(Apk))throw new Exception("Output exists, not overwriting: "+Apk);
    var preflight=Preflight();
    PlayerSettings.bundleVersion=VersionName;PlayerSettings.Android.bundleVersionCode=VersionCode;
    var scenes=EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path).ToArray();
    LocalOnlyAssetGate.OutputPath=Path.Combine(Task,"local-only-assets.json");
    File.WriteAllText(Path.Combine(Task,"build-start.json"),JsonConvert.SerializeObject(new{utc=DateTime.UtcNow,scenes,version=PlayerSettings.bundleVersion,code=PlayerSettings.Android.bundleVersionCode,preflight,settingsBefore,pipelineBefore},Formatting.Indented));
    var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=scenes,locationPathName=Apk,target=BuildTarget.Android,options=Options});var s=report.summary;
    var packed=s.result==BuildResult.Succeeded?LocalOnlyAssetGate.RecordPacked(report,"final-report"):null;
    File.WriteAllText(Path.Combine(Task,"build-result.json"),JsonConvert.SerializeObject(new{result=s.result.ToString(),s.totalErrors,s.totalWarnings,seconds=s.totalTime.TotalSeconds,output=s.outputPath,apkBytes=File.Exists(s.outputPath)?new FileInfo(s.outputPath).Length:0,totalSize=(long)s.totalSize,
     localOnlyPackedBytes=packed?["localOnlyBytes"],localOnlyPackedObjects=packed?["localOnlyObjects"],packedBytesAll=packed?["packedBytesAll"],
     messages=report.steps.SelectMany(v=>v.messages).Where(m=>m.type==LogType.Warning||m.type==LogType.Error||m.type==LogType.Exception||m.type==LogType.Assert).Select(m=>new{type=m.type.ToString(),m.content})},Formatting.Indented));
   }catch(Exception ex){File.WriteAllText(Path.Combine(Task,"build-error.txt"),ex.ToString());Debug.LogException(ex);}
   finally{PlayerSettings.bundleVersion=version;PlayerSettings.Android.bundleVersionCode=code;AssetDatabase.SaveAssets();
    File.WriteAllText(Path.Combine(Task,"build-settings-hash.json"),JsonConvert.SerializeObject(new{settingsBefore,settingsAfter=Sha(settings),pipelineBefore,pipelineAfter=File.Exists(pipeline)?Sha(pipeline):null,restoredVersion=PlayerSettings.bundleVersion,restoredCode=PlayerSettings.Android.bundleVersionCode},Formatting.Indented));SessionState.EraseString(VariantKey);}
  }
 }
}
