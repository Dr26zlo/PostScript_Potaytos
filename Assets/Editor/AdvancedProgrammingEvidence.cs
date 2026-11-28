using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

// This harness drives the same public interactions as the mouse UI.
// It runs in an isolated editor, with temporary saves and external configuration.
[InitializeOnLoad]
public static class AdvancedProgrammingEvidence
{
    private static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static string variant, directory, configuration, printText, fatal;
    private static int stage, frame, symbol;
    private static double due, nextFrame, deadline;
    private static string caption = "";
    private static Guest guest;
    private static DemoDirector director;
    private static DialogueRunner dialogue;
    private static TypewriterStation machine;
    private static TypewriterZoomArea zoom;
    private static bool checksDone;
    private static string Root => Path.GetFullPath(Path.Combine(Application.dataPath, "../Tools/ProgrammingEvidence"));

    static AdvancedProgrammingEvidence()
    {
        EditorApplication.update += Tick;
        Application.logMessageReceived += (message, trace, type) =>
        {
            if (type == LogType.Error || type == LogType.Exception) fatal = message + "\n" + trace;
        };
    }

    [MenuItem("Postcript/Programming/Record central cycle")]
    public static void MainCycle() { Run("main"); }
    [MenuItem("Postcript/Programming/Record data expansion")]
    public static void Expansion() { Run("extension"); }
    [MenuItem("Postcript/Programming/Record configuration failure")]
    public static void InvalidConfiguration() { Run("invalid"); }
    public static void RunFromCommandLine() { Run(Environment.GetEnvironmentVariable("POSTCRIPT_EVIDENCE") ?? "main"); }

    private static void Run(string mode)
    {
        Environment.SetEnvironmentVariable("POSTCRIPT_EVIDENCE", mode);
        Environment.SetEnvironmentVariable("POSTCRIPT_QA", "1");
        string path = Path.Combine(Path.GetTempPath(), "postscript-evidence-" + mode);
        Directory.CreateDirectory(path);
        string config = Path.Combine(path, "Content.json");
        File.Copy(Path.Combine(Root, mode == "extension" ? "01_after.json" : "00_before.json"), config, true);
        Environment.SetEnvironmentVariable("POSTCRIPT_CONTENT_PATH", config);
        var setView = typeof(DemoQa).GetMethod("SetView", BindingFlags.Static | BindingFlags.NonPublic);
        setView.Invoke(null, new object[] { 1280, 720 });
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        EditorWindow.GetWindow(typeof(Editor).Assembly.GetType("UnityEditor.GameView")).Focus();
        PlayerSettings.runInBackground = true;
        Application.runInBackground = true;
        SessionState.SetBool("AdvancedEvidence", true);
        EditorApplication.EnterPlaymode();
    }

