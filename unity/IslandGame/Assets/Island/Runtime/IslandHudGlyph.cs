using UnityEngine;
namespace IslandGame {
 // Small line symbols for the portrait HUD v5, drawn as geometry (device fonts do not draw symbol glyphs).
 // Line / V / Circle / DoubleTap: the gesture marks on the skill slots (A straight line, B V, C circle, D double tap; recognition is
 // not built yet). ChevronUp: the growth menu. Reticle: the skill aim mark (dashed ring + centre dot).
 [RequireComponent(typeof(CanvasRenderer))]
 public sealed class IslandHudGlyph:UnityEngine.UI.MaskableGraphic {
  public enum Kind{Line,V,Circle,DoubleTap,ChevronUp,Reticle}
  public Kind kind;public float thickness=.13f;
  protected override void OnPopulateMesh(UnityEngine.UI.VertexHelper vh){
   vh.Clear();var r=rectTransform.rect;float s=Mathf.Min(r.width,r.height);Vector2 c=r.center;float w=Mathf.Max(1,s*thickness);
   Vector2 P(float x,float y)=>c+new Vector2(x,y)*s;
   switch(kind){
    case Kind.Line:Segment(vh,P(-.3f,-.3f),P(.3f,.3f),w);break;
    case Kind.V:Segment(vh,P(-.3f,.25f),P(0,-.3f),w);Segment(vh,P(0,-.3f),P(.3f,.25f),w);Disk(vh,P(0,-.3f),w*.5f);break;
    case Kind.Circle:Ring(vh,c,s*.3f,w,24,0);break;
    case Kind.DoubleTap:Disk(vh,P(-.17f,0),s*.13f);Disk(vh,P(.17f,0),s*.13f);break;
    case Kind.ChevronUp:Segment(vh,P(-.3f,-.12f),P(0,.18f),w);Segment(vh,P(0,.18f),P(.3f,-.12f),w);Disk(vh,P(0,.18f),w*.5f);break;
    case Kind.Reticle:Ring(vh,c,s*.42f,Mathf.Max(1.5f,s*.05f),20,.45f);Disk(vh,c,s*.07f);break;
   }
  }
  void Segment(UnityEngine.UI.VertexHelper vh,Vector2 a,Vector2 b,float w){
   var d=(b-a).normalized;var n=new Vector2(-d.y,d.x)*w*.5f;int i=vh.currentVertCount;
   Vert(vh,a-n);Vert(vh,a+n);Vert(vh,b+n);Vert(vh,b-n);vh.AddTriangle(i,i+1,i+2);vh.AddTriangle(i,i+2,i+3);
  }
  // gap = fraction of each segment left empty (0 = solid ring).
  void Ring(UnityEngine.UI.VertexHelper vh,Vector2 c,float radius,float w,int segments,float gap){
   for(int k=0;k<segments;k++){float a0=k*Mathf.PI*2/segments,a1=(k+1-gap)*Mathf.PI*2/segments;int i=vh.currentVertCount;
    var u0=new Vector2(Mathf.Cos(a0),Mathf.Sin(a0));var u1=new Vector2(Mathf.Cos(a1),Mathf.Sin(a1));
    Vert(vh,c+u0*(radius-w*.5f));Vert(vh,c+u0*(radius+w*.5f));Vert(vh,c+u1*(radius+w*.5f));Vert(vh,c+u1*(radius-w*.5f));vh.AddTriangle(i,i+1,i+2);vh.AddTriangle(i,i+2,i+3);}
  }
  void Disk(UnityEngine.UI.VertexHelper vh,Vector2 c,float radius){
   int i=vh.currentVertCount;Vert(vh,c);const int n=16;for(int k=0;k<=n;k++){float a=k*Mathf.PI*2/n;Vert(vh,c+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*radius);}
   for(int k=0;k<n;k++)vh.AddTriangle(i,i+1+k,i+2+k);
  }
  void Vert(UnityEngine.UI.VertexHelper vh,Vector2 p){vh.AddVert(p,color,Vector4.zero);}
 }
}
