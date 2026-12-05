using UnityEngine;
namespace IslandGame {
 // On the battle view's tap-to-attack surface: touches on the HUD v5 controls that sit over the game view (flask belt, AUTO) pass
 // through to the v5 canvas instead of attacking.
 public sealed class IslandHudStageHole:MonoBehaviour,ICanvasRaycastFilter {
  public IslandHudV5 owner;
  public IslandApp app;
  ChapterTrialHud chapter;
  public bool IsRaycastLocationValid(Vector2 screen,Camera eventCamera){
   if(owner!=null&&owner.CoversGameViewControl(screen))return false;
   if(!app||!app.chapterHitboxReview||!app.localChapterPreview)return true;
   if(!chapter)chapter=app.GetComponent<ChapterTrialHud>();
   return !chapter||!chapter.CoversReviewControl(screen);
  }
 }
}
