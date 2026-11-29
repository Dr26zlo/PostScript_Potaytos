using System;
using System.Collections;
using System.Linq;
using UnityEngine;

public sealed partial class DemoDirector
{
    private bool flashlightOn;
    private string viewedPaper;
    private Vector2 documentScroll;
    private PaperUvReveal uvReveal;
    private RoomLamp readingLamp;
    private bool HasFlashlight => flags.Contains("uv_flashlight");
    private bool ReadingLampOn => (readingLamp ?? (readingLamp=FindObjectOfType<RoomLamp>())) != null && readingLamp.IsOn;

    private void NewOrderMenu()
    {
        movement.HoldDialogueOverview();
        var node = Node(order.speaker, "Что вы хотите уточнить?");
        foreach (var branch in order.branches)
        {
            var chosen = branch;
            node.choices.Add(Choice(branch.label, () => Say(order.speaker, new[]{chosen.answer}, () =>
            {
                var followup = Node(order.speaker, "Как оформим?");
                foreach (var id in chosen.options)
                {
                    var option = order.options.First(x => x.id == id);
                    followup.choices.Add(Choice(option.label, () => SelectOrder(option)));
                }
                dialogue.StartDialogue(followup);
            })));
        }
        dialogue.StartDialogue(node);
    }

    private IEnumerator NewImpScene(bool second)
    {

        while(Mode!="room" || dialogue.IsDialogueActive)yield return null;
        sequenceDone = false;
        var door = taskCycle.Door;
        yield return door.WaitForPlayer();
        if(!second)
        {
            Mode="imp_event";movement.HoldDialogueOverview();
            door.SetOpen(true);
            yield return new WaitForSeconds(.9f);
            door.SetOpen(false);
            yield return new WaitForSeconds(.45f);
            Mode="room";
            yield return taskCycle.Phone.RingNoiseAndWait(()=>Mode="phone_noise",()=>Mode=="room");
            Mode="imp_event";movement.HoldDialogueOverview();
            yield return new WaitForSeconds(.35f);
            if(imp!=null)imp.gameObject.SetActive(true);
            yield return new WaitForSeconds(.45f);
            Mode="room";
        }
        else
        {
            door.SetOpen(true);if(imp!=null)imp.gameObject.SetActive(true);
            yield return new WaitForSeconds(.35f);door.SetOpen(false);
        }
        if(second)
        {
            Say("Вы",new[]{"Мальчик разговаривает с пропавшим из дела Кряка. Что ты знаешь о нём?"},()=>
                Say("Имп",new[]{"О, ты уже научился читать то, чего будто нет. Только собственный договор так и не дочитал.","На. Теперь хотя бы знаешь, у кого спросить."},()=>{AddDocument("contract_end");sequenceDone=true;}));
        }
        else
        {
            Say("Имп",new[]{Content.imp.intro,Content.imp.reveal},()=>
            {
                movement.HoldDialogueOverview();
                var first=Node("Имп","Что скажешь?");
                foreach(var entry in Content.imp.branches)
                {
                    var branch=entry;
                    first.choices.Add(Choice(branch.label,()=>Say("Имп",new[]{branch.answer},()=>
                    {
                        movement.HoldDialogueOverview();
                        var next=Node("Имп","Слушаю.");
                        foreach(var entry2 in branch.followups)
                        {
                            var q=entry2;
                            next.choices.Add(Choice(q.label,()=>Say("Имп",new[]{q.answer,Content.imp.outro},()=>{AddDocument("contract_night");sequenceDone=true;})));
                        }
                        dialogue.StartDialogue(next);
                    })));
                }
                dialogue.StartDialogue(first);
            });
        }
        yield return new WaitUntil(()=>sequenceDone);
        if(!second)
        {
            Mode="imp_event";
            var eventView=gameObject.GetComponent<ImpDisturbance>()??gameObject.AddComponent<ImpDisturbance>();
            yield return eventView.Play(imp,FindObjectOfType<RoomLamp>(),movement);
            flags.Add("lamp_broken");Mode="room";Save();
        }
        else
        {
            if(imp!=null)imp.gameObject.SetActive(false);
            movement.ResetZoom();
        }
    }

    private string CurrentClientPaper => order==null || !flags.Contains(order.id+"_met") ? null :
        order.id=="letter" ? (flags.Contains("letter_daughter_complete")?"daughter_letter":null) :
        order.id=="duck" ? (flags.Contains("memory_duck_complete")?"duck_case":null) :
        order.id=="burial" ? (flags.Contains("drawing_boy_complete")?"boy_drawing":null) :
        order.papers.FirstOrDefault();

