using System.Collections.Generic;
using UnityEngine;

namespace IslandGame {
 // Development lines over a chapter tile (TECH_PLAN 7-3, 1c): region corridors (centre line, both edges, clearings), pack centres
 // (activation ring), the fork point, region joins and the tile exit, with marker labels; plan 2: walk-margin edges and obstacles. Built once from the tile map, drawn on the
 // battle layer over the scenery (no depth test). Off by default; ChapterTrialHud.SetDebugLines toggles it (no screen button since 2026-12-07). Display only.
 public sealed class ChapterDebugLines {
  public const int Layer=30;
  // Lift above the drawn ground (m) and the ground sampling step along a line (m).
  public const float Lift=.12f,SampleStep=1f,Width=.06f;
  // Pack activation radius (m). Not in the tile map; the design value of every A pack (packs.json activation_m 2.5).
  public const float PackActivation=2.5f;
  static readonly Color Centre=new Color(1,1,1,.9f),Edge=new Color(.35f,1,.45f,.9f),Clearing=new Color(.35f,1,.75f,.7f);
  static readonly Color Pack=new Color(1,.3f,.9f,.9f),Fork=new Color(1,.9f,.15f,1),Join=new Color(1,.6f,.15f,1);
  static readonly Color Exit=new Color(1,.25f,.2f,1),Label=new Color(1,1,.85f,1);
  // Map collision plan 2: walk-margin edge (hw + margin), chapter prop / source trunk obstacle circles, the no-margin cut, fence gates.
  static readonly Color Margin=new Color(.3f,.7f,1,.9f),Prop=new Color(1,.15f,.15f,1),Trunk=new Color(1,.55f,.1f,.8f);
  static readonly Color Cut=new Color(1,.9f,.15f,.45f),GateSpan=new Color(1,1,.3f,1);
  readonly GameObject root;readonly Material material;readonly ChapterMapView map;readonly List<Transform> labels=new List<Transform>();
  public bool Visible{get=>root&&root.activeSelf;set{if(root&&root.activeSelf!=value)root.SetActive(value);}}
  public int LineCount{get;private set;}
  public ChapterDebugLines(Transform parent,ChapterMapView map,IEnumerable<string> packIds){
   this.map=map;root=new GameObject("Chapter debug lines · "+map.Tile);root.layer=Layer;
   root.transform.SetParent(parent,false);root.SetActive(false);
   var shader=Shader.Find("Hidden/Internal-Colored")??Shader.Find("Sprites/Default");
   material=new Material(shader){name="Chapter debug line",hideFlags=HideFlags.DontSave};
   if(shader&&shader.name=="Hidden/Internal-Colored"){
    material.SetInt("_ZTest",(int)UnityEngine.Rendering.CompareFunction.Always);material.SetInt("_ZWrite",0);material.SetInt("_Cull",0);
    material.SetInt("_SrcBlend",(int)UnityEngine.Rendering.BlendMode.SrcAlpha);
    material.SetInt("_DstBlend",(int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
   }
   material.renderQueue=4000;
   foreach(var c in map.Corridors)AddCorridor(c);
   var packs=new HashSet<string>(packIds??new string[0]);
   foreach(var m in map.Markers){if(packs.Contains(m.id))Ring("pack "+m.id,m.position,PackActivation,Pack);AddLabel(m.id,m.position);}
   foreach(var g in map.Gates)Ring(g.kind+" "+g.marker,g.position,g.radius,g.kind=="fork"?Fork:g.kind=="region"?Join:Exit);
   AddWalkLimits();
  }
  // The kernel's obstacles and each corridor's margin edge. The edge is drawn only where the corridor's own margin applies (outside
  // the cuts and its axis clip); where two bands meet the walkable set is their union, and a margin owned by a closed branch is not
  // walkable (RegionWalk), which these static lines do not show.
  void AddWalkLimits(){
   foreach(var o in map.Obstacles)Ring(o.height>=0?"prop obstacle":"trunk obstacle",o.position,o.radius,o.height>=0?Prop:Trunk);
   foreach(var k in map.MarginCuts)Ring("no-margin cut",k.position,k.radius,Cut);
   foreach(var c in map.Corridors){
    if(c.margin<=0)continue;float r=c.halfWidth+c.margin;
    for(int i=1;i<c.points.Length;i++){
     Vector3 a=c.points[i-1],b=c.points[i];var d=new Vector3(b.x-a.x,0,b.z-a.z);float len=d.magnitude;if(len<1e-4f)continue;
     d/=len;var n=new Vector3(-d.z,0,d.x)*r;int steps=Mathf.Max(1,Mathf.CeilToInt(len/SampleStep));
     MarginRun(c,c.region+" margin L",steps,s=>Vector3.Lerp(a,b,(float)s/steps)+n);MarginRun(c,c.region+" margin R",steps,s=>Vector3.Lerp(a,b,(float)s/steps)-n);
    }
    for(int i=0;i<c.clearings.Length;i++){var centre=c.clearings[i];float cr=c.clearingHalfWidths[i]+c.margin;int steps=Mathf.Clamp(Mathf.CeilToInt(cr*2*Mathf.PI/.4f),16,96);
     MarginRun(c,c.region+" clearing margin",steps,s=>centre+new Vector3(Mathf.Cos(s*Mathf.PI*2/steps),0,Mathf.Sin(s*Mathf.PI*2/steps))*cr);}
   }
   if(map.Edits!=null)foreach(var g in map.Edits.Gates)Line("gate "+g.region,new List<Vector3>{OnGround(g.a)+Vector3.up*.3f,OnGround(g.b)+Vector3.up*.3f},GateSpan);
  }
  // Samples 0..steps of a curve; consecutive points where the margin applies become one line.
  void MarginRun(ChapterMapView.Corridor c,string name,int steps,System.Func<int,Vector3> at){
   var run=new List<Vector3>();
   for(int s=0;s<=steps;s++){var p=at(s);if(MarginApplies(c,p))run.Add(OnGround(p));else{Line(name,run,Margin);run=new List<Vector3>();}}
   Line(name,run,Margin);
  }
  bool MarginApplies(ChapterMapView.Corridor c,Vector3 p){
   if(p.x<c.minX||p.z<c.minZ)return false;
   foreach(var k in map.MarginCuts){float dx=p.x-k.position.x,dz=p.z-k.position.z;if(dx*dx+dz*dz<=k.radius*k.radius)return false;}
   return true;
  }
  void AddCorridor(ChapterMapView.Corridor c){
   if(c.points.Length<2)return;var centre=new List<Vector3>();var left=new List<Vector3>();var right=new List<Vector3>();
   for(int i=1;i<c.points.Length;i++){
    Vector3 a=c.points[i-1],b=c.points[i];var d=new Vector3(b.x-a.x,0,b.z-a.z);float len=d.magnitude;if(len<1e-4f)continue;
    d/=len;var n=new Vector3(-d.z,0,d.x)*c.halfWidth;
    int steps=Mathf.Max(1,Mathf.CeilToInt(len/SampleStep));
    for(int s=i==1?0:1;s<=steps;s++){var p=Vector3.Lerp(a,b,(float)s/steps);centre.Add(OnGround(p));left.Add(OnGround(p+n));right.Add(OnGround(p-n));}
   }
   Line(c.region+" centre",centre,Centre);Line(c.region+" edge L",left,Edge);Line(c.region+" edge R",right,Edge);
   for(int i=0;i<c.clearings.Length;i++)Ring(c.region+" clearing",c.clearings[i],c.clearingHalfWidths[i],Clearing);
  }
  Vector3 OnGround(Vector3 p)=>new Vector3(p.x,map.Ground(p.x,p.z)+Lift,p.z);
  void Ring(string name,Vector3 centre,float radius,Color color){
   var pts=new List<Vector3>();int n=Mathf.Clamp(Mathf.CeilToInt(radius*2*Mathf.PI/.4f),16,64);
   for(int i=0;i<=n;i++){float a=i*Mathf.PI*2/n;pts.Add(OnGround(centre+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*radius));}
   Line(name,pts,color);
  }
  void Line(string name,List<Vector3> pts,Color color){
   if(pts.Count<2)return;var go=new GameObject(name);go.layer=Layer;go.transform.SetParent(root.transform,false);
   var lr=go.AddComponent<LineRenderer>();lr.sharedMaterial=material;lr.useWorldSpace=true;lr.positionCount=pts.Count;lr.SetPositions(pts.ToArray());
   lr.startWidth=lr.endWidth=Width;lr.startColor=lr.endColor=color;lr.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;lr.receiveShadows=false;
   lr.numCapVertices=0;lr.alignment=LineAlignment.View;LineCount++;
  }
  void AddLabel(string text,Vector3 at){
   var go=new GameObject("label "+text);go.layer=Layer;go.transform.SetParent(root.transform,false);go.transform.position=OnGround(at)+Vector3.up*.6f;
   var t=go.AddComponent<TextMesh>();t.text=text;t.fontSize=48;t.characterSize=.05f;t.anchor=TextAnchor.LowerCenter;t.color=Label;
   var font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
   if(font){
    t.font=font;var r=go.GetComponent<MeshRenderer>();r.sharedMaterial=font.material;
    r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
   }
   labels.Add(go.transform);
  }
  // Labels face the fixed tile camera (set once when the camera rotation is known).
  public void FaceCamera(Quaternion cameraRotation){foreach(var t in labels)if(t)t.rotation=cameraRotation;}
  public void Dispose(){if(root)Object.Destroy(root);if(material)Object.Destroy(material);}
 }
}
