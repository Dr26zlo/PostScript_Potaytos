using System;
using System.Collections;
using System.Linq;
using UnityEngine;

public sealed partial class DemoDirector
{
    private bool paperAtWindow, paperBack;
    private string viewedPaper;
    private float moonInkAlpha;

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
        if(viewedPaper!=doc.id){viewedPaper=doc.id;paperAtWindow=false;paperBack=false;moonInkAlpha=0;}
        var image=Resources.Load<Texture2D>("Demo/"+doc.png.Replace(".png",""));
        Rect sheet=FitImage(area,image!=null?image.width/(float)image.height:1.4f);
        if(image!=null)GUI.DrawTexture(sheet,image);else{GUI.color=new Color(.91f,.86f,.73f);GUI.DrawTexture(sheet,Texture2D.whiteTexture);GUI.color=Color.white;}
        bool signed=doc.id=="daughter_letter";
        if(!signed)
        {
            var v=doc.inkRect??new[]{.12f,.17f,.76f,.66f};
            var ink=new Rect(sheet.x+v[0]*sheet.width,sheet.y+v[1]*sheet.height,v[2]*sheet.width,v[3]*sheet.height);
            var style=RoomReadableUi.PaperLabel(23);style.wordWrap=true;
            string text=paperBack?"Отметка канцелярии":doc.title+"\n\n"+doc.text;
            while(style.fontSize>12&&style.CalcHeight(new GUIContent(text),ink.width)>ink.height)style.fontSize--;
            GUI.Label(ink,text,style);
            if(!string.IsNullOrEmpty(doc.footer))GUI.Label(new Rect(sheet.x+sheet.width*.09f,sheet.y+sheet.height*.69f,sheet.width*.82f,sheet.height*.22f),doc.footer,RoomReadableUi.PaperLabel(18));
        }
        Flags.Add(doc.id+"_read");
        if(doc.id=="contract_end"){AddDocument("new_goal");Save();}
        if((doc.id=="old_case_copy"||doc.id=="old_tag_folded")&&Results.ContainsKey("burial"))Flags.Add("after_boy_read");
        if(!string.IsNullOrEmpty(doc.moon))
        {
            if(RoomReadableUi.PaperButton(new Rect(20,170,210,44),"На столе"))paperAtWindow=false;
            if(RoomReadableUi.PaperButton(new Rect(20,220,210,44),"У окна"))paperAtWindow=true;
            if(!string.IsNullOrEmpty(doc.moonBack)&&RoomReadableUi.PaperButton(new Rect(20,270,210,44),"Оборот"))paperBack=!paperBack;
            bool visible=paperAtWindow&&!FindObjectOfType<RoomLamp>().IsOn;
            if(Event.current.type==EventType.Repaint)moonInkAlpha=Mathf.MoveTowards(moonInkAlpha,visible?1:0,Time.unscaledDeltaTime*3);
            var m=doc.moonRect??new[]{.12f,.70f,.70f,.18f};
            var style=RoomReadableUi.PaperLabel(22,FontStyle.Bold);
            RoomReadableUi.SetTextColor(style,new Color(.13f,.22f,.38f,moonInkAlpha));
            GUI.Label(new Rect(sheet.x+sheet.width*m[0],sheet.y+sheet.height*m[1],sheet.width*m[2],sheet.height*m[3]),paperBack?doc.moonBack:doc.moon,style);
            if(visible){Flags.Add(doc.id+"_moon");if(paperBack)Flags.Add(doc.id+"_back");}
        }
        if(doc.id=="duck_pass"&&Flags.Contains("duck_pass_moon")&&Flags.Contains("o3_journal_read"))Flags.Add("duck_verified");
        if(doc.id=="o3_journal"&&Flags.Contains("duck_pass_moon"))Flags.Add("duck_verified");
        if(doc.id=="old_tag_even"&&paperAtWindow)GUI.Label(new Rect(20,330,300,80),"Двор в талоне не совпадает с архивной записью.",RoomReadableUi.PaperLabel(18));
        if(Flags.Contains("old_burial_form_moon")&&Flags.Contains("yard_register_read")&&Flags.Contains("old_tag_folded_back"))
        {
            Flags.Add("burial_verified");AddDocument("old_case_copy");AddDocument("burial_contract_mark");
        }
        if(doc.error)GUI.Label(new Rect(sheet.x+30,sheet.yMax-75,sheet.width-60,50),"Принято с расхождением",RoomReadableUi.PaperLabel(24,FontStyle.Bold));
    }
}
