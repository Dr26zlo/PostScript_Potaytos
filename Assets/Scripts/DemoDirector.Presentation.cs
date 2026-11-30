using System.IO;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class DemoDirector
{
    private AudioSource backgroundScore;
    private bool impTension,blackoutAudio;private float impEscalation;
    private struct LoopState {public AudioSource source;public float volume;public int sample;}
    private readonly List<LoopState> interruptedLoops=new List<LoopState>();
    public void SetImpTension(bool active){impTension=active;if(!active)impEscalation=0;}
    public void SetImpEscalation(float amount){impTension=true;impEscalation=Mathf.Clamp01(amount);}
    private void Update()
    {
        if(RoomSettingsUI.IsOpen||blackoutAudio||backgroundScore==null)return;
        float target=impTension?Mathf.Lerp(.45f,.70f,impEscalation):.16f;
        if(DialogueRunner.VoiceIsPlaying)target*=.30f;
        backgroundScore.volume=Mathf.MoveTowards(backgroundScore.volume,target,Time.unscaledDeltaTime*(DialogueRunner.VoiceIsPlaying?.65f:impEscalation>0?.16f:.09f));
    }
    public void CutAudioForBlackout()
    {
        blackoutAudio=true;impTension=false;impEscalation=0;interruptedLoops.Clear();
        foreach(var source in FindObjectsOfType<AudioSource>())
        {
            if(source.isPlaying&&source.loop)interruptedLoops.Add(new LoopState{source=source,volume=source==backgroundScore?.16f:source.volume,sample=source.timeSamples});
            source.Stop();
        }

    }
    public IEnumerator RestoreAudioAfterBlackout()
    {
        // The score must return even if its loop was not playing at the blackout instant.
        if(backgroundScore!=null&&backgroundScore.clip!=null&&!interruptedLoops.Exists(loop=>loop.source==backgroundScore))
            interruptedLoops.Add(new LoopState{source=backgroundScore,volume=.16f,sample=0});
        foreach(var loop in interruptedLoops)if(loop.source!=null&&loop.source.clip!=null)
        {loop.source.volume=0;loop.source.Play();loop.source.timeSamples=Mathf.Clamp(loop.sample,0,loop.source.clip.samples-1);}
        for(float t=0;t<1;)
        {
            if(RoomSettingsUI.IsOpen){yield return null;continue;}
            t=Mathf.Min(1,t+Time.unscaledDeltaTime/10f);
            float fade=Mathf.SmoothStep(0,1,t);
            foreach(var loop in interruptedLoops)if(loop.source!=null)loop.source.volume=loop.volume*fade;
            yield return null;
        }
        foreach(var loop in interruptedLoops)if(loop.source!=null)loop.source.volume=loop.volume;
        interruptedLoops.Clear();blackoutAudio=false;
    }
    private void StartSoundtrack()
    {
        backgroundScore=gameObject.AddComponent<AudioSource>();backgroundScore.playOnAwake=false; backgroundScore.loop=true;
        backgroundScore.clip=Resources.Load<AudioClip>("RoomAudio/BackgroundScore");backgroundScore.volume=.16f;
        if(backgroundScore.clip!=null)backgroundScore.Play();
    }

    private float finalFade;
    private bool freeRoamAfterEnding;
    private void ContinueAfterEnding()
    {
        freeRoamAfterEnding=true;finalFade=0;guest=null;order=null;selected=null;
        afterDialogue=null;dialogue.EndDialogue();movement.ResetZoom();movement.enabled=true;Mode="room";
    }
    private void DrawFinale()
    {
        GUI.color=new Color(0,0,0,finalFade);GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.whiteTexture);GUI.color=Color.white;
        if(finalFade<1)return;
        GameUiArt.Draw("logo",new Rect(Screen.width*.28f,Screen.height*.09f,Screen.width*.44f,Screen.height*.36f));
        float s=RoomReadableUi.Scale;
        GUI.Label(new Rect(Screen.width*.18f,Screen.height*.49f,Screen.width*.64f,48*s),"Демоверсия окончена",ReaderCaption(30*s));
        var text=ReaderCaption(23*s);text.fontStyle=FontStyle.Normal;text.wordWrap=true;
        GUI.Label(new Rect(Screen.width*.22f,Screen.height*.59f,Screen.width*.56f,Screen.height*.23f),
            "За дверью лавки остались незаконченные письма.\nСумеет ли писарь вернуть своё место дома?\nКто такой Имп — и что скрыто во втором экземпляре договора?",text);
        if(GameUiArt.Button("continue",new Rect(Screen.width*.28f,Screen.height*.86f,Screen.width*.20f,65*s),"Продолжить"))ContinueAfterEnding();
        if(GameUiArt.Button("exit",new Rect(Screen.width*.52f,Screen.height*.86f,Screen.width*.20f,65*s),"Выход"))Application.Quit();
    }

    private void DrawWelcomeScreen()
    {
        GUI.color=new Color(0,0,0,.78f);GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.whiteTexture);GUI.color=Color.white;
        float scale=RoomReadableUi.Scale;
        var logo=new Rect(Screen.width*.25f,Screen.height*.045f,Screen.width*.50f,Screen.height*.38f);
        if(!GameUiArt.Draw("logo",logo))
        {
            var title=ReaderCaption(70*scale);GUI.Label(logo,"PostScriptum",title);
        }
        GUI.Label(new Rect(Screen.width*.2f,Screen.height*.43f,Screen.width*.6f,42*scale),"Лавка писем и воспоминаний",ReaderCaption(26*scale));
        var line=ReaderCaption(19*scale);line.fontStyle=FontStyle.Normal;
        GUI.Label(new Rect(Screen.width*.23f,Screen.height*.49f,Screen.width*.54f,65*scale),"Чужие письма хранят чужие воспоминания.\nНекоторые из них — ваши.",line);
        float width=Mathf.Min(420*scale,Screen.width*.4f),height=82*scale;
        Rect start=new Rect((Screen.width-width)*.5f,Screen.height*.62f,width,height);
        if(GameUiArt.Button("start",start,"Начать игру"))Begin(false);
        if(File.Exists(SavePath)&&GameUiArt.Button("continue",new Rect(start.x,Screen.height*.735f,width,height),"Продолжить"))Begin(true);
        if(GameUiArt.Button("exit",new Rect(start.x,Screen.height*.85f,width,height),"Выход"))Application.Quit();
    }
}
