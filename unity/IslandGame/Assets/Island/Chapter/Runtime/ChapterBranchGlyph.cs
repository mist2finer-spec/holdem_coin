using UnityEngine;
using UnityEngine.UI;

namespace IslandGame {
 // Fork branch symbols (1d default draft, Vesper tone; the user judges by eye): drawn as geometry like IslandHudGlyph.
 // Stone = three flat stones stacked (①), Leaf = a leaf with its vein (②), Stakes = three pointed stakes bound by a band (③).
 // The icon key -> kind table is this class's only (OOP rule 2); unknown keys draw a plain dot.
 [RequireComponent(typeof(CanvasRenderer))]
 public sealed class ChapterBranchGlyph:MaskableGraphic {
  public enum Kind{None,Stone,Leaf,Stakes}
  public Kind kind;public Color shade=new Color(0,0,0,.35f);
  public static Kind KindOf(string icon)=>icon=="stone"?Kind.Stone:icon=="leaf"?Kind.Leaf:icon=="stakes"?Kind.Stakes:Kind.None;
  // Tint per branch (Vesper dusk palette: slate stone, moss leaf, ember stakes = the rare road).
  public static Color TintOf(Kind k)=>k==Kind.Stone?new Color(.72f,.76f,.80f):k==Kind.Leaf?new Color(.60f,.80f,.48f):
   k==Kind.Stakes?new Color(.93f,.64f,.38f):new Color(.9f,.88f,.8f);
  public void Set(string icon){var k=KindOf(icon);if(k==kind)return;kind=k;color=TintOf(k);SetVerticesDirty();}

  protected override void OnPopulateMesh(VertexHelper vh){
   vh.Clear();var r=rectTransform.rect;float s=Mathf.Min(r.width,r.height);Vector2 c=r.center;
   Vector2 P(float x,float y)=>c+new Vector2(x,y)*s;
   switch(kind){
    case Kind.Stone:
     Ellipse(vh,P(0,-.23f),s*.40f,s*.12f,color);Ellipse(vh,P(-.02f,.02f),s*.29f,s*.10f,color);Ellipse(vh,P(.03f,.24f),s*.18f,s*.085f,color);
     Ellipse(vh,P(-.10f,-.20f),s*.14f,s*.03f,Lighter);Ellipse(vh,P(-.08f,.05f),s*.10f,s*.025f,Lighter);break;
    case Kind.Leaf:Leaf(vh,P(-.26f,-.30f),P(.30f,.33f),s*.23f);break;
    case Kind.Stakes:
     Stake(vh,P(-.24f,-.34f),s*.11f,s*.50f,-6);Stake(vh,P(0,-.36f),s*.12f,s*.66f,0);Stake(vh,P(.24f,-.34f),s*.11f,s*.46f,7);
     Quad(vh,P(-.36f,-.08f),P(.36f,-.04f),s*.07f,shade);break;
    default:Ellipse(vh,c,s*.15f,s*.15f,color);break;
   }
  }
  Color Lighter=>Color.Lerp(color,Color.white,.45f);
  void Ellipse(VertexHelper vh,Vector2 c,float rx,float ry,Color col){
   int i=vh.currentVertCount;vh.AddVert(c,col,Vector4.zero);const int n=20;
   for(int k=0;k<=n;k++){float a=k*Mathf.PI*2/n;vh.AddVert(c+new Vector2(Mathf.Cos(a)*rx,Mathf.Sin(a)*ry),col,Vector4.zero);}
   for(int k=0;k<n;k++)vh.AddTriangle(i,i+1+k,i+2+k);
  }
  // Leaf: a lens from base to tip (width sin(pi t)), a short stem past the base, the vein in the shade colour.
  void Leaf(VertexHelper vh,Vector2 a,Vector2 b,float width){
   var d=b-a;var n=new Vector2(-d.y,d.x).normalized;const int steps=14;int i0=vh.currentVertCount;
   for(int k=0;k<=steps;k++){float t=k/(float)steps;float w=width*Mathf.Sin(Mathf.PI*t)*(1-.25f*t);var p=a+d*t;
    vh.AddVert(p+n*w,color,Vector4.zero);vh.AddVert(p-n*w*.8f,color,Vector4.zero);}
   for(int k=0;k<steps;k++){int q=i0+k*2;vh.AddTriangle(q,q+1,q+3);vh.AddTriangle(q,q+3,q+2);}
   Quad(vh,a-d*.12f,a+d*.06f,width*.22f,color);Quad(vh,a+d*.05f,a+d*.88f,width*.12f,shade);
  }
  // Stake: a post of width w, height h, pointed top; tilt in degrees.
  void Stake(VertexHelper vh,Vector2 bottom,float w,float h,float tilt){
   var up=(Vector2)(Quaternion.Euler(0,0,-tilt)*Vector2.up);var side=new Vector2(up.y,-up.x)*w*.5f;var top=bottom+up*h*.8f;var tip=bottom+up*h;
   int i=vh.currentVertCount;vh.AddVert(bottom-side,color,Vector4.zero);vh.AddVert(bottom+side,color,Vector4.zero);vh.AddVert(top+side,color,Vector4.zero);
   vh.AddVert(top-side,color,Vector4.zero);vh.AddVert(tip,color,Vector4.zero);
   vh.AddTriangle(i,i+3,i+2);vh.AddTriangle(i,i+2,i+1);vh.AddTriangle(i+3,i+4,i+2);
   Quad(vh,bottom+side*.2f,top+side*.2f,w*.25f,Color.Lerp(color,Color.white,.3f));
  }
  void Quad(VertexHelper vh,Vector2 a,Vector2 b,float w,Color col){
   var d=(b-a).normalized;var n=new Vector2(-d.y,d.x)*w*.5f;int i=vh.currentVertCount;
   vh.AddVert(a-n,col,Vector4.zero);vh.AddVert(a+n,col,Vector4.zero);vh.AddVert(b+n,col,Vector4.zero);vh.AddVert(b-n,col,Vector4.zero);
   vh.AddTriangle(i,i+1,i+2);vh.AddTriangle(i,i+2,i+3);
  }
 }
}
