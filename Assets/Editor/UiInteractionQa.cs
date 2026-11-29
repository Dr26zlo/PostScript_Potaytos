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
public static class UiInteractionQa
{
    const BindingFlags P=BindingFlags.Instance|BindingFlags.NonPublic;
    static int phase;static double until,start;static DemoDirector d;static Guest guest;static DialogueRunner dialogue;
    static readonly List<string> report=new List<string>();
    static string Output=>Path.Combine(Path.GetTempPath(),"postscript-interaction-nov29");
    static UiInteractionQa(){EditorApplication.update+=Tick;}
    public static void Run()
    {
        Directory.CreateDirectory(Output);Environment.SetEnvironmentVariable("POSTCRIPT_QA","1");Environment.SetEnvironmentVariable("POSTCRIPT_CONTENT_PATH","/tmp/no-polish-config.json");
        typeof(DemoQa).GetMethod("SetView",BindingFlags.NonPublic|BindingFlags.Static).Invoke(null,new object[]{1600,900});
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");EditorWindow.GetWindow(typeof(Editor).Assembly.GetType("UnityEditor.GameView")).Focus();
        Application.runInBackground=true;SessionState.SetBool("UiInteractionQa",true);EditorApplication.EnterPlaymode();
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
        if(!SessionState.GetBool("UiInteractionQa",false)||!EditorApplication.isPlaying)return;
        EditorApplication.QueuePlayerLoopUpdate();
        try
        {
            if(start==0)start=EditorApplication.timeSinceStartup;if(EditorApplication.timeSinceStartup-start>85)throw new Exception("Timeout phase "+phase);
            d=DemoDirector.Instance;if(d==null||Time.frameCount<25||EditorApplication.timeSinceStartup<until)return;
            dialogue=Object.FindObjectOfType<DialogueRunner>();Advance();
        }
        catch(Exception e){File.WriteAllText(Path.Combine(Output,"report.txt"),"FAIL phase "+phase+"\n"+e+"\n"+string.Join("\n",report));SessionState.SetBool("UiInteractionQa",false);EditorApplication.Exit(1);}
    }
    static void Advance()
    {
        switch(phase++)
        {
            case 0:
                var music=(AudioSource)Get(d,"backgroundScore");Check(music.isPlaying&&music.loop&&music.volume<=.161f,"Quiet supplied background music plays and loops");
                Mode("room");d.GetComponent<CameraMovement>().enabled=true;
                guest=Object.Instantiate(Resources.Load<GameObject>("Demo/Client")).GetComponent<Guest>();Call(d,"ConfigureOrder",guest,d.Content.orders.First(o=>o.id=="lantern"));Flag("lantern_met");Flag("lantern_map");
                Call(d,"Menu");until=EditorApplication.timeSinceStartup+.5;return;
            case 1:
                dialogue.OnScreenClicked();Shot("01-new-inspect-button");return;
            case 2:
                var example=d.Node("Вы","Варианты ответа");for(int i=0;i<7;i++)example.choices.Add(new DialogueChoice{choiceText="Ответ "+i,action=()=>{}});
                Clear();dialogue.StartDialogue(example);dialogue.OnScreenClicked();Set(dialogue,"choicePage",1);Call(dialogue,"DrawChoices");
                var back=dialogue.choicesContainer.GetComponentsInChildren<Text>().First(t=>t.text=="← Назад");
                Check(back.GetComponentInParent<Image>().sprite.name.StartsWith("answer-"),"Dialogue Back is a normal horizontal text button");Shot("02-dialogue-back");return;
            case 3:
                Clear();Call(d,"OpenPuzzle",d.Content.puzzles.First(p=>p.mode=="memory").id);until=EditorApplication.timeSinceStartup+.5;return;
            case 4:
                var rect=(RectTransform)Get(Object.FindObjectOfType<BookmarkNavigation>(),"bookmark");
                Check(Vector2.Distance(rect.sizeDelta,new Vector2(97.5f,125f))<.1f,"Bookmark uses the same physical size in memories: "+rect.sizeDelta);
                Shot("03-memory-bookmark");Back();until=EditorApplication.timeSinceStartup+.3;return;
            case 5:
                Check(!d.GetComponent<DemoMemoryView>().IsOpen,"Bookmark click closes memories");Clear();Mode("room");
                Object.FindObjectOfType<RoomSettingsUI>().Open();until=EditorApplication.timeSinceStartup+.35;return;
            case 6:
                Check(RoomSettingsUI.IsOpen,"Settings open");Back();until=EditorApplication.timeSinceStartup+.2;return;
            case 7:
                Check(!RoomSettingsUI.IsOpen,"Same bookmark closes settings while the game is paused");Clear();Mode("room");Flag("lantern_place_0");d.OpenMap();Check(d.Mode=="document"&&d.HasMap,"Map opens only after acquisition");until=EditorApplication.timeSinceStartup+.5;return;
            case 8:
                Shot("04-map-pulsing-light");return;
            case 9:
                d.CloseJournal();Check(d.Mode=="room","Bookmark target returns from map");Object.FindObjectOfType<RoomLamp>().ToggleFromReader();
                Flag("uv_flashlight");Set(d,"flashlightOn",true);Call(d,"InspectDocument","daughter_letter",null);d.gameObject.AddComponent<StoryUvPointerProbe>();StoryUvPointerProbe.enabledProbe=true;
                Check(((AudioSource)Get(d,"boardPaperAudio")).isPlaying,"Opening a paper plays the board paper sound");until=EditorApplication.timeSinceStartup+1.2;return;
            case 10:
                Shot("05-new-uv-spot");StoryUvPointerProbe.enabledProbe=false;return;
            case 11:
                d.CloseJournal();Clear();Mode("room");Object.DestroyImmediate(guest.gameObject);Set(d,"guest",null);Set(d,"order",null);
                var result=(Dictionary<string,string>)Get(d,"results");result["conductor"]="bridge";d.OpenShelves();
                var reward=(DemoReward)((System.Collections.IList)Get(d.GetComponent<CollectedShelfView>(),"rewards"))[0];
                Call(d,"InspectShelfReward",reward);until=EditorApplication.timeSinceStartup+.8;return;
            case 12:
                Check(Resources.Load<Texture2D>("Demo/UI/ShelfCloseups/paper_tram").width==1536,"Approved composed reward close-ups are available");Shot("06-reward-closeup");return;
            case 13:
                d.CloseShelfReward();d.GetComponent<CollectedShelfView>().Close();
                guest=Object.Instantiate(Resources.Load<GameObject>("Demo/Client")).GetComponent<Guest>();Call(d,"ConfigureOrder",guest,d.Content.orders.First(o=>o.id=="conductor"));Call(guest,"PrepareArrival",null,Object.FindObjectOfType<TaskCycle>().Door);guest.gameObject.SetActive(true);until=EditorApplication.timeSinceStartup+.2;return;
            case 14:
                var door=Object.FindObjectOfType<TaskCycle>().Door;if(!door.IsWaiting){phase--;return;}door.OpenForWaitingGuest();until=EditorApplication.timeSinceStartup+.35;return;
            case 15:
                Check(guest.GetComponents<AudioSource>().Any(a=>a.isPlaying&&a.clip!=null&&a.clip.name=="ConductorBuzz"),"Conductor buzz plays during her flight through the door");until=EditorApplication.timeSinceStartup+1.6;return;
            case 16:
                Check(guest.GetComponents<AudioSource>().Any(a=>a.isPlaying&&a.loop&&a.clip!=null&&a.clip.name=="ConductorBuzz"),"Flight buzz keeps looping during the visit");
                var score=(AudioSource)Get(d,"backgroundScore");Check(score.isPlaying&&score.volume<=.161f,"Background score continues behind other sound effects");
                File.WriteAllText(Path.Combine(Output,"report.txt"),"PASS\n"+string.Join("\n",report));SessionState.SetBool("UiInteractionQa",false);EditorApplication.Exit(0);return;
        }
    }
}
