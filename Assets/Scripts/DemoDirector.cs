using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed partial class DemoDirector : MonoBehaviour
{
 public static DemoDirector Instance { get; private set; }
 public DemoContent Content { get; private set; }
 private readonly HashSet<string> flags = new HashSet<string>();
 private readonly Dictionary<string,string> results = new Dictionary<string,string>();
 private readonly Dictionary<string,DemoDocument> documentOverrides = new Dictionary<string,DemoDocument>();
 public IEnumerable<string> Flags => flags.Select(value => value);
 public IReadOnlyDictionary<string,string> Results => new System.Collections.ObjectModel.ReadOnlyDictionary<string,string>(results);
 public IEnumerable<DemoDocument> Documents => Content.documents.Select(doc =>
  documentOverrides.TryGetValue(doc.id,out var changed)?changed:doc)
  .Concat(documentOverrides.Values.Where(doc=>!Content.documents.Any(original=>original.id==doc.id)));
 private static readonly string[] ArchiveIds={"archive_rules","newspaper","o3_journal","daughter_letter","duck_case"};
 public IEnumerable<DemoDocument> ArchiveDocuments => ArchiveIds.Select(id=>Documents.FirstOrDefault(d=>d.id==id)).Where(d=>d!=null&&flags.Contains(d.id));
 internal void GrantFlag(string flag) => flags.Add(flag);
 public string ConfigurationError { get; private set; }
 public int Step => taskCycle.CurrentIndex;
 private string mode = "welcome";
 public string Mode { get => RoomSettingsUI.IsOpen ? "settings" : mode; private set => mode = value; }
 private DialogueRunner dialogue; private CameraMovement movement; private TypewriterStation machine;
 private Guest guest; private DemoOrder order; private DemoOption selected; private TaskCycle taskCycle;
 private readonly List<DialogueObject> nodes = new List<DialogueObject>();
 private Action afterDialogue;private Action journalReturn; private bool sequenceDone; private bool started; private string inspected;
 private static bool autoStart;
 private CollectedShelfView shelfView;
 private DemoReward inspectedReward;private Vector2 archiveScroll;
 private AudioSource boardPaperAudio;
 private Material boardMaterial;
 private bool wifeMessageActive;
 private bool conductorBridgeFirst;
 public bool HasClientDialogue => order!=null&&dialogue!=null&&dialogue.IsDialogueActive;
 private bool mapRestored;
 internal bool MapWasRestored=>mapRestored;
 public bool HasMap => flags.Contains("lantern_map");
 private DemoGuidance guidance;private string storage="board";private bool resumed;
 private Transform imp; private DemoMemoryView memory;
 private string SavePath => Environment.GetEnvironmentVariable("POSTCRIPT_QA")=="1"?Path.Combine(Path.GetTempPath(),"postcript-qa-save.json"):Path.Combine(Application.persistentDataPath,"postcript-demo-v4.json");
 [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)] static void Register(){ SceneManager.sceneLoaded-=Install;SceneManager.sceneLoaded+=Install; }
 static void Install(Scene scene, LoadSceneMode mode)
 {
  if(scene.name!="SampleScene" || Camera.main==null || Camera.main.gameObject.scene!=scene ||
     Camera.main.GetComponent<CameraMovement>()==null) return;

  var cycle=scene.GetRootGameObjects().Select(root=>root.GetComponentInChildren<TaskCycle>()).FirstOrDefault(value=>value!=null);
  if(cycle==null)
  {
   Debug.LogError("Postcript requires a TaskCycle in the demo scene.");
   return;
  }
  cycle.UseManualStart();
  Camera.main.gameObject.AddComponent<DemoDirector>().taskCycle=cycle;
 }
 private void Awake()
 {
  Instance=this; ReloadConfiguration();
  foreach(var t in FindObjectsOfType<Transform>(true))if(t.name=="Сидящий имп"){imp=t;var r=t.GetComponent<SpriteRenderer>();var art=Resources.Load<Sprite>("Demo/Art/imp");if(r!=null && art!=null){float bottom=r.bounds.min.y;float height=r.bounds.size.y;r.sprite=art;t.localScale*=height/r.bounds.size.y;t.position+=Vector3.up*(bottom-r.bounds.min.y);}imp.gameObject.SetActive(false);}
 }
 private void Start(){dialogue=FindObjectOfType<DialogueRunner>();movement=GetComponent<CameraMovement>();machine=FindObjectOfType<TypewriterStation>();machine.ConfigureCampaign(()=>Mode=="room"&&string.IsNullOrEmpty(ConfigurationError),()=>Content?.tutorial?.lineBreak);memory=gameObject.AddComponent<DemoMemoryView>();shelfView=gameObject.AddComponent<CollectedShelfView>();boardPaperAudio=gameObject.AddComponent<AudioSource>();boardPaperAudio.playOnAwake=false;InstallRoomKeepsakes();StartSoundtrack();dialogue.onDialogueEnd.AddListener(OnDialogueEnd);dialogue.NodeShown+=UpdatePortraitForLine;gameObject.AddComponent<RoomStorm>();guidance=gameObject.AddComponent<DemoGuidance>();movement.enabled=false;if(autoStart){autoStart=false;Begin(false);}}

 private void OnDialogueEnd(){movement.ReleaseDialogueOverview();var done=afterDialogue;afterDialogue=null;done?.Invoke();}
 public DialogueObject Node(string who,string text){var n=ScriptableObject.CreateInstance<DialogueObject>();n.speakerName=who;n.dialogueText=text;nodes.Add(n);return n;}
 private DialogueChoice Choice(string label,Action action)=>new DialogueChoice{choiceText=label,action=action};
 private void Say(string who,IEnumerable<string> lines,Action done)
 {
  DialogueObject first=null,last=null;foreach(string text in lines){var n=Node(who,text);if(first==null)first=n;if(last!=null)last.nextNode=n;last=n;}
  if(Mode=="room")movement.HoldDialogueOverview();
  afterDialogue=done;dialogue.StartDialogue(first);
 }
 public bool Available(string flag)=>string.IsNullOrEmpty(flag)||flags.Contains(flag);
 public void AddDocument(string id){if(string.IsNullOrEmpty(id)||!flags.Add(id))return;var document=Documents.FirstOrDefault(d=>d.id==id);if(started&&document!=null&&guidance!=null&&(document.storage=="board"||ArchiveIds.Contains(id)))guidance.Notify(document.storage);}
 public void Begin(bool resume)
 {
  if(started)return;
  if(!string.IsNullOrEmpty(ConfigurationError) || Content==null)return;
  DemoSave restored=null;
  try { if(resume)restored=CampaignSaveStore.Load(SavePath,Content); }
  catch(Exception error){ConfigurationError=error.Message;return;}
  resumed=resume;flags.Clear();results.Clear();documentOverrides.Clear();
  int startIndex=restored?.step??0;
  conductorBridgeFirst=UnityEngine.Random.value<.5f;
  if(restored!=null)
  {
   foreach(string flag in restored.flags)flags.Add(flag);
   foreach(string result in restored.results)
   {
    int split=result.IndexOf('=');
    results[result.Substring(0,split)]=result.Substring(split+1);
   }
   foreach(var doc in restored.errors??Array.Empty<DemoDocument>())documentOverrides[doc.id]=doc;
  }
  mapRestored=restored!=null&&flags.Contains("lantern_map");
  if(flags.Contains("lamp_broken"))FindObjectOfType<RoomLamp>().BreakForStory();
  foreach(var prior in Content.orders)if(results.ContainsKey(prior.id)&&prior.options.Any(o=>o.id==results[prior.id]&&o.reward)&&(prior.id!="lantern"||SelectedLanternPlace==0)){var reward=FindReward(prior.reward);if(reward!=null)reward.SetActive(true);}
  foreach(string id in new[]{"archive_rules","start_memory","start_mixed","start_departure","contract_signature"})AddDocument(id);
  var client = Resources.Load<GameObject>("Demo/Client").GetComponent<Guest>();
  var entries = Content.flow.Select(beat => CreateTask(beat, client)).ToArray();
  Mode="room";movement.enabled=true;started=true;
  taskCycle.StartSequence(entries, startIndex, Save);
 }
 public bool ReloadConfiguration()
 {
  if(started)return false;
  if(!CampaignConfiguration.TryRead(out var candidate,out var error))
  {
   ConfigurationError=error;
   return false;
  }
  Content=candidate;
  ConfigurationError=null;
  return true;
 }

 private void Save()
 {
  try
  {
   CampaignSaveStore.Write(SavePath,new DemoSave{
    step=Step,flowVersion=4,beat=Step<Content.flow.Length?Content.flow[Step]:"ending",
    flags=flags.ToArray(),results=results.Select(pair=>pair.Key+"="+pair.Value).ToArray(),
    errors=documentOverrides.Values.ToArray()});
  }
  catch(Exception error){Debug.LogWarning("Не удалось сохранить смену: "+error.Message);}
 }

 private TaskCycle.Entry CreateTask(string beat, Guest client)
 {
  switch(beat)
  {
   case "initial_board": return TaskCycle.Entry.Module(BoardTutorial);
   case "initial_archive": return TaskCycle.Entry.Module(ArchiveTutorial);
   case "wife_call": return TaskCycle.Entry.Module(WifeMessage);
   case "imp": return TaskCycle.Entry.Module(() => NewImpScene(false));
   case "imp_return": return TaskCycle.Entry.Module(() => NewImpScene(true));
   case "ending": return TaskCycle.Entry.Module(EndShift);
  }
  if(beat.StartsWith("call_", StringComparison.Ordinal))
   return TaskCycle.Entry.Module(() => CallOrder(beat.Substring(5)));

  var visit = Content.orders.FirstOrDefault(value => value.id == beat);
  if(visit == null) throw new InvalidOperationException("Unknown Postcript task: " + beat);
  return TaskCycle.Entry.Visit(client, visitor => ConfigureOrder(visitor, visit), FinishOrder);
 }

 private IEnumerator BoardTutorial()
 {
  if(!resumed)
  {
   guidance.SetStage("board");Mode="awakening";
   yield return guidance.Awaken();
   Mode="room";
  }
  if(!flags.Contains("tutorial_board_done"))
  {
   guidance.SetStage("board");
   yield return new WaitUntil(()=>flags.Contains("tutorial_board_done"));
  }
  guidance.SetStage(null);
 }

 private IEnumerator ArchiveTutorial()
 {
  if(!flags.Contains("tutorial_archive_done"))
  {
   yield return new WaitForSecondsRealtime(.85f);
   guidance.SetStage("archive");
   yield return new WaitUntil(()=>flags.Contains("tutorial_archive_done"));
   guidance.SetStage(null);
   yield return new WaitForSecondsRealtime(1.65f);
  }
  guidance.SetStage(null);
 }

 private IEnumerator EndShift()
 {
  Mode="room";
  yield return new WaitUntil(()=>Mode=="room"&&!dialogue.IsDialogueActive);
  movement.ResetZoom();movement.enabled=false;Mode="ending_fade";
  for(finalFade=0;finalFade<1;finalFade+=Time.unscaledDeltaTime/2.5f)yield return null;
  finalFade=1;flags.Add("shift_finished");Mode="ending";Save();
 }

 private GameObject ConfigureOrder(Guest visitor, DemoOrder visit)
 {
  guest=visitor;order=visit;selected=null;
  guest.name=order.speaker;guest.IsFlying=order.id=="conductor";
  var texture=Resources.Load<Sprite>("Demo/Art/"+order.npc);var renderer=guest.GetComponent<SpriteRenderer>();
  if(texture!=null)
  {
   float bottom=renderer.bounds.min.y,originalHeight=renderer.bounds.size.y;
   float height=originalHeight*(order.id=="conductor"?.50f:1f);
   renderer.sprite=texture;guest.transform.localScale=Vector3.one*(height/texture.bounds.size.y);
   guest.transform.position+=Vector3.up*(bottom-renderer.bounds.min.y+(order.id=="conductor"?originalHeight*.55f:0));
  }
  guest.gameObject.AddComponent<StoryPortrait>().Configure(order.id);guest.gameObject.AddComponent<DialoguePortraits>().Configure(order.id);
  if(order.id!="lantern"&&flags.Contains(order.id+"_met")&&order.papers!=null)foreach(var id in order.papers)AddDocument(id);
  guest.DemoInteraction=InteractGuest;guest.DemoSubmission=Submit;
  return string.IsNullOrEmpty(order.reward)?null:FindReward(order.reward);
 }

 private void FinishOrder()
 {
  Mode="room";
  guest=null;order=null;selected=null;
 }

 private GameObject FindReward(string key)
 {
  var existing=FindObjectsOfType<DemoReward>(true).FirstOrDefault(x=>x.Key==key);if(existing!=null)return existing.gameObject;
  string name=key=="glass_fish"?"Стеклянная рыба":key=="clock"?"Часы":null;
  foreach(var t in FindObjectsOfType<Transform>(true))if(t.name==name){DemoReward.Attach(t.gameObject,key);return t.gameObject;}
  var sprite=Resources.Load<Sprite>("Demo/Art/"+key);if(sprite==null)return null;
  var obj=new GameObject(key);var r=obj.AddComponent<SpriteRenderer>();r.sprite=sprite;r.sortingLayerName="FG";r.sortingOrder=30;Vector3 at=key=="paper_tram"?new Vector3(7.55f,.88f,0):key=="empty_frame"?new Vector3(5.35f,2.12f,0):new Vector3(-2.6f,-4.3f,0);
  obj.transform.position=at;obj.transform.localScale=Vector3.one*((key=="sluice_token"?.48f:.85f)/sprite.bounds.size.y);obj.SetActive(false);DemoReward.Attach(obj,key);return obj;
 }
 private void InstallRoomKeepsakes()
 {
  foreach(var sprite in FindObjectsOfType<SpriteRenderer>())
  {
   if(sprite.name!="Театральный билет"&&sprite.name!="Ботинок с травой")continue;
   if(sprite.GetComponent<Collider2D>()==null){var hit=sprite.gameObject.AddComponent<BoxCollider2D>();var bounds=SpriteHit.OpaqueBounds(sprite.sprite);hit.size=bounds.size;hit.offset=bounds.center;}
   if(sprite.GetComponent<InteractiveObject>()==null)sprite.gameObject.AddComponent<InteractiveObject>();
   DemoReward.Attach(sprite.gameObject,sprite.name=="Театральный билет"?"theatre_ticket":"old_boot");
  }
 }
 public void InteractGuest()
 {
  if(Mode!="room" || dialogue.IsDialogueActive || machine.IsFocused || (RoomStationsController.Instance!=null && RoomStationsController.Instance.IsOpen))return;
  if(selected!=null && machine.FinishedSheetCount>0){if(!Available(order.verification)){Say(order.id=="duck"?order.speaker:"Вы",new[]{order.verifyHint},null);return;}machine.TryGiveNextSheet(guest);return;}
  Portrait("neutral");
  if(!flags.Contains(order.id+"_met")){
   flags.Add(order.id+"_met");

   if(order.id!="lantern"&&order.papers!=null)foreach(var id in order.papers)AddDocument(id);
   Say(order.speaker,order.intro,Menu);
  }
  else Menu();
 }
 private void Menu()
 {
  Mode="room";if(order.id=="letter"&&!flags.Contains("letter_address_checked")){AddressMenu();return;}if(order.branches!=null&&order.branches.Length>0){NewOrderMenu();return;}movement.HoldDialogueOverview();var node=Node(order.speaker,"Что вы хотите уточнить?");
  string clientPaper=CurrentClientPaper;
  if(clientPaper!=null)node.choices.Add(Choice("Посмотреть "+PaperName(clientPaper),()=>InspectDocument(clientPaper,Menu)));
  foreach(var q in order.questions)if(Available(q.requires))
  {var question=q;node.choices.Add(Choice(q.label,()=>AnswerQuestion(question)));}
  node.choices.Add(Choice(order.id=="lantern"?"Выбрать примету":"Перейти к тексту заказа",TextMenu));
  dialogue.StartDialogue(node);
 }
 private void AnswerQuestion(DemoQuestion question)
 {
  Portrait("question");
  if(question.navigation=="archive"){OpenClientArchive();return;}
  Action done=()=>
  {
   AddDocument(question.inspect);AddDocument(question.document);
   if(question.document=="work_log")flags.Add("work_log_witness");
   if(!string.IsNullOrEmpty(question.document))Save();
   if(!string.IsNullOrEmpty(question.action)){OpenPuzzle(question.action);return;}
   if(!string.IsNullOrEmpty(question.inspect)){InspectDocument(question.inspect,Menu);return;}
   if(question.followups!=null&&question.followups.Length>0)
   {
    var followup=Node(order.speaker,"Что ещё хочешь узнать?" );
    foreach(var next in question.followups.Select(id=>order.followupQuestions.First(q=>q.id==id)))if(Available(next.requires))
    {var chosen=next;followup.choices.Add(Choice(chosen.label,()=>AnswerQuestion(chosen)));}
    dialogue.StartDialogue(followup);return;
   }
   Menu();
  };
  if(!string.IsNullOrEmpty(question.answer))Say(order.speaker,new[]{question.answer},done);else done();
 }
 private void TextMenu()
 {
  if(order.id=="lantern"&&!flags.Contains("lantern_place_selected")){Say("Вы",new[]{order.verifyHint},Menu);return;}
  UpdateVerification();
  movement.HoldDialogueOverview();var node=Node(order.speaker,"Какой текст напечатать?");
  var options=order.id=="conductor"&& !conductorBridgeFirst?order.options.Reverse():order.options.AsEnumerable();
  foreach(var opt in options)if(Available(opt.requires)){var option=opt;node.choices.Add(Choice(opt.label,()=>SelectOrder(option)));}
  if(node.choices.Count==0)node.dialogueText=order.verifyHint??"Сначала исследуйте воспоминание.";
  node.choices.Add(Choice("Ещё вопросы",Menu));dialogue.StartDialogue(node);
 }
 private void OpenPuzzle(string id)
 {
  dialogue.EndDialogue();movement.ResetZoom();Mode="memory";movement.enabled=false;
  memory.Open(Content.puzzles.First(p=>p.id==id),()=>
  {
   Mode="room";movement.enabled=true;
   var puzzle=Content.puzzles.First(p=>p.id==id);
   if(flags.Contains(id+"_complete")&&!string.IsNullOrEmpty(puzzle.onCompleteDocument))InspectDocument(puzzle.onCompleteDocument,Menu);
   else Menu();
  });
 }
 private void SelectOrder(DemoOption option){selected=JsonUtility.FromJson<DemoOption>(JsonUtility.ToJson(option));
  guest.SetExpectedText(selected.text,selected.requiresLineBreak);machine.TakeOrder(guest);dialogue.EndDialogue();movement.ResetZoom();}
 private void UpdatePortraitForLine(DialogueObject node){if(guest!=null&&order!=null)guest.GetComponent<DialoguePortraits>()?.OnLine(node.dialogueText,node.speakerName);}
 private void Portrait(string emotion){if(guest==null||order==null)return;guest.GetComponent<DialoguePortraits>()?.React(emotion);}
 private bool Submit(string text)
 {
  if(selected==null || guest==null)return false;
  bool exact=guest.MatchesOrder(text);bool success=exact && selected.reward && (order.id!="lantern" || SelectedLanternPlace==0);
  if(order.id=="burial")results["burial_choice"]=selected.id;
  results[order.id]=exact?selected.id:"typo";
  if(!string.IsNullOrEmpty(order.resultPaper)){
   var definition=Documents.First(x=>x.id==order.resultPaper);var result=JsonUtility.FromJson<DemoDocument>(JsonUtility.ToJson(definition));documentOverrides[result.id]=result;result.text=text;result.error=!exact;AddDocument(result.id);
  }else if(exact)
  {
   if(order.id=="lantern")
   {
    var printed=JsonUtility.FromJson<DemoDocument>(JsonUtility.ToJson(Documents.First(d=>d.id==selected.document)));
    printed.text=text;documentOverrides[printed.id]=printed;
   }
   AddDocument(selected.document);
  }
  else {var error=new DemoDocument{id="error_"+order.id,title="Лист с опечаткой · "+order.speaker,storage="archive",text=text,error=true};documentOverrides[error.id]=error;AddDocument(error.id);}
  machine.ReleaseOrder(guest);
  var answer=Node(order.speaker,exact?(order.id=="lantern"&&SelectedLanternPlace!=0&&selected.id!="reveal"?"Это не тот фонарь, о котором я говорил. Заберу объявление, но место придётся перепроверить.":selected.response):"В тексте ошибка. Я заберу лист, но воспользоваться им не смогу.");
  Portrait(success?"happy":"angry");guest.CompleteDemo(answer,success);return true;
 }
 private IEnumerator CallOrder(string id)
 {
  var source=Content.orders.First(o=>o.id==id);string result=results.ContainsKey(id)?results[id]:"typo";
  if(id=="doors"&&result=="typo")yield break;
  var lines=id=="lantern"&&SelectedLanternPlace!=0
   ?new[]{"По объявлению искали не у того фонаря. Колокольчик пока не нашёлся. Надо было сверить поворот и место."}
   :source.calls.Get(result)??new[]{"Я не смог воспользоваться этим листом. В нём ошибка."};
  string doc=(id=="lantern"?"o1":id=="conductor"?"o2":"o3")+"_call_"+result;
  yield return Phone(lines,()=>
  {
   if(id=="lantern"&&SelectedLanternPlace!=0&&Documents.Any(d=>d.id==doc))
   {
    var paper=JsonUtility.FromJson<DemoDocument>(JsonUtility.ToJson(Documents.First(d=>d.id==doc)));
    paper.png="Documents/Story/blank.png";paper.renderText=true;paper.text=string.Join("\n",lines);documentOverrides[doc]=paper;
   }
   AddDocument(doc);
  });
 }
 private IEnumerator Phone(string[] lines,Action done)
 {
  var call=taskCycle.Phone;
  call.SetConversation(lines);yield return call.RingAndWait(()=>Mode="phone",canAnswer:()=>Mode=="room");done();Mode="room";
 }
 private IEnumerator WifeMessage()
 {
  var call=taskCycle.Phone;
  if(flags.Contains("work_log"))flags.Add("work_log_witness");
  call.SetMessage("Жена", Content.wife[0], "Вчера я был здесь. До самой ночи");
  yield return call.RingAndWait(() => { Mode="phone"; wifeMessageActive=true; }, canAnswer:() => Mode=="room");
  wifeMessageActive=false;
  AddDocument("wife_call");
  AddDocument("work_log");
  Mode="room";
 }
 public void CompletePuzzle(DemoPuzzle puzzle){flags.Add(puzzle.id+"_complete");AddDocument(puzzle.onCompleteDocument);if(puzzle.id=="letter_daughter")flags.Add("uv_flashlight");UpdateVerification();Save();}
 private void InspectDocument(string id, Action onClose = null)
 {
  PlayPaperSound();
  afterDialogue=null;dialogue.EndDialogue();
  movement.ResetZoom();
  movement.enabled=false;
  Mode="document";
  viewedPaper=null;
  inspected=id;
  journalReturn=onClose;
 }
 public bool IsReadingArchive => Mode=="archive"&&inspected!=null;
 public void ReadArchive(string id){if(Mode=="archive"){PlayPaperSound();viewedPaper=null;inspected=id;}}
 public void PlayPaperSound(){if(boardPaperAudio!=null)boardPaperAudio.PlayOneShot(Resources.Load<AudioClip>("RoomStations/BoardPaper"),.65f);}
 public void CloseJournal()
 {
  if(Mode!="document")
  {
   if(storage=="archive"&&RoomStationsController.Instance!=null)RoomStationsController.Instance.Hide();
   if(storage=="board"&&flags.Contains("tutorial_board_opened"))flags.Add("tutorial_board_done");
   if(storage=="archive"&&flags.Contains("tutorial_archive_opened"))flags.Add("tutorial_archive_done");
  }
  inspected=null;
  viewedPaper=null;
  Mode=flags.Contains("shift_finished")&&!freeRoamAfterEnding?"ending":"room";
  movement.enabled=Mode=="room";
  Save();
  var callback=journalReturn;
  journalReturn=null;
  callback?.Invoke();
 }
 public bool CanOpenMap => Mode=="room"&&Content!=null&&dialogue!=null&&!dialogue.IsDialogueActive&&machine!=null&&!machine.IsFocused&&
  (RoomStationsController.Instance==null||!RoomStationsController.Instance.IsOpen);
 public void OpenMap(){if(CanOpenMap&&HasMap)InspectDocument("lantern_map");}
 public void OpenShelves()
 {
  if(!CanOpenMap)return;
  var collected=new List<DemoReward>();
  foreach(var visit in Content.orders)
  {
   if(string.IsNullOrEmpty(visit.reward)||!results.TryGetValue(visit.id,out var result)||!visit.options.Any(o=>o.id==result&&o.reward)||visit.id=="lantern"&&SelectedLanternPlace!=0)continue;
   var item=FindReward(visit.reward);var reward=item!=null?item.GetComponent<DemoReward>():null;
   if(reward!=null&&reward.ShelfSprite!=null)collected.Add(reward);
  }
  Mode="shelves";movement.enabled=false;
  shelfView.Open(collected,()=>{Mode="room";movement.enabled=true;},InspectShelfReward);
 }
 private void InspectShelfReward(DemoReward reward)
 {
  shelfView.Select(reward);Mode="shelf_reward";Say("Вы",new[]{reward.Description},CloseShelfReward);
 }
 public void CloseShelfReward(){afterDialogue=null;dialogue.EndDialogue();shelfView.ClearSelection();Mode="shelves";}

 public void OpenJournal()=>OpenStorage("board");
 public void OpenArchive()=>OpenStorage("archive");
 private void OpenStorage(string place)
 {
  if(Mode!="room")return;
  if(guidance!=null&&guidance.Stage=="board"&&place!="board")return;
  if(guidance!=null&&guidance.Stage=="archive"&&place!="archive")return;
  storage=place=="archive"?"archive":"board";Mode=storage=="archive"?"archive":"journal";inspected=null;movement.enabled=false;
  if(storage=="archive"&&RoomStationsController.Instance!=null)RoomStationsController.Instance.ShowArchive(ArchiveDocuments.ToArray());
  if(boardPaperAudio!=null)boardPaperAudio.PlayOneShot(Resources.Load<AudioClip>("RoomStations/OpenStation"),.14f);
  flags.Add(storage=="archive"?"tutorial_archive_opened":"tutorial_board_opened");
 }
 public void CloseReward(){afterDialogue=null;dialogue.EndDialogue();Mode="room";movement.enabled=true;movement.ResetZoom();inspectedReward=null;}
 public void InspectReward(DemoReward reward){if(Mode!="room"||dialogue.IsDialogueActive)return;inspectedReward=reward;Mode="reward";movement.enabled=true;movement.FocusOn(reward.FocusPoint);Say("Вы",new[]{reward.Description},CloseReward);}
 private void OnGUI()
 {
  if(RoomSettingsUI.IsOpen)return;
  if(!string.IsNullOrEmpty(ConfigurationError))
  {
   GUI.color=Color.black;GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.whiteTexture);GUI.color=Color.white;
   var warning=new GUIStyle(GUI.skin.label){font=RoomReadableUi.Font,fontSize=Mathf.RoundToInt(24*RoomReadableUi.Scale),wordWrap=true,alignment=TextAnchor.MiddleCenter};
   RoomReadableUi.SetTextColor(warning,new Color(.97f,.85f,.69f));
   GUI.Label(new Rect(Screen.width*.16f,Screen.height*.28f,Screen.width*.68f,Screen.height*.32f),
    "Конфигурация не принята\n\n"+ConfigurationError+"\n\nИсправьте данные и повторите загрузку.",warning);
   if(RoomReadableUi.PaperButton(new Rect(Screen.width*.35f,Screen.height*.65f,Screen.width*.30f,52*RoomReadableUi.Scale),"Повторить загрузку"))ReloadConfiguration();
   return;
  }
  if(Mode=="room"&&order!=null&&dialogue.IsDialogueActive&&RoomReadableUi.BackButton())
  {afterDialogue=null;if(machine.HasDeliveryWarning)machine.CancelDeliveryWarning();dialogue.EndDialogue();movement.ResetZoom();return;}
  if(Mode=="room"&&!HasClientDialogue&&movement.HasFocus&&!machine.IsFocused&&RoomReadableUi.BackButton())
  {afterDialogue=null;dialogue.EndDialogue();movement.ResetZoom();return;}
  float s=RoomReadableUi.Scale;var label=RoomReadableUi.PaperLabel(Mathf.RoundToInt(19*s));label.wordWrap=true;
  if(Mode=="welcome"){DrawWelcomeScreen();return;}
  if(Mode=="ending"||Mode=="ending_fade"){DrawFinale();return;}

  if(Mode=="reward")
  {
   if(RoomReadableUi.BackButton()){CloseReward();return;}
   if(Input.GetMouseButtonDown(1))CloseReward();
   return;
  }
  if(wifeMessageActive)
  {
   var date = new Rect(Screen.width*.40f,25*s,Screen.width*.20f,40*s);
   var backing = dialogue.choiceButtonPrefab.GetComponent<UnityEngine.UI.Image>();
   if(backing != null)RoomReadableUi.DrawPaper(backing.sprite,date);
   var dateStyle=RoomReadableUi.PaperLabel(Mathf.RoundToInt(20*s),FontStyle.Bold);
   dateStyle.alignment=TextAnchor.MiddleCenter;
   GUI.Label(date,"Сегодня, вечер",dateStyle);
   if(flags.Contains("work_log_witness"))
   {
    var log=DocumentImage(Documents.First(d=>d.id=="work_log"));
    if(log!=null)GUI.DrawTexture(FitImage(new Rect(24*s,76*s,Screen.width*.29f,Screen.height*.37f),log.width/(float)log.height),log);
   }
  }
  if(Mode!="journal"&&Mode!="archive"&&Mode!="document")return;
  if(Mode=="archive"&&inspected==null&&RoomStationsController.Instance!=null&&RoomStationsController.Instance.IsOpen)return;
  GUI.color=new Color(0,0,0,ReadingLampOn?.83f:.94f);GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.whiteTexture);GUI.color=Color.white;
  var docs=storage=="archive"?ArchiveDocuments.ToArray():Documents.Where(d=>flags.Contains(d.id)&&d.storage=="board").ToArray();
  if(inspected!=null)
  {
   var doc=Documents.FirstOrDefault(d=>d.id==inspected);
   if(doc==null){inspected=null;return;}
   DrawRevisionDocument(doc,new Rect(Screen.width*.15f,58*s,Screen.width*.70f,Screen.height-152*s));
   if(RoomReadableUi.BackButton())
   {
    if(Mode=="document")CloseJournal();
    else{inspected=null;viewedPaper=null;}
   }
  }
  else
  {
   if(storage=="archive")DrawArchive(docs,s);else DrawBoard(docs,s);
   if(RoomReadableUi.BackButton())CloseJournal();
  }
 }
 public static Rect FitImage(Rect area,float aspect)
 {
  Vector2 size=area.width/area.height>aspect?new Vector2(area.height*aspect,area.height):new Vector2(area.width,area.width/aspect);
  return new Rect(area.center-size*.5f,size);
 }
 public static Vector2 UnrotatePointer(Vector2 point,Vector2 centre,float degrees)=>centre+(Vector2)(Quaternion.Euler(0,0,-degrees)*(point-centre));
 private void DrawBoard(DemoDocument[] docs,float s)
 {
  var texture=Resources.Load<Texture2D>("Demo/Art/board");Rect board=FitImage(new Rect(30*s,65*s,Screen.width-60*s,Screen.height-100*s),texture!=null?texture.width/(float)texture.height:1.7f);
  if(texture!=null && Event.current.type==EventType.Repaint)
  {
   if(boardMaterial==null)
    boardMaterial=new Material(Resources.Load<Shader>("Demo/UI/OriginalImage"));
   // Sample the sRGB image directly. The default IMGUI image shader adds
   // another gamma conversion when rendering this overlay in linear color space.
   Graphics.DrawTexture(board,texture,boardMaterial);
  }
  Rect inner=new Rect(board.x+board.width*.10f,board.y+board.height*.14f,board.width*.80f,board.height*.70f);
  var pin=Resources.Load<Texture2D>("Demo/UI/pin");
  string clicked=null;
  var allNotes=Documents.Where(d=>d.storage=="board").ToArray();
  for(int i=0;i<docs.Length;i++)
  {
   var doc=docs[i];
   int slot=Array.FindIndex(allNotes,d=>d.id==doc.id);
   Rect cell=BoardNoteArea(inner,slot,out float angle);
   var image=DocumentImage(doc);
   Rect paper=FitImage(cell,image!=null?image.width/(float)image.height:1.4f);
   Matrix4x4 matrix=GUI.matrix;
   GUIUtility.RotateAroundPivot(angle,paper.center);
   if(image!=null && Event.current.type==EventType.Repaint)
    Graphics.DrawTexture(paper,image,boardMaterial);
   else if(image==null)
   {
    GUI.Label(paper,doc.title,RoomReadableUi.PaperLabel(Mathf.RoundToInt(16*s)));
   }

   float pinSize=Mathf.Min(23*s,paper.width*.13f);
   if(pin!=null && Event.current.type==EventType.Repaint)
   {
    float offset=(slot%3-1)*paper.width*.09f;
    Vector2 pinAt=doc.id=="contract_signature"
     ?new Vector2(paper.x+paper.width*.17f,paper.y+paper.height*.33f)
     :new Vector2(paper.center.x+offset,paper.y+paper.height*.055f+pinSize*.5f);
    Rect head=new Rect(pinAt.x-pinSize*.5f,pinAt.y-pinSize*.5f,pinSize,pinSize);
    // The supplied PNG includes a broad transparent margin around its head.
    Rect source=new Rect(496f/1536f,250f/1024f,535f/1536f,532f/1024f);
    Graphics.DrawTexture(head,pin,source,0,0,0,0,Color.white,boardMaterial);
   }
   GUI.matrix=matrix;
   if(Event.current.type==EventType.MouseDown && Event.current.button==0 &&
      paper.Contains(UnrotatePointer(Event.current.mousePosition,paper.center,angle)))
    clicked=doc.id;
  }
  // Resolve the topmost paper first where overlapping notes share a click.
  if(clicked!=null)
  {
   PlayPaperSound();
   inspected=clicked;
   Event.current.Use();
  }
 }

 private static Rect BoardNoteArea(Rect area,int index,out float angle)
 {
  int slot=(Mathf.Max(0,index)*7)%16;
  float column=slot%4,row=slot/4;
  float width=area.width/4f,height=area.height/4f;
  float driftX=Mathf.Sin(index*2.31f)*.15f;
  float driftY=Mathf.Cos(index*1.73f)*.13f;
  float size=.89f+.12f*Mathf.Sin(index*1.37f+.6f);
  angle=Mathf.Sin(index*2.17f+.3f)*11f;
  Vector2 center=new Vector2(area.x+(column+.5f+driftX)*width,area.y+(row+.5f+driftY)*height);
  return new Rect(center.x-width*size*.5f,center.y-height*size*.5f,width*size,height*size);
 }

 private void DrawArchive(DemoDocument[] docs,float s)
 {
  var heading=new GUIStyle(GUI.skin.label){font=RoomReadableUi.Font,fontSize=Mathf.RoundToInt(28*s),alignment=TextAnchor.MiddleCenter};GUI.Label(new Rect(0,25*s,Screen.width,45*s),"Архив писем и рабочих записей",heading);
  Rect view=new Rect(Screen.width*.18f,90*s,Screen.width*.64f,Screen.height-130*s);float rowHeight=125*s;
  archiveScroll=GUI.BeginScrollView(view,archiveScroll,new Rect(0,0,view.width-25*s,docs.Length*rowHeight));
  for(int i=0;i<docs.Length;i++)
  {
   var row=new Rect(0,i*rowHeight,view.width-30*s,rowHeight-12*s);var image=DocumentImage(docs[i]);
   if(image!=null)GUI.DrawTexture(new Rect(row.x+5*s,row.y,155*s,row.height),image,ScaleMode.ScaleToFit);
   if(RoomReadableUi.PaperButton(new Rect(row.x+175*s,row.y+15*s,row.width-180*s,row.height-30*s),docs[i].title))inspected=docs[i].id;
  }
  GUI.EndScrollView();
 }
 private void OnDestroy(){if(Instance==this)Instance=null;if(boardMaterial!=null)Destroy(boardMaterial);if(uvReveal!=null)uvReveal.Dispose();if(paperLighting!=null)Destroy(paperLighting);if(cityMapMaterial!=null)Destroy(cityMapMaterial);if(uvEdge!=null)Destroy(uvEdge);foreach(var n in nodes)if(n!=null)Destroy(n);}
}