    private static string PaperName(string id)
    {
        switch(id){case "lantern_map":return "карту";case "newspaper":return "газету";
        case "daughter_letter":return "письмо";case "boy_drawing":return "рисунок";default:return "выписку";}
    }

    private void DrawRevisionControls()
    {
        if(Mode!="room" || dialogue.IsDialogueActive || movement.HasFocus || machine.IsFocused)return;
        float scale=RoomReadableUi.Scale;
        if(CurrentClientPaper!=null && RoomReadableUi.PaperButton(new Rect(20*scale,100*scale,245*scale,48*scale),
            "Посмотреть "+PaperName(CurrentClientPaper)))InspectDocument(CurrentClientPaper);
        if(flags.Contains("new_goal")&&!flags.Contains("shift_finished")&&Step<Content.flow.Length&&Content.flow[Step]=="ending"&&
            RoomReadableUi.PaperButton(new Rect(Screen.width-265*scale,20*scale,245*scale,48*scale),"Закончить смену"))flags.Add("shift_finished");
    }

    private void AddressMenu()
    {
        movement.HoldDialogueOverview();
        var node=Node(order.speaker,"Назовите адрес писаря. Он должен совпасть с выпиской Ключницы.");
        foreach(string address in new[]{"Аркадский тупик, дом 13","Аркадский тупик, дом 31","Речной переулок, дом 13"})
        {
            string chosen=address;
            node.choices.Add(Choice(address,()=>
            {
                if(chosen=="Аркадский тупик, дом 13" && flags.Contains("o3_journal_read"))
                {flags.Add("letter_address_checked");Save();Say(order.speaker,new[]{"Совпало. Теперь письмо ваше. Сначала соберём его, потом напишем ответ."},Menu);}
                else Say(order.speaker,new[]{"Сверьте с выпиской в архиве. На память адреса я не выдаю."},AddressMenu);
            }));
        }
        node.choices.Add(Choice("Свериться с архивом",OpenClientArchive));
        dialogue.StartDialogue(node);
    }

    private void OpenClientArchive()
    {
        dialogue.EndDialogue();movement.ResetZoom();Mode="room";
        OpenArchive();journalReturn=Menu;
    }

    private void DrawRevisionDocument(DemoDocument doc,Rect area)
    {
        if(viewedPaper!=doc.id)
        {
            viewedPaper=doc.id;documentScroll=Vector2.zero;
            if(uvReveal==null)uvReveal=new PaperUvReveal();else uvReveal.Reset();
        }
        flags.Add(doc.id+"_read");
        if(doc.id=="duck_case"&&order?.id=="burial"&&flags.Contains("drawing_boy_complete"))flags.Add("boy_case_reviewed");
        if(doc.id=="contract_end"&&!flags.Contains("new_goal")){AddDocument("new_goal");Save();}
        DrawReadingTools(area,doc);
        DrawReadablePaper(doc,area);
        UpdateVerification();
    }

    private void UpdateVerification()
    {
        if(flags.Contains("letter_daughter_complete")&&flags.Contains("daughter_letter_moon")&&flags.Contains("newspaper_read"))flags.Add("letter_verified");
        if(flags.Contains("memory_duck_complete")&&flags.Contains("duck_partner_read"))flags.Add("duck_verified");
        if(flags.Contains("drawing_boy_complete")&&flags.Contains("boy_case_reviewed")&&flags.Contains("boy_case_illuminated")&&flags.Contains("duck_missing_read"))flags.Add("burial_verified");
    }

