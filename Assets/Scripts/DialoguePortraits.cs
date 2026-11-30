using System.Collections.Generic;
using UnityEngine;

// The current line chooses intent; a slow second pose adds life to long exchanges.
public sealed class DialoguePortraits : MonoBehaviour
{
    private SpriteRenderer body;private Sprite neutral;private StoryPortrait decoration;
    private string actor,currentKey,line;private float nextShift;private int lineNumber;
    private readonly Dictionary<string,Sprite> poses=new Dictionary<string,Sprite>();
    public void Configure(string id)
    {
        actor=id;body=GetComponent<SpriteRenderer>();neutral=body.sprite;decoration=GetComponent<StoryPortrait>();
    }
    public void OnLine(string text,string speaker)
    {
        if(body==null)return;
        line=text??"";lineNumber++;
        Apply(Choose(line,speaker));nextShift=Time.unscaledTime+3.4f;
    }
    private string Choose(string text,string speaker)
    {
        string t=text.ToLowerInvariant();
        bool positive=t.Contains("спасибо")||t.Contains("нашл")||t.Contains("нашли")||t.Contains("совпал")||t.Contains("вернул")||t.Contains("помню")&&!t.Contains("не помню")||t.Contains("теперь");
        bool upset=t.Contains("ошиб")||t.Contains("невер")||t.Contains("не тот")||t.Contains("просил")||t.Contains("убрать")||t.Contains("нет…");
        switch(actor)
        {
            case "conductor":return positive?"conductor_relief":lineNumber%3==0?"neutral":"conductor_confused";
            case "doors":return upset?"keeper_disapproval":lineNumber%3==0?"neutral":"keeper_wary";
            case "letter":return positive||t.Contains("дочь")||t.Contains("дочери")||t.Contains("слад")?"post_sympathy":lineNumber%3==0?"neutral":"post_check";
            case "duck":return t.Contains("семён")||t.Contains("сёмка")||positive?"duck_recognized":lineNumber%3==0?"neutral":"duck_recall";
            case "burial":return positive||t.Contains("закоп")||t.Contains("гриша")||t.Contains("записк")?"boy_hope":lineNumber%3==0?"neutral":"boy_guard";
            default:return "neutral";
        }
    }
    private void Update()
    {
        if(RoomSettingsUI.IsOpen||body==null)return;
        var dialogue=FindObjectOfType<DialogueRunner>();
        if(dialogue==null||!dialogue.IsDialogueActive||DemoDirector.Instance.Mode!="room"||Time.unscaledTime<nextShift)return;
        nextShift=Time.unscaledTime+4.2f;
        if(currentKey!="neutral")Apply("neutral");else Apply(Choose(line,""));
    }
    public void React(string emotion)
    {
        if(emotion=="neutral"){Apply("neutral");return;}
        string key=emotion=="happy"?(actor=="conductor"?"conductor_relief":actor=="duck"?"duck_recognized":actor=="burial"?"boy_hope":actor=="letter"?"post_sympathy":"keeper_wary"):
            actor=="doors"?"keeper_disapproval":Choose(line,"");
        Apply(key);nextShift=Time.unscaledTime+4;
    }
    private void Apply(string key)
    {
        if(key==currentKey)return;
        Sprite sprite=neutral;
        if(key!="neutral"&&!poses.TryGetValue(key,out sprite))
        {
            var original=Resources.Load<Sprite>("Demo/Art/Poses/"+key);if(original==null)return;
            var bounds=SpriteHit.OpaqueBounds(original);float height=SpriteHit.OpaqueBounds(neutral).size.y;
            sprite=Sprite.Create(original.texture,original.rect,new Vector2(.5f,.5f),bounds.size.y*original.pixelsPerUnit/height,0,SpriteMeshType.FullRect);
            poses[key]=sprite;
        }
        if(sprite==null)return;
        currentKey=key;PortraitFocus.SetSprite(transform,sprite);
        if(decoration!=null)decoration.SetPoseDecoration(key);
    }
    private void OnDestroy(){foreach(var sprite in poses.Values)if(sprite!=null)Destroy(sprite);}
}
