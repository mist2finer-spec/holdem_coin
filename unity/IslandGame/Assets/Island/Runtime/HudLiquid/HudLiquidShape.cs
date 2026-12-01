using UnityEngine;

namespace IslandGame {
 public enum HudVesselShape { Circle, Chamber }

 // What the shader does with a graphic: 1 = liquid body, 2 = surface band, 3 = glass highlight (0 in the shader = unchanged).
 public enum HudLiquidLayer { Body=1, Surface=2, Glass=3 }

 // Per-vertex weights for the waterline motion, in the vessel's square (0..1 both ways, y up).
 // Vertices on the floor or the top edge of the square never move (the bottom of the liquid, or a full vessel).
 public static class HudLiquidShape {
  // GlassOrbHUD art: the orb's inner radius on its 1024 canvas (OrbFillGraphic.Radius).
  public const float OrbRadius=476f/1024f;
  const float Edge=1e-4f;

  // Position across the waterline, -1 (left wall) .. +1 (right wall).
  public static float Span(float x,float y,HudVesselShape shape){
   if(shape==HudVesselShape.Chamber)return Mathf.Clamp(x*2-1,-1,1);
   float half=Chord(y);
   return half>Edge?Mathf.Clamp((x-.5f)/half,-1,1):0;
  }

  // How much a vertex follows the waterline motion: 0 on the floor / top edge and at the orb wall, 1 in the middle.
  public static float Weight(float x,float y,HudVesselShape shape){
   if(y<=Edge||y>=1-Edge)return 0;
   if(shape==HudVesselShape.Chamber)return 1;
   float half=Chord(y);
   if(half<=Edge)return 0;
   float s=(x-.5f)/half;
   if(s<=-1||s>=1)return 0;
   float s2=s*s;
   return 1-s2*s2;
  }

  // True when the vertex samples the art at its own height (liquid body, flask surface): the texture stays put while
  // the waterline moves, so its v coordinate moves with the vertex. Orb surface bands carry their own v and move as a whole.
  public static bool TextureFollows(float v,float y)=>Mathf.Abs(v-y)<1e-3f;

  static float Chord(float y){
   float d=y-.5f;
   return Mathf.Sqrt(Mathf.Max(0,OrbRadius*OrbRadius-d*d));
  }
 }
}