    private static GUIStyle ReaderCaption(float size)
    {
        var style=RoomReadableUi.PaperLabel(Mathf.RoundToInt(size),FontStyle.Bold);
        RoomReadableUi.SetTextColor(style,new Color(.93f,.89f,.80f));style.alignment=TextAnchor.MiddleCenter;style.wordWrap=true;return style;
    }
    private Texture2D DocumentImage(DemoDocument doc)
    {
        if(doc.id=="work_log"&&!flags.Contains("work_log_witness")&&flags.Contains("wife_call"))return PaperTexture("Documents/Revision/work_log_personal.png");
        return PaperTexture(doc.png ?? (doc.error?"Documents/Story/blank.png":null));
    }
    private static Texture2D PaperTexture(string path)
    {
        if(string.IsNullOrEmpty(path))return null;
        path=path.Replace((char)92,'/').Replace(".png", "");
        return Resources.Load<Texture2D>(path.StartsWith("Demo/")?path:"Demo/"+path);
    }
    private void DrawReadablePaper(DemoDocument doc,Rect area)
    {
        var image=DocumentImage(doc);float scale=RoomReadableUi.Scale;
        float aspect=image!=null?image.width/(float)image.height:.72f;
        float contentWidth=area.width-22*scale;
        // Portrait documents retain a readable width and scroll vertically, in both viewers.
        float enlargement=doc.id=="daughter_letter"||doc.id=="boy_drawing"?1f:
            doc.id=="duck_case"||doc.id=="newspaper"?1.6f:1.25f;
        float width=Mathf.Min(contentWidth,aspect*area.height*(aspect<1?enlargement:1f));
        float height=width/aspect,contentHeight=Mathf.Max(height,area.height-4);
        Rect sheet=new Rect((contentWidth-width)*.5f,(contentHeight-height)*.5f,width,height);
        Vector2 screenPointer=Event.current.mousePosition;
        bool viewportHit=area.Contains(screenPointer);
        documentScroll=GUI.BeginScrollView(area,documentScroll,new Rect(0,0,contentWidth,contentHeight));
        GUI.EndScrollView();
        sheet.position+=area.position-documentScroll;
        if(Event.current.type==EventType.Repaint)
        {
            if(boardMaterial==null)boardMaterial=new Material(Resources.Load<Shader>("Demo/UI/OriginalImage"));
            if(image!=null)PaperCanvas.Draw(sheet,image,area,boardMaterial);
        }
        if(doc.renderText || image==null || doc.error)
        {
            GUI.BeginGroup(area);
            var localSheet=sheet;localSheet.position-=area.position;
            DrawPrintedText(doc,localSheet,scale);
            GUI.EndGroup();
        }
        if(doc.id=="lantern_map")DrawLanternMap(sheet);
        if(Event.current.type==EventType.Repaint && !string.IsNullOrEmpty(doc.uvPng))
        {
            Vector2 pointer=screenPointer;
            Vector2 normalized=new Vector2((pointer.x-sheet.x)/sheet.width,(pointer.y-sheet.y)/sheet.height);
            bool shining=HasFlashlight&&flashlightOn&&viewportHit;
            uvReveal.Illuminate(normalized,aspect,.17f,shining&&!ReadingLampOn,Time.unscaledDeltaTime);
            if(!ReadingLampOn)uvReveal.Draw(sheet,PaperTexture(doc.uvPng),area);
            if(shining)
            {
                DrawUvBeam(pointer,sheet.width*.17f,ReadingLampOn?.18f:.42f,area);
            }
            if(shining&&!ReadingLampOn)
            foreach(var secret in doc.secrets??Array.Empty<DemoUvSecret>())
            {
                var r=secret.rect;
                if(uvReveal.Coverage(new Rect(r[0],r[1],r[2],r[3]))>.65f)
                {
                    bool changed=flags.Add(secret.flag);
                    if(order?.id=="burial"&&flags.Contains("drawing_boy_complete")&&secret.flag=="duck_missing_read")
                        changed|=flags.Add("boy_case_illuminated");
                    flags.Add("uv_first_read");if(changed)Save();
                }
            }
        }
    }
    private void DrawPrintedText(DemoDocument doc,Rect sheet,float scale)
    {
        var heading=RoomReadableUi.PaperLabel(Mathf.RoundToInt(Mathf.Clamp(sheet.width*.055f,20*scale,32*scale)),FontStyle.Bold);
        heading.wordWrap=true;
        GUI.Label(new Rect(sheet.x+sheet.width*.12f,sheet.y+sheet.height*.12f,sheet.width*.76f,sheet.height*.16f),doc.title,heading);
        var style=RoomReadableUi.PaperLabel(Mathf.RoundToInt(Mathf.Clamp(sheet.width*.047f,20*scale,29*scale)),FontStyle.Bold);
        style.wordWrap=true;
        GUI.Label(new Rect(sheet.x+sheet.width*.12f,sheet.y+sheet.height*.31f,sheet.width*.76f,sheet.height*.58f),doc.text,style);
    }
    private Texture2D beamTexture;
    private void DrawUvBeam(Vector2 at,float radius,float opacity,Rect viewport)
    {
        if(beamTexture==null)
        {
            beamTexture=new Texture2D(96,96,TextureFormat.RGBA32,false);beamTexture.wrapMode=TextureWrapMode.Clamp;
            var pixels=new Color32[96*96];
            for(int y=0;y<96;y++)for(int x=0;x<96;x++)
            {float r=new Vector2(x-47.5f,y-47.5f).magnitude/48;pixels[y*96+x]=new Color32(174,119,245,(byte)(255*(1-Mathf.SmoothStep(0,1,r))));}
            beamTexture.SetPixels32(pixels);beamTexture.Apply();
        }
        var previous=GUI.color;GUI.color=new Color(1,1,1,opacity);
        PaperCanvas.DrawGui(new Rect(at.x-radius,at.y-radius,2*radius,2*radius),beamTexture,viewport);GUI.color=previous;
    }
    private void DrawReadingTools(Rect area,DemoDocument doc)
    {
        float scale=RoomReadableUi.Scale;
        if(!HasFlashlight)return;
        float width=Mathf.Min(Screen.width*.105f,130*scale);
        Rect icon=new Rect(area.xMax+12,area.center.y-width*.7f,width,width*1.4f);
        var texture=PaperTexture(flashlightOn?"Documents/Story/uv_on.png":"Documents/Story/uv_off.png");
        if(texture!=null && Event.current.type==EventType.Repaint)
        {
            if(boardMaterial==null)boardMaterial=new Material(Resources.Load<Shader>("Demo/UI/OriginalImage"));
            PaperCanvas.Draw(FitImage(icon,texture.width/(float)texture.height),texture,icon,boardMaterial);
        }
        if(GUI.Button(icon,GUIContent.none,GUIStyle.none))flashlightOn=!flashlightOn;
        GUI.Label(new Rect(icon.x-10,icon.yMax+8*scale,icon.width+20,65*scale),flashlightOn?"УФ включён":"УФ-фонарик",ReaderCaption(17*scale));
        string hint=!string.IsNullOrEmpty(doc.uvPng)&&ReadingLampOn?"Выключите свет, чтобы увидеть скрытые чернила":
            !flashlightOn&&!string.IsNullOrEmpty(doc.uvPng)?"Включите фонарик и исследуйте бумагу":"";
        if(hint.Length>0)GUI.Label(new Rect(area.x,Screen.height-75*scale,area.width,65*scale),hint,ReaderCaption(20*scale));
    }

