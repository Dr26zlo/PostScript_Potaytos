// Opt-in interaction checks in an isolated editor; never run against the user's editor or save.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;
[InitializeOnLoad]
public static class GalleryDetailsQa
{
    const BindingFlags P=BindingFlags.Instance|BindingFlags.NonPublic;
    static int phase;static double until,start;static DemoDirector d;static Guest guest;static DialogueRunner dialogue;
    static readonly List<string> report=new List<string>();
    static string Output=>Path.Combine(Path.GetTempPath(),"postscript-gallery-details");
    static GalleryDetailsQa(){EditorApplication.update+=Tick;}
    public static void Run()
    {
        Directory.CreateDirectory(Output);Environment.SetEnvironmentVariable("POSTCRIPT_QA","1");Environment.SetEnvironmentVariable("POSTCRIPT_CONTENT_PATH","/tmp/no-polish-config.json");
        typeof(DemoQa).GetMethod("SetView",BindingFlags.NonPublic|BindingFlags.Static).Invoke(null,new object[]{1600,900});
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");EditorWindow.GetWindow(typeof(Editor).Assembly.GetType("UnityEditor.GameView")).Focus();
        Application.runInBackground=true;SessionState.SetBool("GalleryDetailsQa",true);EditorApplication.EnterPlaymode();
    }
    static object Get(object o,string n)=>o.GetType().GetField(n,P).GetValue(o);
    static void Set(object o,string n,object value)=>o.GetType().GetField(n,P).SetValue(o,value);
    static object Call(object o,string n,params object[] args)=>o.GetType().GetMethod(n,P).Invoke(o,args);
    static void Mode(string value)=>typeof(DemoDirector).GetProperty("Mode").GetSetMethod(true).Invoke(d,new object[]{value});
    static void Flag(string value)=>Call(d,"GrantFlag",value);
    static void Check(bool yes,string message){if(!yes)throw new Exception(message);report.Add(message);}
    static void Shot(string name){ScreenCapture.CaptureScreenshot(Path.Combine(Output,name+".png"));until=EditorApplication.timeSinceStartup+.4;}
    static void Back()=>((Button)Get(Object.FindObjectOfType<BookmarkNavigation>(),"button")).onClick.Invoke();
    static void Clear(){Set(d,"afterDialogue",null);dialogue.EndDialogue();}
    static void Tick()
    {
        if(!SessionState.GetBool("GalleryDetailsQa",false)||!EditorApplication.isPlaying)return;
        EditorApplication.QueuePlayerLoopUpdate();
        try
        {
            if(start==0)start=EditorApplication.timeSinceStartup;if(EditorApplication.timeSinceStartup-start>85)throw new Exception("Timeout phase "+phase);
            d=DemoDirector.Instance;if(d==null||Time.frameCount<25)return;
            var activeVoice=Object.FindObjectOfType<DialogueRunner>();
            if(activeVoice!=null){var sound=(AudioSource)Get(activeVoice,"letterAudio");if(sound!=null&&sound.isPlaying)heardLetter=true;}
            if(EditorApplication.timeSinceStartup<until)return;
            dialogue=Object.FindObjectOfType<DialogueRunner>();
            var voice=(AudioSource)Get(dialogue,"letterAudio");if(voice!=null&&voice.isPlaying)heardLetter=true;
            Advance();
        }
        catch(Exception e){File.WriteAllText(Path.Combine(Output,"report.txt"),"FAIL phase "+phase+"\n"+e+"\n"+string.Join("\n",report));SessionState.SetBool("GalleryDetailsQa",false);EditorApplication.Exit(1);}
    }
    static bool heardLetter;
    static void FinishSpeech()
    {
        for(int i=0;i<12;i++)
        {
            if(!dialogue.IsDialogueActive)return;
            var node=(DialogueObject)Get(dialogue,"currentNode");
            if(node.choices.Count>0){if((bool)Get(dialogue,"revealing"))dialogue.OnScreenClicked();return;}
            dialogue.OnScreenClicked();
        }
        throw new Exception("No dialogue choices");
    }
    static void Choose(string label)
    {
        if((bool)Get(dialogue,"revealing"))dialogue.OnScreenClicked();
        var button=dialogue.choicesContainer.GetComponentsInChildren<Button>().First(b=>b.GetComponentInChildren<Text>().text==label);
        button.onClick.Invoke();
    }
    static void Advance()
    {
        var machine=Object.FindObjectOfType<TypewriterStation>();
        switch(phase++)
        {
            case 0:
                Check(d.ConfigurationError==null&&typeof(DemoQuestion).GetField("followups").FieldType==typeof(string[]),"Flat dialogue references deserialize without recursive class fields");
                Mode("room");d.GetComponent<CameraMovement>().enabled=true;
                d.OpenShelves();Check(d.GetComponent<CollectedShelfView>().Count==0&&!d.GetComponent<CollectedShelfView>().Navigate(1),"Empty gallery contains no unearned rewards and gives boundary feedback");Shot("01-empty-gallery");return;
            case 1:
                d.GetComponent<CollectedShelfView>().Close();
                guest=Object.Instantiate(Resources.Load<GameObject>("Demo/Client")).GetComponent<Guest>();Call(d,"ConfigureOrder",guest,d.Content.orders.First(o=>o.id=="lantern"));
                guest.SetExpectedText("Верный текст");machine.TakeOrder(guest);((Queue<string>)Get(machine,"finishedSheets")).Enqueue("Опечатко");machine.TryGiveNextSheet(guest);
                Check(machine.HasDeliveryWarning&&dialogue.IsDialogueActive,"Typo opens the actual dialogue UI");dialogue.OnScreenClicked();until=EditorApplication.timeSinceStartup+.25;return;
            case 2:
                var node=(DialogueObject)Get(dialogue,"currentNode");Check(node.choices.Count==2&&node.choices.Any(c=>c.choiceText=="Заменить лист"),"Typo warning offers two normal dialogue responses");
                UiClickAudio.Play();var source=(AudioSource)typeof(UiClickAudio).GetField("source",BindingFlags.NonPublic|BindingFlags.Static).GetValue(null);
                Check(source==null||!source.isPlaying,"Non-answer UI clicks stay silent while a dialogue is active");Shot("02-native-typo-dialogue");return;
            case 3:
                Choose("Заменить лист");Check(!machine.HasDeliveryWarning&&machine.FinishedSheetCount==0,"Replacing the sheet dismisses the warning and removes the bad copy");
                machine.ReleaseOrder(guest);Clear();Flag("lantern_met");
                Call(d,"OpenPuzzle",d.Content.puzzles.First(p=>p.mode=="memory").id);until=EditorApplication.timeSinceStartup+.3;return;
            case 4:
                var memory=d.GetComponent<DemoMemoryView>();var paperAudio=(AudioSource)Get(d,"boardPaperAudio");paperAudio.Stop();
                memory.BeginDrag(0,false,new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current){position=new Vector2(800,450)});memory.EndDrag();
                Check(!paperAudio.isPlaying,"Clicking a memory fragment does not play paper sounds");memory.Close();Clear();Mode("room");
                Call(d,"OpenPuzzle",d.Content.puzzles.First(p=>p.id=="letter_daughter").id);until=EditorApplication.timeSinceStartup+.4;return;
            case 5:
                var view=(GameObject)Get(d.GetComponent<DemoMemoryView>(),"ui");
                Check(view.transform.Find("Стол для сборки")!=null,"Letter assembly uses the generated tabletop background");Shot("03-letter-table");return;
            case 6:
                d.GetComponent<DemoMemoryView>().Close();Clear();Mode("room");Flag("uv_flashlight");Object.FindObjectOfType<RoomLamp>().BreakForStory();Call(d,"InspectDocument","newspaper",null);until=EditorApplication.timeSinceStartup+.8;return;
            case 7:
                Check((float)Get(d,"paperBrightness")<.65f,"Paper dims when the room light is off");Shot("04-paper-without-uv-tools");return;
            case 8:
                d.CloseJournal();Clear();Mode("room");Call(d,"InspectDocument","daughter_letter",null);Set(d,"flashlightOn",true);
                var sound=(AudioSource)Get(d,"boardPaperAudio");sound.Stop();Call(d,"ToggleFlashlight");
                Check(!(bool)Get(d,"flashlightOn")&&sound.isPlaying&&Resources.Load<AudioClip>("RoomAudio/UvExtinguish")!=null,"Switching off UV plays the supplied flame-extinguishing sound");
                Call(d,"ToggleFlashlight");d.gameObject.AddComponent<StoryUvPointerProbe>();StoryUvPointerProbe.enabledProbe=true;until=EditorApplication.timeSinceStartup+.8;return;
            case 9:
                Shot("05-dark-paper-uv-glow");StoryUvPointerProbe.enabledProbe=false;return;
            case 10:
                Check((Texture2D)Get(d,"uvEdge")!=null,"UV cursor has the additional soft edge glow");
                File.WriteAllText(Path.Combine(Output,"report.txt"),"PASS\n"+string.Join("\n",report));SessionState.SetBool("GalleryDetailsQa",false);EditorApplication.Exit(0);return;
        }
    }
}
