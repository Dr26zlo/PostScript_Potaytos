using UnityEngine;
using System;
using System.Collections.Generic;

// Shared colour-preserving renderer for the generated interface textures.
public static class GameUiArt
{
    [Serializable] private class Catalog {public Frame[] frames;}
    [Serializable] private class Frame {public string key;public float[] rect;}
    private static readonly Dictionary<string,Rect> frames=new Dictionary<string,Rect>();
    private static Material material,logoMaterial;
    private static bool catalogLoaded;
    public static Texture2D Load(string name)=>Resources.Load<Texture2D>("Demo/UI/Production/"+name);
    public static bool Draw(string name,Rect area,bool fit=true)
    {
        var texture=Load(name);if(texture==null)return false;
        if(Event.current.type!=EventType.Repaint)return true;
        if(material==null)material=new Material(Resources.Load<Shader>("Demo/UI/OriginalImage"));
        if(!catalogLoaded)
        {
            catalogLoaded=true;var json=Resources.Load<TextAsset>("Demo/UI/Production/Layout");
            if(json!=null)foreach(var frame in JsonUtility.FromJson<Catalog>(json.text).frames)
                frames[frame.key]=new Rect(frame.rect[0],frame.rect[1],frame.rect[2],frame.rect[3]);
        }
        Rect crop=frames.TryGetValue(name,out var bounds)?bounds:new Rect(0,0,texture.width,texture.height);
        Rect destination=fit?DemoDirector.FitImage(area,crop.width/crop.height):area;
        Rect uv=new Rect(crop.x/texture.width,1-crop.yMax/texture.height,crop.width/texture.width,crop.height/texture.height);
        var shaderMaterial=material;
        if(name=="logo")
        {
            if(logoMaterial==null)logoMaterial=new Material(Resources.Load<Shader>("Demo/UI/LogoWhiteToAlpha"));
            shaderMaterial=logoMaterial;
        }
        Graphics.DrawTexture(destination,texture,uv,0,0,0,0,Color.white,shaderMaterial);return true;
    }

    public static void DrawTexture(Texture2D texture,Rect area,bool fit=false)
    {
        if(texture==null||Event.current.type!=EventType.Repaint)return;
        if(material==null)material=new Material(Resources.Load<Shader>("Demo/UI/OriginalImage"));
        PaperCanvas.Draw(fit?DemoDirector.FitImage(area,texture.width/(float)texture.height):area,texture,area,material);
    }
    public static bool LabelButton(string name,Rect area,string label)
    {
        Draw(name,area,false);
        var style=RoomReadableUi.PaperLabel(Mathf.RoundToInt(24*RoomReadableUi.Scale),FontStyle.Bold);style.alignment=TextAnchor.MiddleCenter;
        RoomReadableUi.SetTextColor(style,new Color(.94f,.88f,.72f));GUI.Label(area,label,style);
        return UiClickAudio.Button(area,GUIContent.none,GUIStyle.none);
    }
    public static bool Button(string name,Rect area,string fallback)
    {
        if(!Draw(name,area))return RoomReadableUi.PaperButton(area,fallback);
        return UiClickAudio.Button(area,new GUIContent("",fallback),GUIStyle.none);
    }
}