    private static readonly Vector2[] MapLamps={new Vector2(593,500),new Vector2(340,493),new Vector2(851,476),new Vector2(848,622),new Vector2(982,375),new Vector2(649,634)};
    private static readonly string[] LanternPlaces={"Первый фонарь к мосту","Фонарь у моста","Фонарь у пекарни","Фонарь у почты","Фонарь на дальней дороге","Фонарь у развилки"};
    private int SelectedLanternPlace
    {
        get{for(int i=0;i<MapLamps.Length;i++)if(flags.Contains("lantern_place_"+i))return i;return -1;}
    }
    private void DrawLanternMap(Rect sheet)
    {
        float sx=sheet.width/1536,sy=sheet.height/1024;
        for(int i=0;i<MapLamps.Length;i++)
        {
            Vector2 point=sheet.position+Vector2.Scale(MapLamps[i],new Vector2(sx,sy));
            var hit=new Rect(point.x-24*sx,point.y-52*sy,48*sx,70*sy);
            if(i==SelectedLanternPlace)
            {
                Color old=GUI.color;GUI.color=new Color(.65f,.15f,.18f,.85f);
                GUI.DrawTexture(new Rect(hit.center.x-22*sx,hit.yMax+3,44*sx,3),Texture2D.whiteTexture);GUI.color=old;
            }
            if(order?.id=="lantern"&&flags.Contains("lantern_met")&&GUI.Button(hit,GUIContent.none,GUIStyle.none))
            {
                for(int j=0;j<MapLamps.Length;j++)flags.Remove("lantern_place_"+j);
                flags.Add("lantern_place_"+i);flags.Add("lantern_place_selected");Save();
            }
        }
        string caption=SelectedLanternPlace<0?"Отметьте фонарь по описанию клиента":"Место: "+LanternPlaces[SelectedLanternPlace]+". Примету выберите в диалоге.";
        GUI.Label(new Rect(sheet.x,sheet.yMax+8*RoomReadableUi.Scale,sheet.width,42*RoomReadableUi.Scale),caption,ReaderCaption(20*RoomReadableUi.Scale));
    }
}
