// Opt-in regression probe. Run StoryRevisionQa.Run in an isolated Editor copy; it exits that Editor.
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

[InitializeOnLoad]
public static class StoryRevisionQa
{
    private static readonly BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    private static int phase;
    private static double until,start;
    private static string fatal;
    private static DemoDirector director;
    private static DialogueRunner dialogue;
    private static Guest guest;
    private static readonly List<string> report=new List<string>();
    private static string Output=>Path.Combine(Path.GetTempPath(),"postscript-story-qa");
    static StoryRevisionQa()
    {
        EditorApplication.update+=Tick;
        Application.logMessageReceived+=(m,t,type)=>{if(type==LogType.Error||type==LogType.Exception)fatal=m+"\n"+t;};
    }
    public static void Run()
    {
        Directory.CreateDirectory(Output);
        Environment.SetEnvironmentVariable("POSTCRIPT_QA","1");
        Environment.SetEnvironmentVariable("POSTCRIPT_CONTENT_PATH","/tmp/story-no-override.json");
        typeof(DemoQa).GetMethod("SetView",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{1600,900});
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        EditorWindow.GetWindow(typeof(Editor).Assembly.GetType("UnityEditor.GameView")).Focus();
        Application.runInBackground=true;PlayerSettings.runInBackground=true;
        SessionState.SetBool("StoryRevisionQa",true);
        EditorApplication.EnterPlaymode();
    }
    private static object Get(object o,string n)=>o.GetType().GetField(n,Private|BindingFlags.Public).GetValue(o);
    private static void Set(object o,string n,object v)=>o.GetType().GetField(n,Private|BindingFlags.Public).SetValue(o,v);
    private static object Call(object o,string n,params object[] args)=>o.GetType().GetMethod(n,Private).Invoke(o,args);
    private static void Check(bool value,string message){if(!value)throw new Exception(message);report.Add(message);}
    private static void Mode(string value)=>typeof(DemoDirector).GetProperty("Mode").GetSetMethod(true).Invoke(director,new object[]{value});
    private static void Flag(string name)=>Call(director,"GrantFlag",name);
    private static void ClearDialogue(){Set(director,"afterDialogue",null);dialogue.EndDialogue();}
    private static void Order(string id)
    {
        ClearDialogue();
        if(guest!=null){Object.FindObjectOfType<TypewriterStation>().ReleaseOrder(guest);Object.DestroyImmediate(guest.gameObject);}
        guest=Object.Instantiate(Resources.Load<GameObject>("Demo/Client")).GetComponent<Guest>();
        Call(director,"ConfigureOrder",guest,director.Content.orders.First(o=>o.id==id));
        Flag(id+"_met");
        foreach(var paper in director.Content.orders.First(o=>o.id==id).papers)director.AddDocument(paper);
        Mode("room");director.GetComponent<CameraMovement>().enabled=true;
        guest.Interact();
    }
    private static void Inspect(string id){ClearDialogue();Call(director,"InspectDocument",id,null);}
    private static void Screenshot(string name){ScreenCapture.CaptureScreenshot(Path.Combine(Output,name+".png"));until=EditorApplication.timeSinceStartup+.4;}
    private static void Assemble(string id)
    {
        var view=Object.FindObjectOfType<DemoMemoryView>();
        var puzzle=director.Content.puzzles.First(p=>p.id==id);
        ClearDialogue();Mode("memory");view.Open(puzzle,()=>{});
        var state=Get(view,"state");var pieces=(IList)Get(state,"pieces");
        Check(puzzle.mode!="table"||pieces.Count==7,id+(puzzle.mode=="table"?": seven irregular pieces loaded":": memory fragments loaded"));
        foreach(var piece in pieces)
        {
            var rect=(Rect)Get(piece,"rect");
            Check((bool)Call(view,"Allowed",pieces.IndexOf(piece),false,Vector2.zero),id+": piece fits play area");
            rect.position=puzzle.mode=="table"?(Vector2)Get(piece,"home"):new Vector2(430+(int)Get(piece,"col")*(224f/240f*190),230+(int)Get(piece,"row")*130);
            Set(piece,"rect",rect);
        }
        for(int i=0;i<pieces.Count;i++)foreach(var piece in pieces)Call(view,"Snap",piece);
        Check((bool)Get(state,"complete"),id+": actual snapping completes puzzle");
        Check(director.Flags.Contains(id+"_complete")&&(string.IsNullOrEmpty(puzzle.onCompleteDocument)||director.Flags.Contains(puzzle.onCompleteDocument)),id+": completion grants document");
        view.Close();Mode("room");
    }
    private static void Tick()
    {
        if(!SessionState.GetBool("StoryRevisionQa",false)||!EditorApplication.isPlaying)return;
        EditorApplication.QueuePlayerLoopUpdate();
        try
        {
            if(fatal!=null)throw new Exception(fatal);
            if(start==0)start=EditorApplication.timeSinceStartup;
            if(EditorApplication.timeSinceStartup-start>150)throw new Exception("Timed out phase "+phase);
            director=DemoDirector.Instance;if(director==null||Time.frameCount<25||EditorApplication.timeSinceStartup<until)return;
            dialogue=Object.FindObjectOfType<DialogueRunner>();
            Advance();
        }
        catch(Exception e){File.WriteAllText(Path.Combine(Output,"report.txt"),"FAIL phase "+phase+"\n"+e+"\n"+string.Join("\n",report));EditorApplication.Exit(1);}
    }
    private static void Advance()
    {
        switch(phase++)
        {
            case 0:
                Check(director.ConfigurationError==null,"New campaign validates: "+director.ConfigurationError);
                Check(Array.IndexOf(director.Content.flow,"letter")<Array.IndexOf(director.Content.flow,"imp"),"Postwoman precedes first Imp");
                foreach(var doc in director.Documents)
                {Check(Resources.Load<Texture2D>("Demo/"+doc.png.Replace(".png",""))!=null,"Document artwork resolves: "+doc.id);if(!string.IsNullOrEmpty(doc.uvPng))Check(Resources.Load<Texture2D>("Demo/"+doc.uvPng.Replace(".png",""))!=null,"UV artwork resolves: "+doc.id);}
                Order("conductor");until=EditorApplication.timeSinceStartup+.7;return;
            case 1:
                Check(guest.GetComponentsInChildren<SpriteRenderer>().Count(r=>r.name.StartsWith("wing_"))==4,"Conductor has four wings");
                Check(((DialogueObject)Get(dialogue,"currentNode")).choices.Count(c=>c.choiceText.StartsWith("Посмотреть"))==1,"Client has exactly one inspect choice");
                Screenshot("01-conductor");return;
            case 2:
                Order("lantern");Inspect("lantern_map");until=EditorApplication.timeSinceStartup+.3;return;
            case 3:
                Screenshot("02-map");return;
            case 4:
                Mode("room");Flag("lantern_place_selected");Flag("lantern_place_0");
                var option=director.Content.orders.First(o=>o.id=="lantern").options.First(o=>o.id=="precise");
                Call(director,"SelectOrder",option);
                Check(guest.RequestedText.Contains("Первый фонарь к мосту")&&guest.RequestedText.Contains("четырнадцать"),"Lantern combines independent place and sign into actual requested text");
                Check(guest.MatchesOrder("Пропал колокольчик\nПервый фонарь к мосту\nЗнак четырнадцать"),"Correct location and sign match");
                Check(!guest.MatchesOrder("Пропал колокольчик\nФонарь у почты\nЗнак четырнадцать"),"Wrong location is rejected");
                Order("letter");
                Check(((DialogueObject)Get(dialogue,"currentNode")).dialogueText.Contains("адрес"),"Postwoman requests address first");
                Flag("o3_journal_read");var node=(DialogueObject)Get(dialogue,"currentNode");node.choices.First().action();
                Check(director.Flags.Contains("letter_address_checked"),"Confirmed address unlocks letter");
                Assemble("letter_daughter");Check(director.Flags.Contains("uv_flashlight"),"Flashlight unlocked after letter assembly");
                Inspect("daughter_letter");Set(director,"flashlightOn",true);
                if(!Object.FindObjectOfType<RoomLamp>().IsOn)Object.FindObjectOfType<RoomLamp>().ToggleFromReader();
                until=EditorApplication.timeSinceStartup+.5;return;
            case 5:
                Check(!director.Flags.Contains("daughter_letter_moon"),"Lit room does not discover secret ink");
                Screenshot("03-letter-lamp-on");return;
            case 6:
                var light=Object.FindObjectOfType<RoomLamp>();light.ToggleFromReader();Check(!light.IsOn,"Same switch works while reading");
                Set(director,"documentScroll",Vector2.zero);

                director.gameObject.AddComponent<StoryUvPointerProbe>();director.enabled=false;StoryUvPointerProbe.enabledProbe=true;until=EditorApplication.timeSinceStartup+3;return;
            case 7:
                Check(director.Flags.Contains("daughter_letter_moon"),"Real paper viewer discovers ink under a swept GUI pointer");
                Screenshot("04-letter-uv");return;
            case 8:
                StoryUvPointerProbe.enabledProbe=false;director.enabled=true;
                var uv=(PaperUvReveal)Get(director,"uvReveal");
                for(int i=0;i<60;i++)uv.Illuminate(Vector2.zero,.72f,.17f,false,1f/30);
                Check(((float[])Get(uv,"exposure")).Max()<.001f,"Ink fades completely after beam leaves");
                Flag("daughter_letter_moon");Flag("newspaper_read");Call(director,"UpdateVerification");
                Check(director.Available("letter_verified"),"Letter requires restored sheet, UV clue and newspaper");
                Assemble("memory_conductor");
                Order("duck");Assemble("memory_duck");Flag("duck_partner_read");Call(director,"UpdateVerification");
                Check(director.Available("duck_verified"),"Krjak partner answer follows memory and UV");
                Mode("room");Call(director,"Menu");until=EditorApplication.timeSinceStartup+.8;return;
            case 9:
                Check(guest.GetComponentsInChildren<SpriteRenderer>().Any(r=>r.name=="duck_stars"),"Krjak has independent stars layer");
                Screenshot("05-krjak");return;
            case 10:
                Inspect("duck_case");Object.FindObjectOfType<RoomLamp>().BreakForStory();
                Object.FindObjectOfType<RoomLamp>().ToggleFromReader();Check(!Object.FindObjectOfType<RoomLamp>().IsOn,"Broken lamp stays off after first Imp");
                until=EditorApplication.timeSinceStartup+.3;return;
            case 11:
                Screenshot("06-case");return;
            case 12:
                Order("burial");Assemble("drawing_boy");Flag("duck_missing_read");Call(director,"UpdateVerification");
                Check(!director.Available("burial_verified"),"Boy requires reopening Krjak case after drawing");
                Inspect("duck_case");until=EditorApplication.timeSinceStartup+.3;return;
            case 13:
                Check(!director.Available("burial_verified"),"Boy must re-illuminate the missing name, not merely open the case");
                Flag("boy_case_illuminated");Call(director,"UpdateVerification");
                Check(director.Available("burial_verified"),"Reopened and re-illuminated case unlocks named ghost note");
                Inspect("boy_drawing");until=EditorApplication.timeSinceStartup+.2;return;
            case 14:
                Screenshot("07-drawing");return;
            case 15:
                Inspect("newspaper");until=EditorApplication.timeSinceStartup+.3;return;
            case 16:
                Screenshot("08-newspaper");return;
            case 17:
                Inspect("o3_journal");until=EditorApplication.timeSinceStartup+.3;return;
            case 18:
                Screenshot("09-keykeeper-record");return;
            case 19:
                Check(Shader.Find("Postcript/UV Ink")!=null,"UV shader loaded without errors");
                File.WriteAllText(Path.Combine(Output,"report.txt"),"PASS\n"+string.Join("\n",report));
                SessionState.SetBool("StoryRevisionQa",false);EditorApplication.Exit(0);return;
        }
    }
}

[DefaultExecutionOrder(-10000)]
public sealed class StoryUvPointerProbe : MonoBehaviour
{
    public static bool enabledProbe;
    private void OnGUI()
    {
        if(!enabledProbe)return;
        float s=RoomReadableUi.Scale;
        float height=Screen.height-152*s,width=height*(1118f/1407f);
        float x=Screen.width*.5f+Mathf.Sin(Time.unscaledTime*3)*width*.16f;
        Event.current.mousePosition=new Vector2(x,58*s+height*.946f);
        typeof(DemoDirector).GetMethod("OnGUI",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(DemoDirector.Instance,null);
    }
}
