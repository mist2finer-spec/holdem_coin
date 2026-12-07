using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace IslandGame {
 // Colour stage 2 in Willowford: proposal B (stage rule + ink) and C (common light) as Town Paint globals, and C's neutral camera
 // grade. Note: the Diorama renderers have no post-process data, so the town Volume grade is not drawn today (2026-12-05); C still
 // zeroes it so PG and the monsters stay ungraded if post processing is switched on later.
 internal sealed class WillowfordStageLook {
  static readonly int Rule = Shader.PropertyToID("_IslandStageRule");
  static readonly int PropMute = Shader.PropertyToID("_IslandStagePropMute");
  static readonly int Ink = Shader.PropertyToID("_IslandStageInk");
  static readonly int InkColor = Shader.PropertyToID("_IslandStageInkColor");
  static readonly int LightOn = Shader.PropertyToID("_IslandStageLightOn");
  static readonly int StageLight = Shader.PropertyToID("_IslandStageLight");
  static readonly int StageGrade = Shader.PropertyToID("_IslandStageGrade");

  readonly ChapterLookSettings settings;
  readonly ColorAdjustments grade;
  readonly WhiteBalance white;
  readonly float contrast, saturation, exposure, temperature, tint;

  public WillowfordStageLook(ChapterLookSettings settings, ColorAdjustments grade, WhiteBalance white) {
   this.settings = settings;
   this.grade = grade;
   this.white = white;
   contrast = grade.contrast.value;
   saturation = grade.saturation.value;
   exposure = grade.postExposure.value;
   temperature = white.temperature.value;
   tint = white.tint.value;
  }

  public bool CommonLight => settings && settings.commonLight;

  // daylight false (town left / destroyed) clears every global so other scenes draw as before.
  public void Apply(bool daylight) {
   bool b = daylight && settings && settings.stageRule;
   bool ink = daylight && settings && settings.stageInk;
   bool c = daylight && CommonLight;
   Shader.SetGlobalFloat(Rule, b ? 1 : 0);
   Shader.SetGlobalFloat(PropMute, settings ? settings.propMute : 0);
   Shader.SetGlobalFloat(Ink, ink ? settings.inkWidth : 0);
   if (settings) Shader.SetGlobalColor(InkColor, settings.inkColor);
   Shader.SetGlobalFloat(LightOn, c ? 1 : 0);
   if (settings) {
    Shader.SetGlobalColor(StageLight, settings.keyColor);
    Shader.SetGlobalVector(StageGrade, settings.stageGrade);
   }
   grade.contrast.value = c ? 0 : contrast;
   grade.saturation.value = c ? 0 : saturation;
   grade.postExposure.value = c ? 0 : exposure;
   white.temperature.value = c ? 0 : temperature;
   white.tint.value = c ? 0 : tint;
  }
 }
}
