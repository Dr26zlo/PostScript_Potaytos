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
public static class MemoryPolishQa
{
    const BindingFlags P=BindingFlags.Instance|BindingFlags.NonPublic;
    static int phase;static double until,start;static DemoDirector d;static Guest guest;static DialogueRunner dialogue;
    static readonly List<string> report=new List<string>();
    static string Output=>Path.Combine(Path.GetTempPath(),"postscript-memory-polish");
    static MemoryPolishQa(){EditorApplication.update+=Tick;}
    public static void Run()
    {
        Directory.CreateDirectory(Output);Environment.SetEnvironmentVariable("POSTCRIPT_QA","1");Environment.SetEnvironmentVariable("POSTCRIPT_CONTENT_PATH","/tmp/no-polish-config.json");
        typeof(DemoQa).GetMethod("SetView",BindingFlags.NonPublic|BindingFlags.Static).Invoke(null,new object[]{1600,900});
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");EditorWindow.GetWindow(typeof(Editor).Assembly.GetType("UnityEditor.GameView")).Focus();
        Application.runInBackground=true;SessionState.SetBool("MemoryPolishQa",true);EditorApplication.EnterPlaymode();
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
        if(!SessionState.GetBool("MemoryPolishQa",false)||!EditorApplication.isPlaying)return;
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
        catch(Exception e){File.WriteAllText(Path.Combine(Output,"report.txt"),"FAIL phase "+phase+"\n"+e+"\n"+string.Join("\n",report));SessionState.SetBool("MemoryPolishQa",false);EditorApplication.Exit(1);}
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
    static readonly BindingFlags Any=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    static object Data(object o,string name)=>o.GetType().GetField(name,Any).GetValue(o);
    static void Put(object o,string name,object value)=>o.GetType().GetField(name,Any).SetValue(o,value);
    static System.Collections.IList Parts(DemoMemoryView m)=>(System.Collections.IList)Data(Get(m,"state"),"pieces");
    static void Solve(DemoMemoryView m)
    {
        var parts=Parts(m);
        foreach(var part in parts)
        {
            for(int n=0;n<4&&(float)Data(part,"angle")!=0;n++)m.RotatePiece(parts.IndexOf(part));
            Check((float)Data(part,"angle")==0,"Fragment can return to its correct orientation");
            var rect=(Rect)Data(part,"rect");rect.position=(Vector2)Data(part,"home");Put(part,"rect",rect);
        }
        var first=parts[0];var wrong=parts.Cast<object>().First(part=>(int)Data(part,"row")!=0);
        var wrongRect=(Rect)Data(wrong,"rect");var beforeWrong=wrongRect;
        wrongRect.position=((Rect)Data(first,"rect")).position+Vector2.right*(205f*224f/240f);Put(wrong,"rect",wrongRect);
        Check(!(bool)Call(m,"TrySnap",wrong),"Fragments from different phrases cannot join even when placed edge to edge");Put(wrong,"rect",beforeWrong);
        foreach(var part in parts)
        {
            if((int)Data(part,"col")==0)continue;
            var rect=(Rect)Data(part,"rect");rect.position+=new Vector2(8,-3);Put(part,"rect",rect);
            Check((bool)Call(m,"TrySnap",part),"Matching neighbouring fragments join with a small placement tolerance");
        }
        Check((bool)Data(Get(m,"state"),"complete"),"All true phrases complete without requiring any decoys");
        var r0=(Rect)Data(parts[0],"rect");var r1=(Rect)Data(parts[1],"rect");
        var world=(RectTransform)Get(m,"worldRoot");Vector3 screen=RectTransformUtility.WorldToScreenPoint(null,world.TransformPoint(new Vector3(r0.center.x,-r0.center.y,0)));
        var e=new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current){position=screen};m.BeginDrag(0,false,e);e.position+=(Vector2)new Vector2(25,15);m.Drag(e);m.EndDrag();
        Check(Vector2.Distance(((Rect)Data(parts[0],"rect")).position-r0.position,((Rect)Data(parts[1],"rect")).position-r1.position)<.01f,"Connected parts travel together as one group");
    }
    static void Leave(DemoMemoryView m)
    {
        m.Close();if(d.Mode=="document")d.CloseJournal();Clear();Mode("room");
    }
    static Vector3 itemBefore,fieldBefore;static Vector2 panBefore;static Sprite rimBefore;
    static void Advance()
    {
        var memory=d.GetComponent<DemoMemoryView>();
        switch(phase++)
        {
            case 0:
                Check(d.ConfigurationError==null,"Campaign with expanded memory puzzles validates");
                var cursor=Object.FindObjectOfType<GameCursor>();Check(cursor!=null&&((Texture2D)Get(cursor,"cursor")).width==48,"Custom cursor imports and normalizes to 48 pixels");
                Check(Object.FindObjectsOfType<UnityEngine.Rendering.Universal.Light2D>().Any(l=>l.name=="Свет на архиве"&&l.intensity>.4f),"Archive has its own warm accent light");
                Mode("room");d.GetComponent<CameraMovement>().enabled=true;
                guest=Object.Instantiate(Resources.Load<GameObject>("Demo/Client")).GetComponent<Guest>();Call(d,"ConfigureOrder",guest,d.Content.orders.First(o=>o.id=="conductor"));Flag("conductor_met");
                Call(d,"OpenPuzzle","memory_conductor");until=EditorApplication.timeSinceStartup+.6;return;
            case 1:
                Check(Parts(memory).Count==9,"Conductor memory has nine correct fragments in three phrases");
                Check(((System.Collections.IList)Data(Get(memory,"state"),"junk")).Count>=15,"Search field contains distracting objects and torn false words");
                Check(((Sprite[])Get(memory,"rimFrames")).Length==5,"Only the five approved transparent black contours are installed");
                rimBefore=((Image)Get(memory,"animatedRim")).sprite;
                var world=(RectTransform)Get(memory,"worldRoot");itemBefore=world.Find("Обрывок").position;fieldBefore=world.Find("Туман памяти").position;panBefore=(Vector2)Data(Get(memory,"state"),"pan");
                Shot("01-conductor-watercolor");return;
            case 2:
                Check(((Image)Get(memory,"animatedRim")).sprite!=rimBefore,"Contour frames change during gameplay");
                var pointer=new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current){position=new Vector2(800,450)};
                memory.BeginPan(pointer);pointer.position=new Vector2(1080,600);memory.Pan(pointer);memory.EndPan();until=EditorApplication.timeSinceStartup+.5;return;
            case 3:
                var root=(RectTransform)Get(memory,"worldRoot");
                Check(Vector2.Distance(panBefore,(Vector2)Data(Get(memory,"state"),"pan"))>100,"Dragging empty space moves through a larger memory field");
                Check(Vector3.Distance(root.Find("Обрывок").position-itemBefore,root.Find("Туман памяти").position-fieldBefore)<.1f,"Background and finds move together");Shot("02-conductor-panned");return;
            case 4:
                Solve(memory);Leave(memory);Object.DestroyImmediate(guest.gameObject);
                guest=Object.Instantiate(Resources.Load<GameObject>("Demo/Client")).GetComponent<Guest>();Call(d,"ConfigureOrder",guest,d.Content.orders.First(o=>o.id=="duck"));Flag("duck_met");Call(d,"OpenPuzzle","memory_duck");until=EditorApplication.timeSinceStartup+.5;return;
            case 5:
                Check(Parts(memory).Count==8&&Parts(memory).Cast<object>().Any(p=>(float)Data(p,"angle")!=0),"Krjak puzzle has eight fragments and an orientation challenge");
                var part=Parts(memory)[1];Check(!(bool)Call(memory,"TrySnap",part),"Wrongly rotated pieces do not stick");Shot("03-krjak-watercolor");return;
            case 6:
                Solve(memory);Leave(memory);Flag("lantern_map");until=EditorApplication.timeSinceStartup+.6;return;
            case 7:
                var settings=Object.FindObjectOfType<RoomSettingsUI>();Check((float)Get(settings,"mapArrival")==1,"Acquired map finishes its initial entrance");Mode("imp_event");until=EditorApplication.timeSinceStartup+.25;return;
            case 8:
                Mode("room");until=EditorApplication.timeSinceStartup+.03;return;
            case 9:
                Check((float)Get(Object.FindObjectOfType<RoomSettingsUI>(),"mapArrival")==1,"Hiding and showing room controls never replays map entrance");
                Object.FindObjectOfType<RoomLamp>().BreakForStory();Flag("uv_flashlight");Set(d,"flashlightOn",true);Call(d,"InspectDocument","daughter_letter",null);until=EditorApplication.timeSinceStartup+.8;return;
            case 10:
                Check((float)Get(d,"paperBrightness")<.35f,"Documents darken to the new stronger moonlit level");Shot("04-darker-document");return;
            case 11:
                File.WriteAllText(Path.Combine(Output,"report.txt"),"PASS\n"+string.Join("\n",report));SessionState.SetBool("MemoryPolishQa",false);EditorApplication.Exit(0);return;
        }
    }
}
