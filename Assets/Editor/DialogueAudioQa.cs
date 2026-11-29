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
public static class DialogueAudioQa
{
    const BindingFlags P=BindingFlags.Instance|BindingFlags.NonPublic;
    static int phase;static double until,start;static DemoDirector d;static Guest guest;static DialogueRunner dialogue;
    static readonly List<string> report=new List<string>();
    static string Output=>Path.Combine(Path.GetTempPath(),"postscript-dialogue-audio-nov29");
    static DialogueAudioQa(){EditorApplication.update+=Tick;}
    public static void Run()
    {
        Directory.CreateDirectory(Output);Environment.SetEnvironmentVariable("POSTCRIPT_QA","1");Environment.SetEnvironmentVariable("POSTCRIPT_CONTENT_PATH","/tmp/no-polish-config.json");
        typeof(DemoQa).GetMethod("SetView",BindingFlags.NonPublic|BindingFlags.Static).Invoke(null,new object[]{1600,900});
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");EditorWindow.GetWindow(typeof(Editor).Assembly.GetType("UnityEditor.GameView")).Focus();
        Application.runInBackground=true;SessionState.SetBool("DialogueAudioQa",true);EditorApplication.EnterPlaymode();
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
        if(!SessionState.GetBool("DialogueAudioQa",false)||!EditorApplication.isPlaying)return;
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
        catch(Exception e){File.WriteAllText(Path.Combine(Output,"report.txt"),"FAIL phase "+phase+"\n"+e+"\n"+string.Join("\n",report));SessionState.SetBool("DialogueAudioQa",false);EditorApplication.Exit(1);}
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
        switch(phase++)
        {
            case 0:
                Check(d.ConfigurationError==null,"Campaign including nested dialogue questions validates");
                Check(Resources.Load<AudioClip>("RoomAudio/UiClick")!=null&&Resources.Load<AudioClip>("RoomAudio/DialogueLetter")!=null,"New click and original letter audio clips import");
                Mode("room");d.GetComponent<CameraMovement>().enabled=true;
                guest=Object.Instantiate(Resources.Load<GameObject>("Demo/Client")).GetComponent<Guest>();Call(d,"ConfigureOrder",guest,d.Content.orders.First(o=>o.id=="duck"));guest.Interact();until=EditorApplication.timeSinceStartup+.45;return;
            case 1:
                Check(heardLetter,"Letters make quiet cadence-limited sound during live dialogue");FinishSpeech();
                Check(dialogue.choicesContainer.GetComponentsInChildren<Text>().All(t=>t.color==RoomReadableUi.Ink),"Dialogue choices use dark ink again");
                Choose("Что это за выписка?");Check(((AudioSource)typeof(UiClickAudio).GetField("source",BindingFlags.NonPublic|BindingFlags.Static).GetValue(null)).isPlaying,"Actual dialogue button plays supplied click");FinishSpeech();until=EditorApplication.timeSinceStartup+.2;return;
            case 2:
                var first=(DialogueObject)Get(dialogue,"currentNode");Check(first.choices.Count==2&&first.choices.Any(c=>c.choiceText=="Ищем имя напарника?")&&first.choices.Any(c=>c.choiceText=="Почему она секретная?"),"First Krjak branch has both requested follow-ups");
                Shot("01-krjak-followups");return;
            case 3:
                Choose("Почему она секретная?");FinishSpeech();Choose("Что вы о нём помните?");FinishSpeech();
                var next=(DialogueObject)Get(dialogue,"currentNode");Check(next.choices.Count==2&&next.choices.Any(c=>c.choiceText=="Посмотреть ваши воспоминания?"),"Second Krjak branch leads to memories");
                Choose("Посмотреть ваши воспоминания?");Check(d.Mode=="room"&&dialogue.IsDialogueActive,"Krjak answers before memories open");FinishSpeech();return;
            case 4:
                Check(d.GetComponent<DemoMemoryView>().IsOpen&&d.Mode=="memory","Requested follow-up opens Krjak memory puzzle");
                d.GetComponent<DemoMemoryView>().Close();Clear();Object.DestroyImmediate(guest.gameObject);Set(d,"guest",null);Set(d,"order",null);Mode("room");
                guest=Object.Instantiate(Resources.Load<GameObject>("Demo/Client")).GetComponent<Guest>();Call(d,"ConfigureOrder",guest,d.Content.orders.First(o=>o.id=="lantern"));guest.Interact();FinishSpeech();
                Check(!d.HasMap,"Lantern map is not granted by the introductory greeting");Choose("Где вы его потеряли?");Check(!d.HasMap,"Map remains hidden while keeper says he is giving it");FinishSpeech();Check(d.HasMap,"Map is acquired after the requested handover reply");until=EditorApplication.timeSinceStartup+.7;return;
            case 5:
                var settings=Object.FindObjectOfType<RoomSettingsUI>();var map=(RectTransform)Get(settings,"mapRect");
                Check(map.GetComponent<Image>().sprite!=null&&map.GetComponent<Image>().color.a>0,"Acquired map has visible icon artwork");
                Check(map.gameObject.activeSelf&&Mathf.Abs(map.anchoredPosition.y+70)<.1f,"Newly acquired map icon slides into place");
                Shot("02-restored-light-buttons");return;
            case 6:
                var settings2=Object.FindObjectOfType<RoomSettingsUI>();((RectTransform)Get(settings2,"gearRect")).GetComponent<Button>().onClick.Invoke();until=EditorApplication.timeSinceStartup+.05;return;
            case 7:
                var source=(AudioSource)typeof(UiClickAudio).GetField("source",BindingFlags.NonPublic|BindingFlags.Static).GetValue(null);
                Check(RoomSettingsUI.IsOpen&&AudioListener.pause&&source.ignoreListenerPause&&source.isPlaying,"Settings click remains audible while game audio is paused");
                Object.FindObjectOfType<RoomSettingsUI>().Close();
                Check(d.Content.orders.First(o=>o.id=="doors").intro[0]=="Доброй ночи. В одном из домов мне дверь рассказала невозможное. Поможете разобраться?","Keeper uses the requested clear introduction");
                File.WriteAllText(Path.Combine(Output,"report.txt"),"PASS\n"+string.Join("\n",report));SessionState.SetBool("DialogueAudioQa",false);EditorApplication.Exit(0);return;
        }
    }
}
