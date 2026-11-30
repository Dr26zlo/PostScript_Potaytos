using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using System.Collections;
using System.Collections.Generic;

public class DialogueRunner : MonoBehaviour
{
    [Header("UI References")]
    public Text nameText;
    public Text dialogueText;
    public Transform choicesContainer;
    public GameObject choiceButtonPrefab;

    [Header("Animation Settings")]
    public float slideSpeed = 10f;
    private RectTransform panelRect;
    private Vector2 hiddenPosition;
    private Vector2 shownPosition;
    private Coroutine animationCoroutine;

    private bool isDialogueActive = false;
    public bool IsDialogueActive => isDialogueActive;
    private DialogueObject currentNode;
    private int choicePage;
    private string fullText;
    private float revealedCharacters;
    private bool revealing;
    private AudioSource letterAudio;private float nextLetterSound;
    private AudioSource voiceAudio;
    private static AudioSource activeVoice;
    private float revealSpeed=110f;
    public static bool VoiceIsPlaying => activeVoice!=null&&activeVoice.isPlaying;

    // Bind by spoken intent, never by menu index or the player's response order.
    public static string VoiceResourceFor(string speaker,string text)
    {
        if(speaker!="Почтальонша"||string.IsNullOrEmpty(text))return null;
        string[] starts={"Для вас невручённое письмо.","Совпадает. Письмо порвано,","Проверьте свои записи. Без адреса",
            "Соберите его. Я не стану гадать,","Ваша дочь. Она просит ответить ей.","Я тоже. Посмотрите, нет ли у вас подсказки.",
            "Передам ей ваш ответ.","Передам как написано."};
        for(int i=0;i<starts.Length;i++)if(text.StartsWith(starts[i],System.StringComparison.Ordinal))return "RoomAudio/Postwoman/"+(i+1).ToString("00");
        return null;
    }
    private void Update()
    {
        if (RoomSettingsUI.IsOpen) return;
        if(!isDialogueActive||!revealing)return;
        revealedCharacters+=Time.unscaledDeltaTime*revealSpeed;
        int count=Mathf.Min(fullText.Length,Mathf.FloorToInt(revealedCharacters));
        int previousCount=dialogueText.text.Length;
        if(count>previousCount&&Time.unscaledTime>=nextLetterSound)
        {
            bool voiced=false;for(int i=previousCount;i<count;i++)if(char.IsLetterOrDigit(fullText[i])){voiced=true;break;}
            if(voiced&&letterAudio!=null&&letterAudio.clip!=null&&!VoiceIsPlaying)
            {
                float pitch=currentNode.speakerName=="Кряк"?.83f:currentNode.speakerName=="Имп"?.91f:currentNode.speakerName=="Кондукторша"?1.16f:1f;
                letterAudio.pitch=pitch+(Time.frameCount%5-2)*.018f;
                letterAudio.PlayOneShot(letterAudio.clip,.34f);nextLetterSound=Time.unscaledTime+.055f;
            }
        }
        dialogueText.text=fullText.Substring(0,count);
        if(count==fullText.Length){revealing=false;choicesContainer.gameObject.SetActive(currentNode.choices.Count>0);}
    }

    private Dictionary<string, int> choiceHistory = new Dictionary<string, int>();

    public UnityEvent<string> onChoiceSelected;
    public UnityEvent onDialogueEnd;

    private void Awake()
    {
        panelRect = GetComponent<RectTransform>();
        letterAudio=gameObject.AddComponent<AudioSource>();letterAudio.playOnAwake=false;
        letterAudio.clip=Resources.Load<AudioClip>("RoomAudio/DialogueLetter");
        voiceAudio=gameObject.AddComponent<AudioSource>();voiceAudio.playOnAwake=false;
        voiceAudio.spatialBlend=0;voiceAudio.loop=false;voiceAudio.priority=16;voiceAudio.volume=.95f;

        RoomReadableUi.Configure(this);
        shownPosition = panelRect.anchoredPosition;
        hiddenPosition = new Vector2(shownPosition.x, -panelRect.rect.height - 32f);

        panelRect.anchoredPosition = hiddenPosition;
    }

    public void StartDialogue(DialogueObject dialogue)
    {
        if (dialogue == null) return;

        choiceHistory.Clear();
        isDialogueActive = true;

        MovePanel(shownPosition);
        ShowNode(dialogue);
    }

    public event System.Action<DialogueObject> NodeShown;

