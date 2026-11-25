using System;
using System.Collections;
using System.Linq;
using UnityEngine;

public sealed partial class DemoDirector
{
    private bool paperAtWindow, paperBack;
    private string viewedPaper;
    private float moonInkAlpha;
    private Vector2 documentScroll;
    private int documentFontSize;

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
        if(second)yield return new WaitUntil(()=>Flags.Contains("after_boy_read")&&Mode=="room");
        while(Mode!="room" || dialogue.IsDialogueActive)yield return null;
        yield return door.WaitForPlayer();
        door.SetOpen(true);
        if(imp!=null)imp.gameObject.SetActive(true);
        yield return new WaitForSecondsRealtime(.35f);
        door.SetOpen(false);
        if(second)
        {
            string question=Results.ContainsKey("burial")&&(Results["burial"]=="storage"||Results["burial"]=="delay")
                ?"Что к твоему договору несут закапывать?":"Почему по твоей бумаге можно подписаться за меня?";
            Say("Вы",new[]{question},()=>Say("Имп",new[]{"Тебе ведь хватало первой страницы.","На. Теперь хотя бы знаешь, у кого спросить."},()=>{AddDocument("contract_end");sequenceDone=true;}));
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
        if(imp!=null)imp.gameObject.SetActive(false);
        movement.ResetZoom();
        if(!second){Flags.Add("lamp_broken");FindObjectOfType<RoomLamp>().BreakForStory();}
    }

    private void DrawRevisionControls()
    {
        if(Mode=="room"&&!dialogue.IsDialogueActive)
        {
            if(order!=null&&order.papers!=null)
            {
                for(int i=0;i<order.papers.Length;i++)
                {
                    string id=order.papers[i];
                    if(RoomReadableUi.PaperButton(new Rect(20,100+i*52,240,45),Content.documents.First(x=>x.id==id).title))InspectDocument(id);
                }
            }
            if(Flags.Contains("lamp_broken")&&!Flags.Contains("duck_pass_moon"))
                GUI.Label(new Rect(20,Screen.height-110,450,60),"Выключатель лишь вспыхивает. Поднесите пропуск к окну.",RoomReadableUi.PaperLabel(19));
            if(Flags.Contains("new_goal")&&RoomReadableUi.PaperButton(new Rect(Screen.width-260,20,240,48),"Закончить смену"))
                Flags.Add("shift_finished");
        }
    }

    private void DrawRevisionDocument(DemoDocument doc,Rect area)
    {
        if(viewedPaper!=doc.id)
        {
            viewedPaper=doc.id;
            paperAtWindow=false;
            paperBack=false;
            moonInkAlpha=0;
            documentScroll=Vector2.zero;
        }
        DrawReadablePaper(doc, area);
        Flags.Add(doc.id+"_read");
        if(doc.id=="contract_end"&&!Flags.Contains("new_goal")){AddDocument("new_goal");Save();}
        if((doc.id=="old_case_copy"||doc.id=="old_tag_folded")&&Results.ContainsKey("burial"))Flags.Add("after_boy_read");
        if(!string.IsNullOrEmpty(doc.moon))
        {
            if(RoomReadableUi.PaperButton(new Rect(20,170,210,44),"На столе"))paperAtWindow=false;
            if(RoomReadableUi.PaperButton(new Rect(20,220,210,44),"У окна"))paperAtWindow=true;
            if(!string.IsNullOrEmpty(doc.moonBack)&&RoomReadableUi.PaperButton(new Rect(20,270,210,44),"Оборот"))paperBack=!paperBack;
            bool visible=paperAtWindow&&!FindObjectOfType<RoomLamp>().IsOn;
            if(Event.current.type==EventType.Repaint)moonInkAlpha=Mathf.MoveTowards(moonInkAlpha,visible?1:0,Time.unscaledDeltaTime*3);
            if(visible){Flags.Add(doc.id+"_moon");if(paperBack)Flags.Add(doc.id+"_back");}
        }
        if(doc.id=="duck_pass"&&Flags.Contains("duck_pass_moon")&&Flags.Contains("o3_journal_read"))Flags.Add("duck_verified");
        if(doc.id=="o3_journal"&&Flags.Contains("duck_pass_moon"))Flags.Add("duck_verified");
        if(doc.id=="old_tag_even"&&paperAtWindow)GUI.Label(new Rect(20,330,300,80),"Двор в талоне не совпадает с архивной записью.",RoomReadableUi.PaperLabel(18));
        if(Flags.Contains("old_burial_form_moon")&&Flags.Contains("yard_register_read")&&Flags.Contains("old_tag_folded_back"))
        {
            Flags.Add("burial_verified");AddDocument("old_case_copy");AddDocument("burial_contract_mark");
        }

    }
    private static Texture2D DocumentImage(DemoDocument doc)
    {
        if(string.IsNullOrEmpty(doc.png))return null;
        string path=doc.png.Replace("\\","/").Replace(".png","");
        if(!path.StartsWith("Demo/"))path="Demo/"+path;
        return Resources.Load<Texture2D>(path);
    }

