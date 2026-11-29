using System.IO;
using UnityEngine;

public sealed partial class DemoDirector
{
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
