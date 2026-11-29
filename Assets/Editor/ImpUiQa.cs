// Run ImpUiQa.Run only in an isolated Unity editor copy; it exits that editor and uses temporary saves.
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
public static class ImpUiQa
{
    static readonly BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    static int phase;static double until,start;static string fatal;
    static DemoDirector d;static DialogueRunner dialogue;static Guest guest;
    static TypewriterStation machine;static TypewriterZoomArea zoom;static TaskCycle cycle;static Transform imp;
    static Vector3 machineRest,shakeStart;static ImpDisturbance effect;
    static bool sawContract;static float maximumSwing,maximumPropShift;static int flickers;static bool? lastLight;
    static readonly List<string> report=new List<string>();
    static string Output=>Path.Combine(Path.GetTempPath(),"postscript-room-sound-polish");
    static ImpUiQa(){EditorApplication.update+=Tick;Application.logMessageReceived+=(m,t,type)=>{if(type==LogType.Error||type==LogType.Exception)fatal=m+"\n"+t;};}
    public static void Run()
    {
        Directory.CreateDirectory(Output);Environment.SetEnvironmentVariable("POSTCRIPT_QA","1");Environment.SetEnvironmentVariable("POSTCRIPT_CONTENT_PATH","/tmp/imp-ui-no-config.json");
        typeof(DemoQa).GetMethod("SetView",BindingFlags.NonPublic|BindingFlags.Static).Invoke(null,new object[]{1600,900});
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");EditorWindow.GetWindow(typeof(Editor).Assembly.GetType("UnityEditor.GameView")).Focus();
        Application.runInBackground=true;PlayerSettings.runInBackground=true;SessionState.SetBool("ImpUiQa",true);EditorApplication.EnterPlaymode();
    }
    static object Get(object o,string n)=>o.GetType().GetField(n,Private).GetValue(o);
    static void Set(object o,string n,object v)=>o.GetType().GetField(n,Private).SetValue(o,v);
    static object Call(object o,string n,params object[] args)=>o.GetType().GetMethod(n,Private).Invoke(o,args);
    static void Mode(string value)=>typeof(DemoDirector).GetProperty("Mode").GetSetMethod(true).Invoke(d,new object[]{value});
    static void Flag(string name)=>Call(d,"GrantFlag",name);
    static void Clear(){Set(d,"afterDialogue",null);dialogue.EndDialogue();}
    static void Check(bool value,string message){if(!value)throw new Exception(message);report.Add(message);}
    static void Shot(string name){ScreenCapture.CaptureScreenshot(Path.Combine(Output,name+".png"));until=EditorApplication.timeSinceStartup+.4;}
    static void Tick()
    {
        if(!SessionState.GetBool("ImpUiQa",false)||!EditorApplication.isPlaying)return;
        EditorApplication.QueuePlayerLoopUpdate();
        try
        {
            if(fatal!=null)throw new Exception(fatal);if(start==0)start=EditorApplication.timeSinceStartup;
            if(EditorApplication.timeSinceStartup-start>220)throw new Exception("Timed out phase "+phase);
            d=DemoDirector.Instance;if(d==null||Time.frameCount<25||EditorApplication.timeSinceStartup<until)return;
            dialogue=Object.FindObjectOfType<DialogueRunner>();machine=Object.FindObjectOfType<TypewriterStation>();cycle=Object.FindObjectOfType<TaskCycle>();imp=(Transform)Get(d,"imp");
            if(effect!=null&&effect.IsPlaying)
            {
                var roomLamp=Object.FindObjectOfType<RoomLamp>();
                if(lastLight.HasValue&&lastLight.Value!=roomLamp.IsOn)flickers++;lastLight=roomLamp.IsOn;
                if((bool)Get(roomLamp,"disturbing"))
                {
                    var fixture=(SpriteRenderer)Get(roomLamp,"lamp");
                    maximumSwing=Mathf.Max(maximumSwing,Quaternion.Angle((Quaternion)Get(roomLamp,"fixtureRotation"),fixture.transform.localRotation));
                }
                maximumPropShift=Mathf.Max(maximumPropShift,Vector3.Distance(machineRest,machine.transform.localPosition));
            }
            Advance();
        }
        catch(Exception e){File.WriteAllText(Path.Combine(Output,"report.txt"),"FAIL phase "+phase+"\n"+e+"\n"+string.Join("\n",report));SessionState.SetBool("ImpUiQa",false);EditorApplication.Exit(1);}
    }
    static void Advance()
    {
        switch(phase++)
        {
            case 0:
                Check(d.ConfigurationError==null,"Campaign validates");
                Check(!d.HasMap,"Map is unavailable before the lantern keeper gives it");
                Check(Resources.Load<AudioClip>("PhoneAudio/ImpStatic").length<3.05f,"Supplied phone noise is cut before the keypad tones");
                Check(Resources.Load<AudioClip>("RoomAudio/Thunder")!=null&&Resources.Load<AudioClip>("RoomAudio/UvIgnite")!=null,"User thunder and ignition clips import");
                Check(GameUiArt.Load("start").width==2172,"Production UI keeps original full resolution");
                Check(Resources.Load<AudioClip>("RoomStations/OpenStation")!=null,"Supplied station-opening sound imported");
                Check(Resources.Load<AudioClip>("PhoneAudio/ImpStatic")!=null,"Pure noise clip imported");
                Check(d.Content.orders.All(o=>o.questions.All(q=>q.label!="Вернуться к комнате")),"Return-to-room is not a dialogue question");
                Shot("01-start-screen");return;
            case 1:
                Mode("room");d.GetComponent<CameraMovement>().enabled=true;
                var results=(Dictionary<string,string>)Get(d,"results");
                foreach(var pair in new[]{"lantern=precise","conductor=bridge","doors=preserve","letter=restored","duck=both"})
                {var parts=pair.Split('=');results[parts[0]]=parts[1];}
                Flag("lantern_place_0");
                foreach(var visit in d.Content.orders.Where(o=>!string.IsNullOrEmpty(o.reward)))
                {var item=(GameObject)Call(d,"FindReward",visit.reward);if(item!=null)item.SetActive(true);}
                Check(((Texture2D)Get(Object.FindObjectOfType<GameCursor>(),"cursor")).width==32,"Cursor is reduced to 32 pixels");
                Check(Object.FindObjectsOfType<DemoReward>().Any(r=>r.Key=="theatre_ticket")&&Object.FindObjectsOfType<DemoReward>().Any(r=>r.Key=="old_boot"),"Ticket and boot use the room inspection interaction");
                Check(Object.FindObjectsOfType<DemoReward>().First(r=>r.Key=="theatre_ticket").Description.Length>20,"Room ticket has its own description");
                d.OpenJournal();
                Check(((AudioSource)Get(d,"boardPaperAudio")).isPlaying,"Opening board plays quiet assigned sound");d.CloseJournal();
                d.OpenShelves();until=EditorApplication.timeSinceStartup+.6;return;
            case 2:
                Shot("02a-new-room-reward-positions");
                Check(d.Mode=="shelves"&&((IList)Get(d.GetComponent<CollectedShelfView>(),"rewards")).Count==5,"Shelf screen contains the five earned rewards");
                Shot("02-gallery-first");phase=32;return;
            case 3:
                d.GetComponent<CollectedShelfView>().Close();
                guest=Object.Instantiate(Resources.Load<GameObject>("Demo/Client")).GetComponent<Guest>();Call(d,"ConfigureOrder",guest,d.Content.orders.First(o=>o.id=="lantern"));Flag("lantern_met");
                guest.Interact();
                var node=(DialogueObject)Get(dialogue,"currentNode");Check(node.choices.All(x=>x.choiceText!="Вернуться к комнате"),"Client menu has no return-to-room choice");
                ((HashSet<string>)Get(d,"flags")).Remove("lantern_map");
                Clear();Call(d,"AnswerQuestion",d.Content.orders.First(o=>o.id=="lantern").questions.First(q=>q.id=="lost"));
                Check(!d.HasMap,"Map remains hidden during the handover sentence");
                dialogue.OnScreenClicked();dialogue.OnScreenClicked();Check(d.HasMap,"Map unlocks after the handover sentence");
                Clear();d.GetComponent<CameraMovement>().ResetZoom();guest.SetExpectedText("Пропал колокольчик\nПервый фонарь к мосту\nЗнак четырнадцать",true);machine.TakeOrder(guest);
                zoom=Object.FindObjectOfType<TypewriterZoomArea>();zoom.EnterTypewriterMode();until=EditorApplication.timeSinceStartup+1.2;return;
            case 4:
                Check(zoom.CanType,"Typewriter still focuses and accepts its mouse controls");
                Shot("03-typewriter-ui");return;
            case 5:
                zoom.ExitTypewriterMode();machine.ReleaseOrder(guest);Object.DestroyImmediate(guest.gameObject);guest=null;
                Set(d,"guest",null);Set(d,"order",null);Set(d,"selected",null);Clear();Mode("room");
                Flag("uv_flashlight");Set(d,"flashlightOn",true);Call(d,"InspectDocument","daughter_letter",null);until=EditorApplication.timeSinceStartup+.5;return;
            case 6:
                Shot("04-reading-no-switch");return;
            case 7:
                d.CloseJournal();machineRest=machine.transform.localPosition;
                d.StartCoroutine((IEnumerator)Call(d,"NewImpScene",false));return;
            case 8:
                if(!cycle.Door.IsWaiting){phase--;return;}
                Check(!imp.gameObject.activeSelf,"No Imp during initial door knock");cycle.Door.OpenForWaitingGuest();until=EditorApplication.timeSinceStartup+.2;return;
            case 9:
                Check(((GameObject)Get(cycle.Door,"openDoor")).activeSelf&&!imp.gameObject.activeSelf,"Door opens to an empty corridor");
                Check(!(bool)Get(d.GetComponent<CameraMovement>(),"dialogueOverview"),"Empty doorway leaves mouse camera movement free");
                Check((bool)Get(d,"impTension")&&((AudioSource)Get(d,"backgroundScore")).volume>.16f,"Empty doorway raises the tense soundtrack");Shot("05-empty-door");return;
            case 10:
                if(!cycle.Phone.IsRinging){phase--;return;}
                Check(!((GameObject)Get(cycle.Door,"openDoor")).activeSelf&&!imp.gameObject.activeSelf,"Door closes before phone rings, Imp still absent");
                cycle.Phone.Answer();Check(cycle.Phone.IsTalking&&!dialogue.IsDialogueActive&&d.Mode=="phone_noise","Answering starts static without dialogue");until=EditorApplication.timeSinceStartup+.4;return;
            case 11:
                Shot("06-phone-static");return;
            case 12:
                if(!imp.gameObject.activeSelf||!dialogue.IsDialogueActive){phase--;return;}
                Check(!cycle.Phone.IsTalking,"Imp appears only after static call ends");Shot("07-imp-dialogue");return;
            case 13:
                if(!(bool)Get(d,"sequenceDone"))
                {
                    if(d.Mode=="document")
                    {
                        Check((string)Get(d,"inspected")=="contract_signature","First Imp offers the board contract bearing the signature");
                        sawContract=true;Shot("07b-signature-contract");d.CloseJournal();phase--;return;
                    }
                    if(dialogue.IsDialogueActive)
                    {
                        if((bool)Get(dialogue,"revealing"))dialogue.OnScreenClicked();
                        else {var current=(DialogueObject)Get(dialogue,"currentNode");if(current.choices.Count>0)current.choices[0].action();else dialogue.OnScreenClicked();}
                    }
                    phase--;return;
                }
                Check(sawContract,"First encounter cannot skip the signature contract");return;
            case 14:
                effect=d.GetComponent<ImpDisturbance>();if(effect==null||!effect.IsPlaying){phase--;return;}
                shakeStart=Camera.main.transform.position;until=EditorApplication.timeSinceStartup+1;return;
            case 15:
                Check(effect.IsPlaying&&d.Mode=="imp_event","Room disturbance follows dialogue");
                var thunder=(AudioSource)Get(d.GetComponent<RoomStorm>(),"audioSource");Check(thunder.isPlaying&&thunder.volume>.8f,"Disturbance begins with louder synchronized thunder");
                Check(Vector3.Distance(shakeStart,Camera.main.transform.position)>.01f,"Camera shakes during disturbance");Shot("08-room-disturbance");return;
            case 16:
                if(effect.BlackAlpha<.99f){phase--;return;}
                Check(!imp.gameObject.activeSelf&&!Object.FindObjectOfType<RoomLamp>().IsOn,"Imp and lamp disappear during hard black frame");
                Check(Object.FindObjectsOfType<AudioSource>().All(a=>!a.isPlaying),"Black frame cuts all scene audio and stays silent");Shot("09-black-frame");return;
            case 17:
                if(effect.IsPlaying||d.Mode!="room"){phase--;return;}
                Check(Mathf.Abs(((AudioSource)Get(d,"backgroundScore")).volume-.16f)<.001f,"Normal score level returns after the long audio fade");
                Check(d.Flags.Contains("lamp_broken")&&!Object.FindObjectOfType<RoomLamp>().IsOn&&!imp.gameObject.activeSelf,"Fade returns to room with broken lamp and no Imp");
                Check(Vector3.Distance(machineRest,machine.transform.localPosition)<.001f,"Props restored after shaking");
                Check(((AudioSource)Get(d,"backgroundScore")).isPlaying&&!((bool)Get(d,"impTension")),"Normal background music returns after waking without Imp tension");
                Check(Quaternion.Angle(Camera.main.transform.rotation,Quaternion.identity)<.01f,"Camera shake rotation fully restored");
                Check(maximumSwing>6&&flickers>=6&&maximumPropShift>.01f,"Lamp visibly swings and flickers while props shake");Shot("10-after-imp");return;
            case 18:
                Call(Object.FindObjectOfType<RoomLamp>(),"Toggle");until=EditorApplication.timeSinceStartup+.04;return;
            case 19:
                Check((bool)Get(Object.FindObjectOfType<RoomLamp>(),"retrying"),"Broken lamp attempts to relight");until=EditorApplication.timeSinceStartup+1.6;return;
            case 20:
                Check(!Object.FindObjectOfType<RoomLamp>().IsOn&&!(bool)Get(Object.FindObjectOfType<RoomLamp>(),"retrying"),"Broken lamp flickers and ends switched off");
                d.GetComponent<RoomStorm>().Strike(true);Check(((UnityEngine.Rendering.Universal.Light2D)Get(d.GetComponent<RoomStorm>(),"lightning")).intensity>3,"Thunder starts with a bright window flash");
                Shot("11-lightning");until=EditorApplication.timeSinceStartup+.8;return;
            case 21:
                Check(((UnityEngine.Rendering.Universal.Light2D)Get(d.GetComponent<RoomStorm>(),"lightning")).intensity==0,"Lightning returns to normal window illumination");
                guest=Object.Instantiate(Resources.Load<GameObject>("Demo/Client")).GetComponent<Guest>();Call(d,"ConfigureOrder",guest,d.Content.orders.First(o=>o.id=="conductor"));
                Call(guest,"PrepareArrival",null,cycle.Door);guest.gameObject.SetActive(true);until=EditorApplication.timeSinceStartup+.2;return;
            case 22:
                if(!cycle.Door.IsWaiting){phase--;return;}
                Check(guest.IsFlying,"Conductor uses flight entrance");cycle.Door.OpenForWaitingGuest();until=EditorApplication.timeSinceStartup+.12;return;
            case 23:
                var r=guest.GetComponent<SpriteRenderer>();
                var centre=(Vector3)cycle.Door.GetType().GetProperty("Centre",Private).GetValue(cycle.Door);
                Check(Mathf.Abs(r.bounds.center.y-centre.y)<1,"Conductor enters through the centre of the door");
                Check(guest.GetComponentsInChildren<Transform>().Count(t=>t.name.StartsWith("Плечевой шарнир"))==4,"Four animated wings have shoulder pivots");Shot("12-flying-conductor");until=EditorApplication.timeSinceStartup+1.5;return;
            case 24:
                guest.Interact();until=EditorApplication.timeSinceStartup+1.8;return;
            case 25:
                Check(guest.GetComponents<AudioSource>().Any(a=>a.clip!=null&&a.clip.name=="ConductorBuzz"&&a.isPlaying&&a.loop),"Conductor buzzing keeps looping while she remains in the room");Shot("13-new-dialogue-ui");return;
            case 26:
                Clear();Object.DestroyImmediate(guest.gameObject);Set(d,"guest",null);Set(d,"order",null);Mode("room");
                d.StartCoroutine((IEnumerator)Call(d,"NewImpScene",true));return;
            case 27:
                if(!cycle.Door.IsWaiting){phase--;return;}cycle.Door.OpenForWaitingGuest();return;
            case 28:
                if(d.Mode=="document")
                {
                    Check((string)Get(d,"inspected")=="contract_end","Second Imp opens the term-ending clause after the conversation");Shot("14-final-contract");d.CloseJournal();return;
                }
                if(dialogue.IsDialogueActive){if((bool)Get(dialogue,"revealing"))dialogue.OnScreenClicked();else dialogue.OnScreenClicked();}
                phase--;return;
            case 29:
                if(imp.gameObject.activeSelf){phase--;return;}
                d.StartCoroutine((IEnumerator)Call(d,"EndShift"));until=EditorApplication.timeSinceStartup+3;return;
            case 30:
                Check(d.Mode=="ending"&&(float)Get(d,"finalFade")==1,"Demo fades to black automatically without an end-shift button");Shot("15-finale");return;
            case 32:
                Check(d.GetComponent<CollectedShelfView>().Navigate(1),"Gallery accepts navigation to another earned reward");until=EditorApplication.timeSinceStartup+.65;phase=34;return;
            case 34:
                Check(d.GetComponent<CollectedShelfView>().SelectedIndex==1,"Gallery slide reaches the next reward");Shot("02b-gallery-next");phase=35;return;
            case 35:
                d.GetComponent<CollectedShelfView>().Navigate(-1);until=EditorApplication.timeSinceStartup+.65;phase=36;return;
            case 36:
                Check(d.GetComponent<CollectedShelfView>().SelectedIndex==0&&!d.GetComponent<CollectedShelfView>().Navigate(-1),"First gallery page rejects unavailable items");
                Check(Time.unscaledTime-(float)Get(d.GetComponent<CollectedShelfView>(),"shakeLeft")<.1f,"Unavailable arrow gives a short shake");phase=3;return;
            case 31:
                File.WriteAllText(Path.Combine(Output,"report.txt"),"PASS\n"+string.Join("\n",report));SessionState.SetBool("ImpUiQa",false);EditorApplication.Exit(0);return;
        }
    }
}