    private void DrawReadablePaper(DemoDocument doc, Rect area)
    {
        Texture2D image=DocumentImage(doc);
        float scale=RoomReadableUi.Scale;
        documentFontSize=Mathf.RoundToInt(28*scale);
        var body=RoomReadableUi.PaperLabel(documentFontSize);
        body.font=Resources.Load<Font>("Typewriter/Ink-Bold")??body.font;
        body.wordWrap=true;
        body.richText=false;
        body.padding=new RectOffset();
        var title=RoomReadableUi.PaperLabel(Mathf.RoundToInt(30*scale),FontStyle.Bold);
        title.wordWrap=true;
        title.richText=false;
        title.padding=new RectOffset();

        float width=area.width-24*scale;
        var bounds=doc.inkRect;
        if(bounds==null||bounds.Length!=4)bounds=new[]{.12f,.16f,.76f,.68f};
        float textWidth=width*bounds[2];
        float headingHeight=title.CalcHeight(new GUIContent(doc.title),textWidth);
        string text=paperBack?"Отметка канцелярии":doc.text??"";
        float textHeight=body.CalcHeight(new GUIContent(text),textWidth);
        float extra=string.IsNullOrEmpty(doc.moon)?0:85*scale;
        if(!string.IsNullOrEmpty(doc.footer))extra+=90*scale;
        if(doc.error)extra+=65*scale;
        float aspect=image!=null?image.width/(float)image.height:1.4f;
        float height=Mathf.Max(width/aspect,(headingHeight+textHeight+30*scale+extra)/bounds[3]);
        if(doc.id=="daughter_letter")height=width*1351f/1059f;

        documentScroll=GUI.BeginScrollView(area,documentScroll,new Rect(0,0,width,height));
        Rect sheet=new Rect(0,0,width,height);
        if(doc.id=="daughter_letter")DrawAssembledLetter(sheet);
        else
        {
            if(image!=null)GUI.DrawTexture(sheet,image,ScaleMode.StretchToFill);
            else
            {
                Color previous=GUI.color;GUI.color=new Color(.91f,.86f,.73f);
                GUI.DrawTexture(sheet,Texture2D.whiteTexture);GUI.color=previous;
            }
            float x=width*bounds[0],y=height*bounds[1];
            GUI.Label(new Rect(x,y,textWidth,headingHeight),doc.title,title);
            y+=headingHeight+18*scale;
            GUI.Label(new Rect(x,y,textWidth,textHeight),text,body);
            y+=textHeight+18*scale;
            if(!string.IsNullOrEmpty(doc.moon))
            {
                var hidden=RoomReadableUi.PaperLabel(documentFontSize,FontStyle.Bold);hidden.wordWrap=true;
                RoomReadableUi.SetTextColor(hidden,new Color(.13f,.22f,.38f,moonInkAlpha));
                GUI.Label(new Rect(x,y,textWidth,70*scale),paperBack?doc.moonBack:doc.moon,hidden);
                y+=85*scale;
            }
            if(!string.IsNullOrEmpty(doc.footer))
            {
                GUI.Label(new Rect(x,y,textWidth,80*scale),doc.footer,body);y+=90*scale;
            }
            if(doc.error)GUI.Label(new Rect(x,y,textWidth,60*scale),"Принято с расхождением",body);
        }
        GUI.EndScrollView();
    }

    private void DrawAssembledLetter(Rect sheet)
    {
        var letter=Content.puzzles.First(x=>x.id=="letter_daughter");
        float scale=sheet.width/letter.sheetWidth;
        foreach(var piece in letter.pieces)
        {
            var image=Resources.Load<Texture2D>(piece.asset);
            if(image!=null)GUI.DrawTexture(new Rect(piece.assembled[0]*scale,piece.assembled[1]*scale,piece.size[0]*scale,piece.size[1]*scale),image,ScaleMode.StretchToFill);
        }
    }

}
