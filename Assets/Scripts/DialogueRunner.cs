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
    private void Update()
    {
        if (RoomSettingsUI.IsOpen) return;
        if(!isDialogueActive||!revealing)return;
        revealedCharacters+=Time.unscaledDeltaTime*110f;
        int count=Mathf.Min(fullText.Length,Mathf.FloorToInt(revealedCharacters));
        int previousCount=dialogueText.text.Length;
        if(count>previousCount&&Time.unscaledTime>=nextLetterSound)
        {
            bool voiced=false;for(int i=previousCount;i<count;i++)if(char.IsLetterOrDigit(fullText[i])){voiced=true;break;}
            if(voiced&&letterAudio!=null&&letterAudio.clip!=null)
            {
                float pitch=currentNode.speakerName=="Кряк"?.83f:currentNode.speakerName=="Имп"?.91f:currentNode.speakerName=="Кондукторша"?1.16f:1f;
                letterAudio.pitch=pitch+(Time.frameCount%5-2)*.018f;
                letterAudio.PlayOneShot(letterAudio.clip,.17f);nextLetterSound=Time.unscaledTime+.055f;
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
        choicesContainer.gameObject.SetActive(true);
        currentNode = node;

        if (nameText != null) nameText.text = node.speakerName;
        if (dialogueText != null) dialogueText.text = node.dialogueText;

        choicePage=0;
        DrawChoices();
        fullText=node.dialogueText??"";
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
        isDialogueActive = false;
        choicesContainer.gameObject.SetActive(false);
        MovePanel(hiddenPosition);
        onDialogueEnd?.Invoke();
    }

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