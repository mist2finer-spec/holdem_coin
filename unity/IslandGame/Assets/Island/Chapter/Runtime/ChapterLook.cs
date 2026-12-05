using System.Collections.Generic;
using UnityEngine;

namespace IslandGame {
 // Chapter 1 field colour = tone B (APK 1009, user choice 2026-12-05): the diorama ground palettes and the source grass blades
 // swapped for their muted versions on the chapter tiles. The monsters' tone B materials sit on the Chapter1Look/MonsterLook
 // prefabs themselves. Until 2026-12-05 this was swapped in at Play by the local tone study (Chapter1Preview scene only).
 public static class ChapterLook {
  const string Folder="Chapter1Look/ToneB/";
  static SourceEnvironmentAssets grass;

  // Replaces the layers painted with GroundPalette0/1 by runtime copies using the muted Ground0/1. The copies are added to created
  // (the caller destroys them with its terrain data).
  public static void Mute(TerrainLayer[] layers,List<TerrainLayer> created){
   for(int id=0;id<2;id++){
    var source=Resources.Load<Texture2D>("GroundPalette"+id);var muted=Resources.Load<Texture2D>(Folder+"Ground"+id);
    if(!source||!muted)continue;
    for(int i=0;i<layers.Length;i++){
     if(!layers[i]||layers[i].diffuseTexture!=source)continue;
     var layer=Object.Instantiate(layers[i]);layer.name=layers[i].name+" · tone B";layer.diffuseTexture=muted;
     // ETC compresses the near-neutral earth paint; this small blue correction keeps the study's on-screen road saturation (75 %).
     if(id==1){var remap=layer.diffuseRemapMax;remap.z*=1.05f;layer.diffuseRemapMax=remap;}
     layers[i]=layer;created.Add(layer);
    }
   }
  }

  // The source grass assets drawing with the muted blade material (one shared runtime copy); the source itself when that is missing.
  public static SourceEnvironmentAssets Grass(SourceEnvironmentAssets source){
   if(!source)return source;
   if(!grass){
    var blades=Resources.Load<Material>(Folder+"FieldGrass");if(!blades)return source;
    grass=Object.Instantiate(source);grass.name=source.name+" · tone B";grass.grassMaterial=blades;grass.hideFlags=HideFlags.DontUnloadUnusedAsset;
   }
   return grass;
  }
  // An already built tile grass (A: the Nature Free map's) switched to the muted blades.
  public static void MuteGrass(SourceEnvironmentGrass target){
   if(target)target.Initialize(Grass(Resources.Load<SourceEnvironmentAssets>("SourceEnvironmentAssets")),null,target.view,target.hero);
  }
 }
}
