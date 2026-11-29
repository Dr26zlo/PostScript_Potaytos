using UnityEngine;
using UnityEngine.UI;

// Shared by IMGUI and Canvas controls. Only successful button activation makes a sound.
public static class UiClickAudio
{
    private static AudioSource source;
    public static void Play()=>PlayClick(false);
    private static void PlayAnswer()=>PlayClick(true);
    private static void PlayClick(bool answer)
    {
        var dialogue=Object.FindObjectOfType<DialogueRunner>();
        if(!answer&&dialogue!=null&&dialogue.IsDialogueActive)return;
        if(source==null)
        {
            var root=new GameObject("Звук кнопок интерфейса");Object.DontDestroyOnLoad(root);
            source=root.AddComponent<AudioSource>();source.playOnAwake=false;
            source.ignoreListenerPause=true;source.spatialBlend=0;
            source.clip=Resources.Load<AudioClip>("RoomAudio/UiClick");
        }
        if(source.clip!=null)source.PlayOneShot(source.clip,.32f);
    }
    public static void Hook(Button button,bool answer=false)
    {
        if(button==null)return;
        button.onClick.RemoveListener(Play);button.onClick.RemoveListener(PlayAnswer);button.onClick.AddListener(answer?PlayAnswer:Play);
    }
    public static bool Button(Rect rect,GUIContent content,GUIStyle style)
    {
        bool clicked=GUI.Button(rect,content,style);if(clicked)Play();return clicked;
    }
    public static bool Button(Rect rect,string text,GUIStyle style)=>Button(rect,new GUIContent(text),style);
}
