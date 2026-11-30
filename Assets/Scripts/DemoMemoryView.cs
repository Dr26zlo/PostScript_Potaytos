using System.Linq;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class DemoMemoryView : MonoBehaviour
{
 private sealed class Piece { public Rect rect;public Vector2 home;public int row,col,group;public string text;public Texture2D paper;public Sprite sprite;public bool ownsArtwork;public float angle;public bool discovered; }
 private sealed class Junk { public Rect rect;public Sprite sprite;public string text; }
 private sealed class State {public List<Piece> pieces=new List<Piece>();public List<Junk> junk=new List<Junk>();public bool complete;public Vector2 pan;}
 private sealed class Visual {public RectTransform rect;public Image image,shadow;public bool junk;public int index;public float lift;}
 private readonly Dictionary<string,State> states=new Dictionary<string,State>();
 private readonly Dictionary<Texture2D,List<Vector2>> contours=new Dictionary<Texture2D,List<Vector2>>();
 private readonly List<Visual> visuals=new List<Visual>();
 private DemoPuzzle puzzle;private State state;private Action closed;private AudioSource audioSource;
 private GameObject ui;private RectTransform container,maskRoot;private Text status,progress;
 private Material fieldMaterial;
 private RectTransform worldRoot;private Image animatedRim;private Sprite[] rimFrames;private Vector2 displayedPan,panPointer,panStart;private bool panning;
 private Vector2 WorldSize=>puzzle!=null&&puzzle.layout=="chains"?new Vector2(1800,1120):new Vector2(1680,1040);
 private int drag=-1;private bool junkDrag;private Vector2 offset;private Sprite ovalMask;
 private Rect Surface=>puzzle!=null&&puzzle.mode=="memory"?new Rect(120,90,1040,540):new Rect(80,70,1120,580);
 public bool IsOpen=>puzzle!=null;
 private void Awake(){audioSource=gameObject.AddComponent<AudioSource>();audioSource.playOnAwake=false;}
 public void Open(DemoPuzzle value,Action onClose)
 {
  puzzle=value;closed=onClose;
  if(!states.TryGetValue(value.id,out state))
  {
   state=new State();states[value.id]=state;var rng=new System.Random(StableHash(value.id));
   var occupied=new List<Rect>();
   if(value.mode=="table")MakeLetterPieces(rng,occupied);
   else
   {
    state.pan=(Surface.size-WorldSize)*.5f;
    for(int row=0;row<value.rows.Length;row++)for(int col=0;col<value.rows[row].parts.Length;col++)
    {
     var paper=MakePaper(row,col);var size=new Vector2(174,78);
     Vector2 home=WorldSize*.5f+new Vector2((col-1)*(174f*224f/240f),(row-1)*(value.layout=="chains"?160:145));
     var piece=new Piece{row=row,col=col,group=state.pieces.Count,text=value.rows[row].parts[col],ownsArtwork=true,paper=paper,
      sprite=Sprite.Create(paper,new Rect(0,0,paper.width,paper.height),new Vector2(.5f,.5f)),home=home};
     piece.rect=ScatterMemory(rng,size,occupied);piece.angle=value.layout=="chains"&&state.pieces.Count%3!=0?90*(1+state.pieces.Count%3):0;
     state.pieces.Add(piece);
    }
    string[] names={"postage-stamp","button","key","ribbon","frame","lit-window","button","ribbon","postage-stamp","key","frame","ribbon","button","postage-stamp","key","lit-window","ribbon","frame","button","postage-stamp"};
    for(int i=0;i<names.Length;i++)
    {
     var sprite=Resources.Load<Sprite>("Demo/Memory/"+names[i]);if(sprite==null)continue;
     float aspect=sprite.rect.width/sprite.rect.height;var size=aspect>1?new Vector2(130,130/aspect):new Vector2(104*aspect,104);
     state.junk.Add(new Junk{sprite=sprite,rect=ScatterMemory(rng,size,occupied)});
    }
    foreach(string words in value.layout=="chains"?new[]{"Обычные чернила","Дело закрыто","Имя стёрто","У старого бара","Пустая графа"}:new[]{"Вышел на площади","Пахло дымом","Сухая пыль","Пассажир не выходил","На перроне","Закрытая лавка"})
    {
     var paper=MakePaper(7,state.junk.Count,true);var sprite=Sprite.Create(paper,new Rect(0,0,paper.width,paper.height),new Vector2(.5f,.5f));
     state.junk.Add(new Junk{sprite=sprite,text=words,rect=ScatterMemory(rng,new Vector2(174,78),occupied)});
    }
    if(DemoDirector.Instance.Flags.Contains(value.id+"_complete"))
    {foreach(var part in state.pieces){part.rect.position=part.home;part.angle=0;part.group=part.row;}state.complete=true;}
   }
  }
  BuildView();
 }
 private static int StableHash(string value){unchecked{int hash=17;foreach(char c in value)hash=hash*31+c;return hash;}}
 private void MakeLetterPieces(System.Random rng,List<Rect> occupied)
 {
  float scale=Mathf.Min(500f/puzzle.sheetHeight,800f/puzzle.sheetWidth);
  Vector2 origin=new Vector2(640-puzzle.sheetWidth*scale*.5f,360-puzzle.sheetHeight*scale*.5f);
  for(int i=0;i<puzzle.pieces.Length;i++)
  {
   var data=puzzle.pieces[i];var paper=Resources.Load<Texture2D>(data.asset);
   var sprite=Resources.Load<Sprite>(data.asset);
   var part=new Piece{row=i/2,col=i%2,group=i,paper=paper,sprite=sprite,home=origin+new Vector2(data.assembled[0],data.assembled[1])*scale};
   part.rect=Scatter(rng,paper,new Vector2(data.size[0],data.size[1])*scale,occupied);
   if(DemoDirector.Instance.Flags.Contains(puzzle.id+"_complete")){part.rect.position=part.home;part.group=0;state.complete=true;}
   state.pieces.Add(part);
  }
 }
 private Rect ScatterMemory(System.Random rng,Vector2 size,List<Rect> occupied)
 {
  Rect best=new Rect(0,0,size.x,size.y);float scoreBest=float.NegativeInfinity;
  for(int attempt=0;attempt<100;attempt++)
  {
   var candidate=new Rect(100+rng.Next((int)(WorldSize.x-size.x-200)),100+rng.Next((int)(WorldSize.y-size.y-200)),size.x,size.y);
   float distance=10000;foreach(var other in occupied)distance=Mathf.Min(distance,Vector2.Distance(candidate.center,other.center));
   if(distance>scoreBest){scoreBest=distance;best=candidate;}
  }
  occupied.Add(best);return best;
 }
 private Rect Scatter(System.Random rng,Texture2D texture,Vector2 size,List<Rect> occupied)
 {
  Rect best=new Rect(440,280,size.x,size.y);float bestScore=float.NegativeInfinity;
  for(int attempt=0;attempt<120;attempt++)
  {
   Rect candidate=new Rect(160+rng.Next(850),120+rng.Next(410),size.x,size.y);
   if(!Inside(candidate,texture,Vector2.zero))continue;
   float nearest=1000,overlap=0;
   foreach(Rect other in occupied)
   {
    nearest=Mathf.Min(nearest,Vector2.Distance(candidate.center,other.center));
    Rect expanded=new Rect(other.x-12,other.y-12,other.width+24,other.height+24);
    float x=Mathf.Max(0,Mathf.Min(candidate.xMax,expanded.xMax)-Mathf.Max(candidate.xMin,expanded.xMin));
    float y=Mathf.Max(0,Mathf.Min(candidate.yMax,expanded.yMax)-Mathf.Max(candidate.yMin,expanded.yMin));
    overlap+=x*y;
   }
   float score=nearest-overlap*.2f;
   if(score>bestScore){best=candidate;bestScore=score;}
  }
  occupied.Add(best);
  return best;
 }
 private Texture2D MakePaper(int row,int col,bool decoy=false)
 {
  const int w=240,h=100;var tex=new Texture2D(w,h,TextureFormat.RGBA32,false);tex.filterMode=FilterMode.Bilinear;tex.wrapMode=TextureWrapMode.Clamp;
  var material=Resources.Load<Texture2D>("Demo/Memory/torn-material");
  int part=decoy?0:col,count=decoy?1:puzzle.rows[row].parts.Length,sampleCol=decoy?col%3:col;
  var colors=new Color[w*h];
  for(int y=0;y<h;y++)for(int x=0;x<w;x++)
  {
   int gx=sampleCol*224+x;
   float top=3+Ragged(gx,row+11)*.75f,bottom=h-4-Ragged(gx,row+37)*.75f;
   float left=part==0?3+Ragged(y,row+61)*.6f:Profile(y,row,part);
   float right=part==count-1?w-4-Ragged(y,row+83)*.6f:224+Profile(y,row,part+1);
   bool solid=x>=left&&x<right&&y>top&&y<bottom;
   var paper=material!=null?material.GetPixelBilinear(.07f+.86f*(gx/(3f*224f+16)),.18f+.64f*y/h):new Color(.87f,.81f,.69f);
   if(paper.a<.5f)paper=new Color(.87f,.81f,.69f);
   paper.a=solid?1:0;colors[y*w+x]=paper;
  }
  tex.SetPixels(colors);tex.Apply(false,false);return tex;
 }
 private static float Ragged(int along,int seed)=>3+2*Mathf.Sin(along*.23f+seed)+1.6f*Mathf.Sin(along*.61f+seed*3)+((along*17+seed*31)%7)*.35f;
 private static int Profile(int y,int row,int boundary)=>(int)(8+5*Mathf.Sin(y*(.12f+boundary*.025f)+row*2+boundary)+2*Mathf.Sin(y*.47f+boundary));
 private static RectTransform RectObject(string name,Transform parent,Rect area)
 {
  var obj=new GameObject(name,typeof(RectTransform));var rect=(RectTransform)obj.transform;rect.SetParent(parent,false);
  rect.anchorMin=rect.anchorMax=new Vector2(0,1);rect.pivot=new Vector2(0,1);rect.anchoredPosition=new Vector2(area.x,-area.y);rect.sizeDelta=area.size;return rect;
 }
 private Image Picture(string name,Transform parent,Rect area,Sprite sprite,Color color,bool raycast=false)
 {
  var rect=RectObject(name,parent,area);var image=rect.gameObject.AddComponent<Image>();image.sprite=sprite;image.color=color;image.raycastTarget=raycast;return image;
 }
 private Text Label(string name,Transform parent,Rect area,string text,int size,Color color)
 {
  var rect=RectObject(name,parent,area);var label=rect.gameObject.AddComponent<Text>();label.font=RoomReadableUi.Font;label.fontSize=size;label.color=color;label.text=text;label.alignment=TextAnchor.MiddleCenter;label.horizontalOverflow=HorizontalWrapMode.Wrap;label.raycastTarget=false;return label;
 }
 private void BuildView()
 {
  if(ui!=null)Destroy(ui);if(fieldMaterial!=null)Destroy(fieldMaterial);fieldMaterial=null;visuals.Clear();
  ui=new GameObject("Память — маска и предметы",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
  var canvas=ui.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=2000;
  var scaler=ui.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1280,720);scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
  var bg=Picture("Затемнение",ui.transform,new Rect(0,0,1280,720),null,new Color(0,0,0,puzzle.mode=="memory"?.97f:.82f),true);
  bg.rectTransform.anchorMin=Vector2.zero;bg.rectTransform.anchorMax=Vector2.one;bg.rectTransform.offsetMin=bg.rectTransform.offsetMax=Vector2.zero;
  container=RectObject("Область",ui.transform,new Rect(0,0,1280,720));container.anchorMin=container.anchorMax=new Vector2(.5f,.5f);container.pivot=new Vector2(.5f,.5f);container.anchoredPosition=Vector2.zero;
  var oval=Resources.Load<Sprite>("Demo/Memory/white-oval");
  if(puzzle.mode=="table")
  {
   var table=Picture("Стол для сборки",ui.transform,new Rect(0,0,1280,720),Resources.Load<Sprite>("Demo/UI/puzzle-table"),Color.white);
   table.transform.SetSiblingIndex(1);
   table.rectTransform.anchorMin=Vector2.zero;table.rectTransform.anchorMax=Vector2.one;table.rectTransform.offsetMin=table.rectTransform.offsetMax=Vector2.zero;
   if(table.sprite!=null){var fit=table.gameObject.AddComponent<AspectRatioFitter>();fit.aspectMode=AspectRatioFitter.AspectMode.EnvelopeParent;fit.aspectRatio=table.sprite.rect.width/table.sprite.rect.height;}
  }

  maskRoot=RectObject("Маска белой области",container,Surface);var maskImage=maskRoot.gameObject.AddComponent<Image>();
  if(puzzle.mode=="memory")
  {
   maskImage.sprite=oval;
  }
  maskRoot.gameObject.AddComponent<Mask>().showMaskGraphic=false;
  worldRoot=maskRoot;
  if(puzzle.mode=="memory")
  {
   displayedPan=state.pan;
   var pan=maskRoot.gameObject.AddComponent<MemoryPanHandle>();pan.owner=this;maskImage.raycastTarget=true;
   worldRoot=RectObject("Поле воспоминаний",maskRoot,new Rect(0,0,WorldSize.x,WorldSize.y));
   worldRoot.anchoredPosition=new Vector2(displayedPan.x,-displayedPan.y);
   var field=Picture("Туман памяти",worldRoot,new Rect(0,0,WorldSize.x,WorldSize.y),Resources.Load<Sprite>(puzzle.id=="memory_duck"?"Demo/Memory/field-duck":"Demo/Memory/field-conductor"),Color.white);
   field.raycastTarget=true;var fieldPan=field.gameObject.AddComponent<MemoryPanHandle>();fieldPan.owner=this;
   if(field.sprite==null){field.color=Color.white;fieldMaterial=new Material(Resources.Load<Shader>("Demo/Memory/MemoryField"));field.material=fieldMaterial;}
   // Faint objects in the same world create landmarks when the player pans.
   var haze=new System.Random(StableHash(puzzle.id)+311);
   for(int i=0;i<16;i++)
   {
    string key=i%3==0?"frame":i%3==1?"lit-window":"ribbon";
    Picture("След памяти",worldRoot,new Rect(haze.Next((int)WorldSize.x-250),haze.Next((int)WorldSize.y-220),184,154),Resources.Load<Sprite>("Demo/Memory/"+key),new Color(.55f,.52f,.48f,.10f));
   }
  }
  for(int i=0;i<state.junk.Count;i++)AddVisual(i,true,state.junk[i].sprite);
  for(int i=0;i<state.pieces.Count;i++)AddVisual(i,false,state.pieces[i].sprite);
  if(puzzle.mode=="memory")
  {
   rimFrames=Resources.LoadAll<Sprite>("Demo/Memory/RimFrames").OrderBy(frame=>frame.name).ToArray();
   animatedRim=Picture("Живой графитовый контур",container,Surface,rimFrames.Length>0?rimFrames[0]:Resources.Load<Sprite>("Demo/Memory/graphite-rim"),Color.white);
  }
  Label("Название",container,new Rect(240,12,800,45),puzzle.title,24,Color.white);
  progress=puzzle.mode=="memory"?Label("Поиск обрывков",container,new Rect(320,48,640,42),"",18,new Color(.75f,.72f,.65f)):null;
  status=Label("Подсказка",container,new Rect(160,635,960,80),puzzle.hint,20,Color.white);
  SyncVisuals(true);
 }
 private void AddVisual(int index,bool junk,Sprite sprite)
 {
  var shadow=Picture("Тень предмета",worldRoot,new Rect(),sprite,new Color(0,0,0,.18f));
  var image=Picture(junk?"Вещь":"Обрывок",worldRoot,new Rect(),sprite,Color.white,true);image.alphaHitTestMinimumThreshold=.12f;
  var handle=image.gameObject.AddComponent<MemoryDragHandle>();handle.owner=this;handle.index=index;handle.junk=junk;
  string words=junk?state.junk[index].text:state.pieces[index].text;
  if(puzzle.mode!="table"&&!string.IsNullOrEmpty(words))
  {
   var label=Label("Слова",image.transform,new Rect(),words,19,RoomReadableUi.Ink);label.resizeTextForBestFit=true;label.resizeTextMinSize=16;label.resizeTextMaxSize=19;
   label.rectTransform.anchorMin=Vector2.zero;label.rectTransform.anchorMax=Vector2.one;label.rectTransform.offsetMin=new Vector2(11,7);label.rectTransform.offsetMax=new Vector2(-11,-7);
  }
  if(puzzle.mode=="memory"){image.rectTransform.pivot=shadow.rectTransform.pivot=new Vector2(.5f,.5f);}
  visuals.Add(new Visual{rect=image.rectTransform,image=image,shadow=shadow,junk=junk,index=index});
 }
 private Rect ItemRect(Visual v)=>v.junk?state.junk[v.index].rect:state.pieces[v.index].rect;
 private void Update()
 {
  if(!IsOpen||RoomSettingsUI.IsOpen)return;
  if(puzzle.mode=="memory")
  {
   displayedPan=Vector2.Lerp(displayedPan,state.pan,1-Mathf.Exp(-Time.unscaledDeltaTime*20));
   worldRoot.anchoredPosition=new Vector2(displayedPan.x,-displayedPan.y);
   if(animatedRim!=null&&rimFrames!=null&&rimFrames.Length>0)animatedRim.sprite=rimFrames[(int)(Time.unscaledTime*9)%rimFrames.Length];
  }
  SyncVisuals(false);if(BookmarkNavigation.ConsumeClick())Close();
 }
 private void SyncVisuals(bool immediate)
 {
  foreach(var v in visuals)
  {
   bool held=drag>=0 && (junkDrag?v.junk&&v.index==drag:!v.junk&&state.pieces[v.index].group==state.pieces[drag].group);
   v.lift=immediate?0:Mathf.MoveTowards(v.lift,held?1:0,Time.unscaledDeltaTime*12);
   var area=ItemRect(v);var local=puzzle.mode=="memory"?area.center:area.position-Surface.position;Vector2 lifted=local-new Vector2(0,4*v.lift);
   v.rect.anchoredPosition=new Vector2(lifted.x,-lifted.y);v.rect.sizeDelta=area.size;v.rect.localScale=Vector3.one*(1+.018f*v.lift);
   if(puzzle.mode=="memory")
   {
    float angle=v.junk?0:state.pieces[v.index].angle;
    v.rect.localRotation=Quaternion.RotateTowards(v.rect.localRotation,Quaternion.Euler(0,0,-angle),immediate?360:Time.unscaledDeltaTime*800);
    v.shadow.rectTransform.localRotation=v.rect.localRotation;
   }
   v.shadow.rectTransform.anchoredPosition=new Vector2(local.x+3+3*v.lift,-local.y-4-3*v.lift);v.shadow.rectTransform.sizeDelta=area.size;v.shadow.color=new Color(0,0,0,.12f+.15f*v.lift);
  }
  if(puzzle.mode=="memory")
  {
   var visible=new Rect(-displayedPan,Surface.size);
   foreach(var piece in state.pieces)if(visible.Overlaps(piece.rect))piece.discovered=true;
   if(progress!=null)progress.text="Найдено: "+state.pieces.Count(p=>p.discovered)+" / "+state.pieces.Count+"   ·   Соединений: "+(state.pieces.Count-state.pieces.Select(p=>p.group).Distinct().Count());
  }
  if(status!=null)status.color=new Color(.9f,.87f,.82f,.92f);
  if(status!=null)status.text=state.complete?(puzzle.mode=="table"?"Лист собран. Вернитесь, чтобы рассмотреть его.":"Воспоминание восстановлено. Вернитесь к клиенту."):puzzle.hint;
 }
 private Vector2 CanvasPointer(PointerEventData e){RectTransformUtility.ScreenPointToLocalPointInRectangle(container,e.position,null,out Vector2 local);return new Vector2(local.x+640,360-local.y);}
 private Vector2 Pointer(PointerEventData e)=>CanvasPointer(e)-(puzzle.mode=="memory"?Surface.position+displayedPan:Vector2.zero);
 public void BeginPan(PointerEventData e)
 {
  if(puzzle==null||puzzle.mode!="memory"||RoomSettingsUI.IsOpen||e.button!=PointerEventData.InputButton.Left)return;
  panning=true;panPointer=CanvasPointer(e);panStart=state.pan;
 }
 public void Pan(PointerEventData e)
 {
  if(!panning)return;var at=panStart+CanvasPointer(e)-panPointer;
  state.pan=new Vector2(Mathf.Clamp(at.x,Surface.width-WorldSize.x,0),Mathf.Clamp(at.y,Surface.height-WorldSize.y,0));
 }
 public void EndPan()=>panning=false;
 public void RotatePiece(int index)
 {
  if(puzzle==null||puzzle.layout!="chains"||state.complete)return;
  var part=state.pieces[index];if(state.pieces.Count(p=>p.group==part.group)>1)return;
  part.angle=(part.angle+90)%360;
  Vector2 half=part.angle%180==0?part.rect.size*.5f:new Vector2(part.rect.height,part.rect.width)*.5f;
  part.rect.center=new Vector2(Mathf.Clamp(part.rect.center.x,30+half.x,WorldSize.x-30-half.x),Mathf.Clamp(part.rect.center.y,30+half.y,WorldSize.y-30-half.y));
 }
 public void BeginDrag(int index,bool junk,PointerEventData e)
 {
  if(e.button!=PointerEventData.InputButton.Left||RoomSettingsUI.IsOpen)return;
  if(puzzle.mode=="memory"){panning=false;state.pan=displayedPan;}
  drag=index;junkDrag=junk;var area=junk?state.junk[index].rect:state.pieces[index].rect;offset=Pointer(e)-area.position;
  foreach(var visual in visuals)if(junk?visual.junk&&visual.index==index:!visual.junk&&state.pieces[visual.index].group==state.pieces[index].group){visual.shadow.transform.SetAsLastSibling();visual.rect.SetAsLastSibling();}
 }
 public void Drag(PointerEventData e)
 {
  if(drag<0)return;Rect area=junkDrag?state.junk[drag].rect:state.pieces[drag].rect;Vector2 delta=Pointer(e)-offset-area.position;
  delta=ConstrainDelta(drag,junkDrag,delta);
  if(junkDrag){var item=state.junk[drag];item.rect.position+=delta;}else{int group=state.pieces[drag].group;foreach(var p in state.pieces)if(p.group==group)p.rect.position+=delta;}
 }
 public void EndDrag(){if(drag<0)return;if(!junkDrag)Snap(state.pieces[drag]);drag=-1;}
 private List<Vector2> Contour(Texture2D texture)
 {
  if(contours.TryGetValue(texture,out var points))return points;
  points=new List<Vector2>();var pixels=texture.GetPixels32();int w=texture.width,h=texture.height;
  for(int y=0;y<h;y++)
  {
   int left=0,right=w-1;while(left<w&&pixels[y*w+left].a<30)left++;while(right>=left&&pixels[y*w+right].a<30)right--;
   if(left>right)continue;
   points.Add(new Vector2(left/(float)w,1-y/(float)h));points.Add(new Vector2((right+1f)/w,1-y/(float)h));
   points.Add(new Vector2(left/(float)w,1-(y+1f)/h));points.Add(new Vector2((right+1f)/w,1-(y+1f)/h));
  }
  contours[texture]=points;return points;
 }
 private bool Inside(Rect area,Texture2D texture,Vector2 delta)
 {
  if(puzzle.mode=="memory")return area.xMin+delta.x>=30&&area.yMin+delta.y>=30&&area.xMax+delta.x<=WorldSize.x-30&&area.yMax+delta.y<=WorldSize.y-30;
  foreach(var uv in Contour(texture))
  {
   Vector2 p=area.position+Vector2.Scale(uv,area.size)+delta;
   if(puzzle.mode=="memory") {float x=(p.x-640)/450f,y=(p.y-360)/210f;if(x*x+y*y>1)return false;}
   else if(p.x<95||p.x>1185||p.y<85||p.y>630)return false;
  }
  return true;
 }
 private bool Allowed(int index,bool junk,Vector2 delta)
 {
  if(junk)return Inside(state.junk[index].rect,state.junk[index].sprite.texture,delta);
  int group=state.pieces[index].group;foreach(var p in state.pieces)if(p.group==group)
  {
   var bounds=p.rect;if(puzzle.mode=="memory"&&p.angle%180!=0)bounds=new Rect(p.rect.center-new Vector2(p.rect.height,p.rect.width)*.5f,new Vector2(p.rect.height,p.rect.width));
   if(!Inside(bounds,p.paper,delta))return false;
  }
  return true;
 }
 private Vector2 ConstrainDelta(int index,bool junk,Vector2 delta)
 {
  if(Allowed(index,junk,delta))return delta;float min=0,max=1;
  for(int i=0;i<14;i++){float mid=(min+max)/2;if(Allowed(index,junk,delta*mid))min=mid;else max=mid;}
  return delta*min;
 }
 private void Snap(Piece selectedPiece){int group=selectedPiece.group;foreach(var edge in state.pieces)if(edge.group==group&&TrySnap(edge))return;}
 private bool TrySnap(Piece piece)
 {
  foreach(var other in state.pieces)
  {
   if(other==piece||other.group==piece.group)continue;
   if(puzzle.mode=="memory")
   {
    if(piece.angle!=0||other.angle!=0)continue;
    if(other.row!=piece.row||Mathf.Abs(other.col-piece.col)!=1)continue;
   }
   Vector2 expected=other.rect.position+piece.home-other.home;
   Vector2 delta=expected-piece.rect.position;if(delta.magnitude>(puzzle.mode=="memory"?25:48))continue;
   if(!Allowed(state.pieces.IndexOf(piece),false,delta))continue;
   int old=piece.group,target=other.group;foreach(var member in state.pieces)if(member.group==old){member.rect.position+=delta;member.group=target;}
   var sound=Resources.Load<AudioClip>("RoomStations/Paper");if(puzzle.mode=="table"&&sound!=null)audioSource.PlayOneShot(sound,.5f);
   bool complete=true;foreach(var first in state.pieces)foreach(var part in state.pieces)if((puzzle.mode=="table"||first.row==part.row)&&first.group!=part.group)complete=false;
   if(complete){state.complete=true;DemoDirector.Instance.CompletePuzzle(puzzle);}return true;
  }
  return false;
 }
 public void Close(){if(ui!=null)Destroy(ui);if(fieldMaterial!=null)Destroy(fieldMaterial);fieldMaterial=null;puzzle=null;drag=-1;panning=false;var callback=closed;closed=null;callback?.Invoke();}
 private void OnDestroy()
 {
  if(ui!=null)Destroy(ui);if(fieldMaterial!=null)Destroy(fieldMaterial);
  foreach(var saved in states.Values)foreach(var piece in saved.pieces)
  {
   if(piece.ownsArtwork&&piece.sprite!=null)
   {Destroy(piece.sprite);Destroy(piece.paper);}
  }
  foreach(var saved in states.Values)foreach(var junk in saved.junk)if(!string.IsNullOrEmpty(junk.text)&&junk.sprite!=null){Destroy(junk.sprite.texture);Destroy(junk.sprite);}
  if(ovalMask!=null){Destroy(ovalMask.texture);Destroy(ovalMask);}
 }
}
public sealed class MemoryDragHandle : MonoBehaviour,IPointerDownHandler,IPointerUpHandler,IBeginDragHandler,IDragHandler,IEndDragHandler,IPointerClickHandler
{
 public DemoMemoryView owner;public int index;public bool junk;
 public void OnPointerClick(PointerEventData e){if(!junk&&e.button==PointerEventData.InputButton.Right)owner.RotatePiece(index);}
 public void OnPointerDown(PointerEventData e)=>owner.BeginDrag(index,junk,e);
 public void OnBeginDrag(PointerEventData e)=>owner.BeginDrag(index,junk,e);
 public void OnDrag(PointerEventData e)=>owner.Drag(e);
 public void OnEndDrag(PointerEventData e)=>owner.EndDrag();
 public void OnPointerUp(PointerEventData e)=>owner.EndDrag();
}

public sealed class MemoryPanHandle : MonoBehaviour,IBeginDragHandler,IDragHandler,IEndDragHandler
{
 public DemoMemoryView owner;
 public void OnBeginDrag(PointerEventData e)=>owner.BeginPan(e);
 public void OnDrag(PointerEventData e)=>owner.Pan(e);
 public void OnEndDrag(PointerEventData e)=>owner.EndPan();
}
