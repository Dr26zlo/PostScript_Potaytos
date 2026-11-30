using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

[InitializeOnLoad]
public static class MapPoseQa
{
    static readonly BindingFlags P=BindingFlags.Instance|BindingFlags.NonPublic;
    static DemoDirector d;static Guest guest;static int phase,actorIndex;static double next,start;
    static readonly string[] actors={"conductor","doors","letter","duck","burial"};
    static readonly List<string> report=new List<string>();
    static string Output=>"/tmp/postscript-map-poses";
    static MapPoseQa(){EditorApplication.update+=Tick;}
    public static void Run()
    {
        Directory.CreateDirectory(Output);Environment.SetEnvironmentVariable("POSTCRIPT_QA","1");Environment.SetEnvironmentVariable("POSTCRIPT_CONTENT_PATH","/tmp/no-map-pose-config.json");
        typeof(DemoQa).GetMethod("SetView",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{1600,900});
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");Application.runInBackground=true;
        SessionState.SetBool("MapPoseQa",true);EditorApplication.EnterPlaymode();
    }
    static object Get(object o,string n)=>o.GetType().GetField(n,P).GetValue(o);
    static void Set(object o,string n,object v)=>o.GetType().GetField(n,P).SetValue(o,v);
    static object Call(object o,string n,params object[] a)=>o.GetType().GetMethod(n,P).Invoke(o,a);
    static void Mode(string m)=>typeof(DemoDirector).GetProperty("Mode").GetSetMethod(true).Invoke(d,new object[]{m});
    static void Check(bool ok,string msg){if(!ok)throw new Exception(msg);report.Add(msg);}
    static void Shot(string name){ScreenCapture.CaptureScreenshot(Path.Combine(Output,name+".png"));next=EditorApplication.timeSinceStartup+.4;}
    static void Clear(){Set(d,"afterDialogue",null);Object.FindObjectOfType<DialogueRunner>().EndDialogue();}
    static void Tick()
    {
        if(!SessionState.GetBool("MapPoseQa",false)||!EditorApplication.isPlaying)return;
        EditorApplication.QueuePlayerLoopUpdate();
        try
        {
            if(start==0)start=EditorApplication.timeSinceStartup;if(EditorApplication.timeSinceStartup-start>180)throw new Exception("Timeout "+phase);
            d=DemoDirector.Instance;if(d==null||Time.frameCount<20||EditorApplication.timeSinceStartup<next)return;
            switch(phase++)
            {
                case 0:
                    Check(d.ConfigurationError==null,"Campaign validates with revised lantern route");Mode("room");d.GetComponent<CameraMovement>().enabled=true;
                    Call(d,"GrantFlag","lantern_map");d.OpenMap();next=EditorApplication.timeSinceStartup+.5;return;
                case 1:
                    Check((int)Get(d,"revealingSite")==-1,"Map initially reveals no client landmarks");Shot("01-roads-only");return;
                case 2:
                    d.CloseJournal();((Dictionary<string,string>)Get(d,"results"))["lantern"]="precise";d.OpenMap();next=EditorApplication.timeSinceStartup+2;return;
                case 3:
                    Check((int)Get(d,"revealingSite")==0&&!(bool)Call(d,"MapRevealed",0),"Bridge reveal plays visibly after lantern order");Shot("02-bridge-revealing");return;
                case 4:
                    next=EditorApplication.timeSinceStartup+4.5;return;
                case 5:
                    Check((bool)Call(d,"MapRevealed",0),"Finished reveal is persisted in campaign flags");d.CloseJournal();d.OpenMap();next=EditorApplication.timeSinceStartup+.5;return;
                case 6:
                    Check((int)Get(d,"revealingSite")==-1,"Reopening does not repeat already completed reveal");Shot("03-bridge-revealed");return;
                case 7:
                    d.CloseJournal();var results=(Dictionary<string,string>)Get(d,"results");foreach(var id in new[]{"conductor","doors","letter","duck","burial"})results[id]="typo";
                    d.OpenMap();next=EditorApplication.timeSinceStartup+.3;return;
                case 8:
                    Check((int)Get(d,"revealingSite")==1,"Pending locations queue in client order even after an unsuccessful order");
                    for(int i=0;i<6;i++)Call(d,"GrantFlag","map_revealed_"+new[]{"lantern","conductor","doors","letter","duck","burial"}[i]);Set(d,"revealingSite",-1);Shot("04-full-map");return;
                case 9:
                    d.CloseJournal();Clear();Mode("room");guest=Object.Instantiate(Resources.Load<GameObject>("Demo/Client")).GetComponent<Guest>();Call(d,"ConfigureOrder",guest,d.Content.orders.First(o=>o.id==actors[actorIndex]));
                    var pose=guest.GetComponent<DialoguePortraits>();pose.OnLine("Не помню. Помогите разобраться?",guest.name);next=EditorApplication.timeSinceStartup+.5;return;
                case 10:
                    var portrait=guest.GetComponent<DialoguePortraits>();Check((string)Get(portrait,"currentKey")!="neutral",actors[actorIndex]+" switches to its new conversational pose");
                    Check(guest.GetComponent<SpriteRenderer>().bounds.size.y<12,actors[actorIndex]+" pose scale stays bounded");Shot("05-"+actors[actorIndex]+"-question");return;
                case 11:
                    var component=guest.GetComponent<DialoguePortraits>();component.OnLine("Спасибо, теперь помню. Семён!",guest.name);next=EditorApplication.timeSinceStartup+.5;return;
                case 12:
                    Shot("06-"+actors[actorIndex]+"-response");return;
                case 13:
                    Object.DestroyImmediate(guest.gameObject);Set(d,"guest",null);Set(d,"order",null);actorIndex++;
                    if(actorIndex<actors.Length){phase=9;return;}
                    Check(Shader.Find("PostScriptum/City Map Reveal")!=null,"Reveal shader is available");
                    File.WriteAllText(Path.Combine(Output,"report.txt"),"PASS\n"+string.Join("\n",report));SessionState.SetBool("MapPoseQa",false);EditorApplication.Exit(0);return;
            }
        }
        catch(Exception e){File.WriteAllText(Path.Combine(Output,"report.txt"),"FAIL\n"+e+"\n"+string.Join("\n",report));SessionState.SetBool("MapPoseQa",false);EditorApplication.Exit(1);}
    }
}