    private void ShowNode(DialogueObject node)
    {
        StopVoice();
        choicesContainer.gameObject.SetActive(true);
        currentNode = node;

        if (nameText != null) nameText.text = node.speakerName;
        if (dialogueText != null) dialogueText.text = node.dialogueText;

        choicePage=0;
        DrawChoices();
        fullText=node.dialogueText??"";
        revealSpeed=110f;
        string voiceResource=VoiceResourceFor(node.speakerName,fullText);
        if(voiceResource!=null)
        {
            voiceAudio.clip=Resources.Load<AudioClip>(voiceResource);
            if(voiceAudio.clip!=null)
            {
                letterAudio.Stop();activeVoice=voiceAudio;voiceAudio.Play();
                revealSpeed=Mathf.Clamp(fullText.Length/Mathf.Max(.1f,voiceAudio.clip.length*.9f),12f,110f);
            }
        }
        revealedCharacters=0;nextLetterSound=Time.unscaledTime;
        revealing=dialogueText!=null&&fullText.Length>0;
        if(revealing){dialogueText.text="";choicesContainer.gameObject.SetActive(false);}
        NodeShown?.Invoke(node);
        hiddenPosition = new Vector2(shownPosition.x, -panelRect.rect.height - 32f);
    }

    private void DrawChoices()
    {
        foreach(Transform child in choicesContainer){child.gameObject.SetActive(false);Destroy(child.gameObject);}
        int total=currentNode.choices.Count;
        choicesContainer.gameObject.SetActive(total>0);
        int start=total<=4?0:choicePage==0?0:3+(choicePage-1)*2;
        int capacity=total<=4?4:choicePage==0?3:2;
        for(int i=start;i<Mathf.Min(total,start+capacity);i++)AddChoice(currentNode.choices[i]);
        if(choicePage>0)AddChoice(new DialogueChoice{choiceText="← Назад",action=()=>{choicePage--;DrawChoices();}});
        if(start+capacity<total)AddChoice(new DialogueChoice{choiceText="Ещё ответы →",action=()=>{choicePage++;DrawChoices();}});
        RoomReadableUi.FitContent(this);
    }

    private void AddChoice(DialogueChoice choice)
    {
        var obj=Instantiate(choiceButtonPrefab,choicesContainer);
        var label=obj.GetComponentInChildren<Text>();if(label!=null)label.text=choice.choiceText;
        RoomReadableUi.ConfigureChoice(obj);
        obj.GetComponent<Button>().onClick.AddListener(()=>OnChoiceClicked(choice));
    }

    public void OnScreenClicked()
    {
        if (!isDialogueActive) return;
        if(revealing){dialogueText.text=fullText;revealing=false;choicesContainer.gameObject.SetActive(currentNode.choices.Count>0);return;}

        if (currentNode != null && currentNode.choices.Count > 0) return;

        if (currentNode != null && currentNode.nextNode != null)
        {
            ShowNode(currentNode.nextNode);
        }
        else
            EndDialogue();
    }

    private void OnChoiceClicked(DialogueChoice choice)
    {
        if (choice.action != null) { choice.action(); return; }
        string id = string.IsNullOrEmpty(choice.choiceID) ? choice.choiceText : choice.choiceID;

        if (choiceHistory.ContainsKey(id)) choiceHistory[id]++;
        else choiceHistory[id] = 1;

        onChoiceSelected?.Invoke(id);

        if (choice.nextNode != null)
            ShowNode(choice.nextNode);
        else
            EndDialogue();
    }

    public void EndDialogue()
    {
        StopVoice();
        isDialogueActive = false;
        choicesContainer.gameObject.SetActive(false);
        MovePanel(hiddenPosition);
        onDialogueEnd?.Invoke();
    }

    private void StopVoice()
    {
        if(voiceAudio!=null)voiceAudio.Stop();
        if(activeVoice==voiceAudio)activeVoice=null;
    }
    private void OnDisable(){StopVoice();}

    private void MovePanel(Vector2 targetPos)
    {
        if (animationCoroutine != null) StopCoroutine(animationCoroutine);
        animationCoroutine = StartCoroutine(AnimatePanel(targetPos));
    }

    private IEnumerator AnimatePanel(Vector2 targetPos)
    {
        while (Vector2.Distance(panelRect.anchoredPosition, targetPos) > 0.1f)
        {
            panelRect.anchoredPosition = Vector2.Lerp(panelRect.anchoredPosition, targetPos, Time.deltaTime * slideSpeed);
            yield return null;
        }
        panelRect.anchoredPosition = targetPos;
    }

    public bool HasChosen(string choiceID)
    {
        return choiceHistory.ContainsKey(choiceID) && choiceHistory[choiceID] > 0;
    }
}
