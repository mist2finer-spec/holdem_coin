#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
namespace IslandGame.Editor {
 // The old "Island/Create integration scene", "Build Windows", "Build Android" menus are gone (2026-12-07 cleanup): they overwrote
 // the build scene list with Island.unity alone. Android test builds go through Rev2PortBuild.
 public sealed class IslandTextures:AssetPostprocessor {
  void OnPreprocessTexture(){if(!assetPath.Contains("/Resources/WebAssets/"))return;var importer=(TextureImporter)assetImporter;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.maxTextureSize=4096;importer.alphaIsTransparency=true;importer.wrapMode=TextureWrapMode.Repeat;importer.mipmapEnabled=false;}
 }
}
#endif