    private static object Get(object instance, string name) => instance.GetType().GetField(name, Private).GetValue(instance);
    private static object Call(object instance, string method, params object[] values) =>
        instance.GetType().GetMethod(method, Private).Invoke(instance, values);
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    private static void ConfigurationChecks()
    {
        string json = File.ReadAllText(Path.Combine(Root, "00_before.json"));
        Check(CampaignConfiguration.TryParse(json, out var content, out var error), error);
        Check(!CampaignConfiguration.TryParse("{", out _, out _), "Malformed JSON was accepted");
        var invalid = JsonUtility.FromJson<DemoContent>(json);
        invalid.flow[2] = "missing_order";
        Check(!CampaignConfiguration.TryParse(JsonUtility.ToJson(invalid), out _, out error) && error.Contains("flow[2]"),
            "Unknown flow reference check failed: "+error);
        invalid = JsonUtility.FromJson<DemoContent>(json);
        invalid.orders[1].id = invalid.orders[0].id;
        Check(!CampaignConfiguration.TryParse(JsonUtility.ToJson(invalid), out _, out _), "Duplicate order id was accepted");
        invalid = JsonUtility.FromJson<DemoContent>(json);
        invalid.orders[0].options[0].document = "missing_document";
        Check(!CampaignConfiguration.TryParse(JsonUtility.ToJson(invalid), out _, out _), "Broken document reference was accepted");
        invalid = JsonUtility.FromJson<DemoContent>(json);
        invalid.orders[0].questions = null;
        Check(CampaignConfiguration.TryParse(JsonUtility.ToJson(invalid), out var optional, out error) &&
            optional.orders[0].questions != null, "Optional questions array was not normalized");
        string savePath = Path.Combine(directory, "save-check.json");
        var save = new DemoSave { step=2, beat="lantern", flags=new[]{"tutorial_board_done"}, results=new[]{"lantern=precise"}, errors=Array.Empty<DemoDocument>() };
        CampaignSaveStore.Write(savePath, save);
        CampaignSaveStore.Write(savePath, save);
        File.WriteAllText(savePath, "{broken");
        Check(CampaignSaveStore.Load(savePath, content).beat=="lantern", "Backup recovery failed");
        File.Delete(savePath + ".bak");
        bool rejected=false;
        try { CampaignSaveStore.Load(savePath, content); } catch(FormatException) { rejected=true; }
        Check(rejected, "Broken save was adopted");
        save.step=200;save.beat="missing_step";
        CampaignSaveStore.Write(savePath, save);
        rejected=false;
        try { CampaignSaveStore.Load(savePath, content); } catch(FormatException) { rejected=true; }
        Check(rejected, "Unknown save beat was adopted");
        File.WriteAllText(Path.Combine(directory,"checks.txt"),
            "PASS malformed JSON; unknown flow reference; duplicate order; missing paper; atomic save replacement; backup recovery; rejected corrupt save; rejected unknown saved beat.\n");
    }

    private static void SetCaption(string value)
    {
        caption = value;
        File.AppendAllText(Path.Combine(directory,"timeline.txt"), frame / 5f + " " + value + "\n");
        var overlay=director.GetComponent<EvidenceCaption>();
        if(overlay==null)overlay=director.gameObject.AddComponent<EvidenceCaption>();
        overlay.Caption=value;
    }

    private static void Tick()
    {
        if (!SessionState.GetBool("AdvancedEvidence",false) || !EditorApplication.isPlaying || EditorApplication.isCompiling) return;
        EditorApplication.QueuePlayerLoopUpdate();
        try { Advance(); }
        catch (Exception exception)
        {
            string output=directory??Path.Combine(Path.GetTempPath(),"postscript-evidence-failed");
            Directory.CreateDirectory(output);
            File.WriteAllText(Path.Combine(output,"FAIL.txt"),exception.ToString());
            SessionState.SetBool("AdvancedEvidence",false);
            EditorApplication.Exit(1);
        }
    }

    private static bool Choose(string contains)
    {
        var node=(DialogueObject)Get(dialogue,"currentNode");
        if(!dialogue.IsDialogueActive)return false;
        if((bool)Get(dialogue,"revealing")){dialogue.OnScreenClicked();return false;}
        var choice=node.choices.FirstOrDefault(x=>x.choiceText.Contains(contains));
        if(choice==null)
        {
            if(node.choices.Count==0)dialogue.OnScreenClicked();
            return false;
        }
        Call(dialogue,"OnChoiceClicked",choice);
        return true;
    }

