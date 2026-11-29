using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

// Run in an isolated editor copy: this probe exits that editor on completion.
[InitializeOnLoad]
public static class UiPolishQa
{
    static readonly BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    static DemoDirector d;static DialogueRunner dialogue;static Guest guest;static int phase;
    static double until;static string fatal;static Vector3 flightBefore;static DemoReward clock;
    static readonly List<string> report=new List<string>();
    static string Output=>Path.Combine(Path.GetTempPath(),"postscript-ui-polish");
    static UiPolishQa(){EditorApplication.update+=Tick;Application.logMessageReceived+=(m,t,type)=>{if(type==LogType.Error||type==LogType.Exception)fatal=m+"\n"+t;};}
    public static void Run()
    {
        Directory.CreateDirectory(Output);Environment.SetEnvironmentVariable("POSTCRIPT_QA","1");Environment.SetEnvironmentVariable("POSTCRIPT_CONTENT_PATH","/tmp/polish-no-override.json");
        typeof(DemoQa).GetMethod("SetView",BindingFlags.NonPublic|BindingFlags.Static).Invoke(null,new object[]{1600,900});
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");EditorWindow.GetWindow(typeof(Editor).Assembly.GetType("UnityEditor.GameView")).Focus();
        Application.runInBackground=true;PlayerSettings.runInBackground=true;SessionState.SetBool("UiPolishQa",true);EditorApplication.EnterPlaymode();
    }
    static object Get(object o,string n)=>o.GetType().GetField(n,Private).GetValue(o);
    static object Call(object o,string n,params object[] args)=>o.GetType().GetMethod(n,Private).Invoke(o,args);
    static void Set(object o,string n,object v)=>o.GetType().GetField(n,Private).SetValue(o,v);
    static void Mode(string value)=>typeof(DemoDirector).GetProperty("Mode").GetSetMethod(true).Invoke(d,new object[]{value});
    static void Flag(string flag)=>Call(d,"GrantFlag",flag);
    static void Clear(){Set(d,"afterDialogue",null);dialogue.EndDialogue();}
    static void Check(bool value,string message){if(!value)throw new Exception(message);report.Add(message);}
    static void Shot(string name){ScreenCapture.CaptureScreenshot(Path.Combine(Output,name+".png"));until=EditorApplication.timeSinceStartup+.35;}
    static void Order(string id)
    {
        Clear();if(guest!=null)Object.DestroyImmediate(guest.gameObject);
        guest=Object.Instantiate(Resources.Load<GameObject>("Demo/Client")).GetComponent<Guest>();
        Call(d,"ConfigureOrder",guest,d.Content.orders.First(o=>o.id==id));Flag(id+"_met");Mode("room");d.GetComponent<CameraMovement>().enabled=true;guest.Interact();
    }
    static void Tick()
    {
        if(!SessionState.GetBool("UiPolishQa",false)||!EditorApplication.isPlaying)return;
        EditorApplication.QueuePlayerLoopUpdate();
        try
        {
            if(fatal!=null)throw new Exception(fatal);
            d=DemoDirector.Instance;if(d==null||Time.frameCount<25||EditorApplication.timeSinceStartup<until)return;
            dialogue=Object.FindObjectOfType<DialogueRunner>();Advance();
        }
        catch(Exception e){File.WriteAllText(Path.Combine(Output,"report.txt"),"FAIL phase "+phase+"\n"+e);SessionState.SetBool("UiPolishQa",false);EditorApplication.Exit(1);}
    }
    static void Advance()
    {
        switch(phase++)
        {
            case 0:
                Check(d.ConfigurationError==null,"Campaign validates");Mode("room");d.AddDocument("archive_rules");
                Check(d.ArchiveDocuments.Count()==1&&d.ArchiveDocuments.First().id=="archive_rules","Initially archive has only work rules");
                foreach(var doc in d.Documents.ToArray())d.AddDocument(doc.id);
                Check(d.ArchiveDocuments.Select(x=>x.id).SequenceEqual(new[]{"archive_rules","newspaper","o3_journal","daughter_letter","duck_case"}),"Archive has exactly five approved papers, even with legacy flags");
                Check(string.IsNullOrEmpty(d.Content.puzzles.First(x=>x.id=="memory_conductor").onCompleteDocument),"Conductor memory no longer produces a note");
                d.OpenArchive();until=EditorApplication.timeSinceStartup+1;return;
            case 1:
                Check(((IList)Get(RoomStationsController.Instance,"cards")).Count==5,"All five lifting cards exist on one archive page");Shot("01-archive");return;
            case 2:
                d.CloseJournal();Order("conductor");until=EditorApplication.timeSinceStartup+.8;return;
            case 3:
                var portrait=guest.GetComponent<StoryPortrait>();
                Check(Get(portrait,"floatRoot")!=null,"Conductor has a floating parent");
                Check(guest.GetComponentsInChildren<SpriteRenderer>().Count(r=>r.name.StartsWith("wing_"))==4,"Conductor keeps four wings");
                flightBefore=guest.transform.position;until=EditorApplication.timeSinceStartup+.35;return;
            case 4:
                Check(Vector3.Distance(flightBefore,guest.transform.position)>.01f,"Conductor visibly bobs while hovering");Shot("02-conductor");return;
            case 5:
                Order("doors");until=EditorApplication.timeSinceStartup+.5;return;
            case 6:
                var keys=guest.transform.Find("Слои персонажа/keeper_keys").GetComponent<SpriteRenderer>();
                Check(Mathf.Abs(keys.bounds.size.y/guest.GetComponent<SpriteRenderer>().bounds.size.y-.22f)<.02f,"Keeper keys are 22 percent of body height");
                Shot("03-keeper");return;
            case 7:
                Order("duck");Object.FindObjectOfType<RoomLamp>().BreakForStory();until=EditorApplication.timeSinceStartup+.6;return;
            case 8:
                Check(guest.GetComponentsInChildren<SpriteHalo>().Length==5,"Duck has two eye glows and three star glows");Shot("04-duck");return;
            case 9:
                Order("lantern");until=EditorApplication.timeSinceStartup+.6;return;
            case 10:
                Check(guest.GetComponentsInChildren<SpriteHalo>().Length==1,"Lantern keeper has a warm eye halo");Shot("05-lantern");return;
            case 11:
                Clear();Object.DestroyImmediate(guest.gameObject);guest=null;Mode("room");
                var reward=(GameObject)Call(d,"FindReward","clock");Check(reward!=null,"Clock reward resolves");reward.SetActive(true);clock=reward.GetComponent<DemoReward>();
                Check(Vector3.Distance(clock.FocusPoint.position,clock.transform.position)>.1f,"Clock inspection uses artwork anchor instead of group origin");
                d.InspectReward(clock);until=EditorApplication.timeSinceStartup+2;return;
            case 12:
                var position=Camera.main.WorldToViewportPoint(clock.FocusPoint.position);
                Check(Mathf.Abs(position.x-.5f)<.035f&&Mathf.Abs(position.y-.5f)<.035f,"Clock artwork is centred after camera focus");Shot("06-clock-focus");return;
            case 13:
                d.CloseReward();Flag("uv_flashlight");Set(d,"flashlightOn",true);Call(d,"InspectDocument","daughter_letter",null);until=EditorApplication.timeSinceStartup+.5;return;
            case 14:
                Shot("07-original-lantern-colours");return;
            case 15:
                File.WriteAllText(Path.Combine(Output,"report.txt"),"PASS\n"+string.Join("\n",report));SessionState.SetBool("UiPolishQa",false);EditorApplication.Exit(0);return;
        }
    }
}
