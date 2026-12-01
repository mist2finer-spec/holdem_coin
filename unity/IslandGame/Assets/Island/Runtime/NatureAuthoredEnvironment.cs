using System;
using System.Collections.Generic;
using UnityEngine;
using Newtonsoft.Json.Linq;
namespace IslandGame {
 // Authored placements only: no generated stages, floors, cliffs or substitute vegetation.
 public sealed class NatureAuthoredEnvironment:MonoBehaviour {
  public event Action<Transform> VisualChunkCreated,VisualChunkRemoving;
  sealed class Chunk {public string path;public Vector3 center;public GameObject instance;public ResourceRequest pending;public GameObject asset;}
  readonly List<Chunk> chunks=new List<Chunk>();GameObject mapAsset;float nextTick;Terrain terrain;SourceEnvironmentGrass sourceGrass;
  public Terrain Ground=>terrain;public SourceEnvironmentGrass Grass=>sourceGrass;
  public void Initialize(){
   mapAsset=Resources.Load<GameObject>("NatureAuthoredMap");if(!mapAsset)throw new InvalidOperationException("Nature Free map has not been prepared.");
   var map=Instantiate(mapAsset,transform,false);terrain=map.GetComponentInChildren<Terrain>();SourceEnvironmentProps.Apply(map.transform);var source=Resources.Load<SourceEnvironmentAssets>("SourceEnvironmentAssets");if(source&&source.bossGrass){sourceGrass=gameObject.AddComponent<SourceEnvironmentGrass>();sourceGrass.Initialize(source,source.bossGrass,null,null);if(terrain)terrain.detailObjectDistance=0;}
   foreach(Transform child in map.transform)if(child.name.Contains("Tree")&&child.GetComponentInChildren<Renderer>()&&!child.GetComponent<BattleOccluder>())child.gameObject.AddComponent<BattleOccluder>();
   var data=Resources.Load<TextAsset>("NatureAuthoredLayout");if(data)foreach(var row in JArray.Parse(data.text))chunks.Add(new Chunk{path=(string)row["path"],center=new Vector3((float)row["x"],0,(float)row["z"])});
  }
  // Chunk layout (U3 visible boundary, ChapterBoundaryProps): every chunk centre, and the centre of a live chunk instance (null otherwise).
  public void ChunkCenters(List<Vector3> into){foreach(var c in chunks)into.Add(c.center);}
  public Vector3? ChunkCenterOf(Transform instance){foreach(var c in chunks)if(c.instance&&c.instance.transform==instance)return c.center;return null;}
  public bool IsReadyNear(Vector3 hero){if(!terrain)return false;foreach(var c in chunks)if(Vector2.Distance(new Vector2(hero.x,hero.z),new Vector2(c.center.x,c.center.z))<38&&!c.instance)return false;return true;}
  public void Tick(Vector3 hero,Camera camera){
   if(sourceGrass){sourceGrass.view=camera;if(!sourceGrass.hero){var battle=UnityEngine.Object.FindFirstObjectByType<Battle3DView>();if(battle)sourceGrass.hero=battle.HeroTarget;}}var budget=IslandFrameBudget.Current;bool changed=false;
   foreach(var c in chunks)if(c.pending!=null&&c.pending.isDone&&(!budget||budget.AllowOptionalWork(.7))){c.asset=c.pending.asset as GameObject;c.pending=null;if(c.asset){c.instance=Instantiate(c.asset,transform,false);foreach(var t in c.instance.GetComponentsInChildren<Transform>())t.gameObject.layer=30;SourceEnvironmentProps.Apply(c.instance.transform);foreach(Transform tree in c.instance.transform)if(tree.GetComponentInChildren<Renderer>()&&!tree.GetComponent<BattleOccluder>())tree.gameObject.AddComponent<BattleOccluder>();VisualChunkCreated?.Invoke(c.instance.transform);changed=true;}break;}
   if(changed&&budget)budget.BindScenery(transform);
   if(Time.unscaledTime<nextTick)return;nextTick=Time.unscaledTime+.12f;
   if(terrain&&budget){terrain.heightmapPixelError=12+budget.Policy.Level*5;terrain.detailObjectDistance=sourceGrass?0:18-budget.Policy.Level*4;}
   int requests=0;foreach(var c in chunks){float distance=Vector2.Distance(new Vector2(hero.x,hero.z),new Vector2(c.center.x,c.center.z));
    if(distance<38&&!c.instance&&c.pending==null&&requests++<2)c.pending=Resources.LoadAsync<GameObject>(c.path);
    else if(distance>52&&c.instance){VisualChunkRemoving?.Invoke(c.instance.transform);Destroy(c.instance);c.instance=null;c.asset=null;}
   }
  }
 }
}