    private static void Advance()
    {
        director=DemoDirector.Instance;
        if(director==null||Time.frameCount<15)return;
        double now=EditorApplication.timeSinceStartup;
        if(!checksDone)
        {
            variant=Environment.GetEnvironmentVariable("POSTCRIPT_EVIDENCE");
            directory=Path.Combine(Path.GetTempPath(),"postscript-evidence-"+variant);
            configuration=Environment.GetEnvironmentVariable("POSTCRIPT_CONTENT_PATH");
            deadline=now+150;
            ConfigurationChecks();
            Check(string.IsNullOrEmpty(director.ConfigurationError),director.ConfigurationError);
            dialogue=Object.FindObjectOfType<DialogueRunner>();
            machine=Object.FindObjectOfType<TypewriterStation>();
            zoom=machine.GetComponentInChildren<TypewriterZoomArea>();
            checksDone=true;
            director.gameObject.AddComponent<EvidenceCaption>();
        }
        if(fatal!=null)throw new Exception(fatal);
        Check(now<deadline,"Evidence timed out at "+stage+" "+caption);
        if(now>=nextFrame)
        {
            ScreenCapture.CaptureScreenshot(Path.Combine(directory,"frame-"+frame.ToString("D5")+".png"));
            frame++;
            nextFrame=now+.2;
        }
        if(now<due)return;
        due=now+.65;

        if(variant=="invalid")
        {
            if(stage==0)
            {
                var original=director.Content;
                File.Copy(Path.Combine(Root,"02_invalid.json"),configuration,true);
                Check(!director.ReloadConfiguration(),"Invalid candidate adopted");
                Check(ReferenceEquals(original,director.Content),"Invalid candidate destroyed valid content");
                Check(!Object.FindObjectOfType<TaskCycle>().IsRunning,"Cycle started on invalid data");
                SetCaption("Ошибочные данные · flow[2] ссылается на missing_order. Очередь не запущена.");
                stage=1;due=now+5;return;
            }
            if(stage==1)
            {
                File.Copy(Path.Combine(Root,"00_before.json"),configuration,true);
                Check(director.ReloadConfiguration(),"Valid configuration did not recover");
                Check(string.IsNullOrEmpty(director.ConfigurationError),"Error remained after correction");
                SetCaption("JSON исправлен · повторная загрузка принята, доступна кнопка «Начать».");
                stage=2;due=now+4;return;
            }
            Finish("PASS invalid external config blocked; valid in-memory content preserved; corrected file recovered without restarting.");
            return;
        }

        switch(stage)
        {
            case 0:
                string beat=variant=="extension"?"archive_demo":"lantern";
                Check(director.Content.orders.Length==(variant=="extension"?7:6),"Wrong baseline order count");
                var save=new DemoSave{step=2,flowVersion=3,beat=beat,flags=new[]{"tutorial_board_done","tutorial_archive_done"},
                    results=Array.Empty<string>(),errors=Array.Empty<DemoDocument>()};
                CampaignSaveStore.Write(Path.Combine(Path.GetTempPath(),"postcript-qa-save.json"),save);
                director.Begin(true);
                SetCaption(variant=="extension"?"Новый заказ archive_demo добавлен внешним JSON · исходный код тот же.":"1. TaskCycle · начало заказа фонарщика и стук в дверь.");
                stage++;due=now+2;return;
            case 1:
                var door=Object.FindObjectOfType<GuestDoor>();
                if(!door.IsWaiting)return;
                door.OpenForWaitingGuest();stage++;due=now+2;return;
            case 2:
                guest=Object.FindObjectsOfType<Guest>().Single();
                if((bool)Get(guest,"arriving"))return;
                guest.Interact();stage++;due=now+1;return;
            case 3:
                if(variant=="extension")
                {
                    if(Choose("Перейти к тексту")){stage=7;SetCaption("Новый посетитель «Архивариус» · диалог создан из внешних данных.");}
                }
                else if(Choose("Есть особая")){stage++;SetCaption("2. DialogueRunner · осмотр бирки открывает точную примету.");}
                return;
            case 4:
                if(director.Mode!="document"){dialogue.OnScreenClicked();return;}
                stage++;due=now+3;return;
            case 5:
                director.CloseJournal();stage++;return;
            case 6:
                if(Choose("Перейти к тексту"))stage++;
                return;
            case 7:
                if(!Choose(variant=="extension"?"Сделать копию":"Указать знак"))return;
                printText=guest.RequestedText;
                SetCaption(variant=="extension"?"Данные orders.options.text · «Талон оставлен в деле».":"3. TypewriterStation · вставка листа и печать двух строк мышью.");
                stage++;due=now+1;return;
            case 8:
                zoom.EnterTypewriterMode();
                if(!zoom.CanType)return;
                Check(machine.TryInsertSheet(),"Sheet insertion failed");
                stage++;due=now+2;return;
            case 9:
                if(symbol>=printText.Length){stage++;due=now+2;return;}
                char letter=printText[symbol++];
                if(letter=='\n')Call(machine,"FinishReturn");
                else Check((bool)Call(machine,"TryPrint",letter),"Print rejected");
                due=now+.13;return;
            case 10:
                Check(machine.TryRemoveSheet(),"Sheet removal failed");
                zoom.ExitTypewriterMode();
                SetCaption("4. Сдача документа · Guest проверяет текст и применяет исход заказа.");
                stage++;due=now+1;return;
            case 11:
                guest.Interact();
                if(!dialogue.IsDialogueActive)return;
                stage++;due=now+2;return;
            case 12:
                if(dialogue.IsDialogueActive){dialogue.OnScreenClicked();return;}
                if(guest!=null)return;
                Check(director.Results.ContainsKey(variant=="extension"?"archive_demo":"lantern"),"No recorded outcome");
                Check(director.Content.documents.All(x=>!x.id.StartsWith("error_")),"Runtime state mutated definitions");
                SetCaption("5. Итог сохранён в состоянии кампании. Архив показывает полученную бумагу.");
                director.OpenArchive();
                director.ReadArchive(variant=="extension"?"archive_demo_note":"o1_precise");
                stage++;due=now+3;return;
            case 13:
                director.CloseJournal();
                if(variant=="extension"){stage=17;due=now+2;return;}
                SetCaption("6. RoomPhoneCall · звонок после ухода фонарщика.");
                stage++;due=now+2;return;
            case 14:
                var phone=Object.FindObjectOfType<RoomPhoneCall>();
                if(phone==null||!phone.IsRinging)return;
                phone.Answer();stage++;due=now+1;return;
            case 15:
                if(dialogue.IsDialogueActive)
                {
                    if(!Choose("Спасибо"))dialogue.OnScreenClicked();
                    return;
                }
                SetCaption("7. Возврат к циклу · звонок завершён, ожидается следующий посетитель.");
                stage++;due=now+3;return;
            default:
                if(variant=="main")
                {
                    var fish=Object.FindObjectsOfType<DemoReward>(true).FirstOrDefault(x=>x.Key=="glass_fish");
                    Check(fish!=null&&fish.gameObject.activeSelf,"Reward missing");
                    Check(director.Flags.Contains("o1_call_precise"),"Call result missing");
                }
                Finish("PASS "+variant+" completed through dialogue, paper insertion, printing, carriage return, sheet removal, client acceptance, archive"+
                    (variant=="main"?", reward and phone call.":". New order came from external JSON."));
                return;
        }
    }

    private static void Finish(string message)
    {
        File.AppendAllText(Path.Combine(directory,"checks.txt"),message+"\nframes="+frame);
        SessionState.SetBool("AdvancedEvidence",false);
        EditorApplication.Exit(0);
    }
}

public sealed class EvidenceCaption : MonoBehaviour
{
    public string Caption;
    private void OnGUI()
    {
        if(string.IsNullOrEmpty(Caption))return;
        GUI.depth=-100;
        Rect rect=new Rect(0,0,Screen.width,52);
        GUI.color=new Color(.025f,.04f,.07f,.96f);GUI.DrawTexture(rect,Texture2D.whiteTexture);GUI.color=Color.white;
        var style=new GUIStyle(GUI.skin.label){font=RoomReadableUi.Font,fontSize=19,wordWrap=true,alignment=TextAnchor.MiddleCenter};
        style.normal.textColor=new Color(.91f,.93f,.95f);
        GUI.Label(new Rect(18,3,Screen.width-36,46),Caption,style);
    }
}
