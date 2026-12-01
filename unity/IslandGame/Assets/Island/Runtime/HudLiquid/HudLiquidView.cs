using Newtonsoft.Json.Linq;

namespace IslandGame {
 // Read-only view of the kernel keys the HUD liquid motion needs: the hero's position, facing and dash / dodge start,
 // the simulation clock (elapsed) and the run speed (movementSpeed). The HUD liquid code reads the snapshot only through this view.
 public readonly struct HudLiquidView {
  public readonly bool Valid;
  public readonly float X,Y,Elapsed,Facing,RunSpeed;
  // True while the hero is in a dash ('rush') or a dodge; MotionStart tells one throw from the next.
  public readonly bool Throw;
  public readonly float MotionStart;

  HudLiquidView(float x,float y,float elapsed,float facing,float runSpeed,bool throwing,float motionStart){
   Valid=true;
   X=x;Y=y;
   Elapsed=elapsed;
   Facing=facing;
   RunSpeed=runSpeed;
   Throw=throwing;
   MotionStart=motionStart;
  }

  public static HudLiquidView Read(JObject state){
   if(!(state?["hero"] is JObject hero))return default;
   if(!IsNumber(hero["x"])||!IsNumber(state["elapsed"]))return default;
   var motion=hero["motion"] as JObject;
   string kind=motion!=null?(string)motion["kind"]:null;
   bool throwing=kind=="rush"||kind=="dodge";
   float speed=Number(state["movementSpeed"],HudLiquidTuning.FallbackRunSpeed);
   if(speed<=0)speed=HudLiquidTuning.FallbackRunSpeed;
   float facing=Number(hero["facing"],1);
   return new HudLiquidView(Number(hero["x"],0),Number(hero["y"],0),Number(state["elapsed"],0),facing,speed,throwing,
    throwing?Number(motion["start"],0):-1);
  }

  static bool IsNumber(JToken token)=>token!=null&&(token.Type==JTokenType.Float||token.Type==JTokenType.Integer);
  static float Number(JToken token,float fallback)=>IsNumber(token)?(float)token:fallback;
 }
}
