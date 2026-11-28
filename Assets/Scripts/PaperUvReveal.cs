using System;
using UnityEngine;

// Keeps physical exposure separate from story progress: ink fades after the beam leaves,
// while the campaign can remember which evidence the player has actually examined.
public sealed class PaperUvReveal : IDisposable
{
    private const int Width=160, Height=224;
    private readonly float[] exposure=new float[Width*Height];
    private readonly bool[] visited=new bool[Width*Height];
    private readonly Color32[] pixels=new Color32[Width*Height];
    private readonly Texture2D mask;
    private readonly Material material;
    private RenderTexture revealedInk;
    public PaperUvReveal()
    {
        mask=new Texture2D(Width,Height,TextureFormat.RGBA32,false,true);
        mask.wrapMode=TextureWrapMode.Clamp;mask.filterMode=FilterMode.Bilinear;
        material=new Material(Resources.Load<Shader>("Demo/UI/UvInk"));
        material.SetTexture("_MaskTex",mask);
    }
    public void Reset(){Array.Clear(exposure,0,exposure.Length);Array.Clear(visited,0,visited.Length);}
    public void Illuminate(Vector2 cursor,float paperAspect,float radius,bool enabled,float delta)
    {
        float rise=1-Mathf.Exp(-delta*5.5f),fall=1-Mathf.Exp(-delta*8f);
        for(int y=0;y<Height;y++)for(int x=0;x<Width;x++)
        {
            int i=y*Width+x;
            // The mask texture starts at the bottom; GUI coordinates start at the top.
            Vector2 at=new Vector2((x+.5f)/Width,1-(y+.5f)/Height);
            Vector2 distance=at-cursor;distance.y/=paperAspect;
            float target=enabled?1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.48f,1f,distance.magnitude/radius)):0;
            exposure[i]=Mathf.Lerp(exposure[i],target,target>exposure[i]?rise:fall);
            if(exposure[i]>.52f)visited[i]=true;
            pixels[i]=new Color32(255,255,255,(byte)Mathf.RoundToInt(exposure[i]*255));
        }
        mask.SetPixels32(pixels);mask.Apply(false,false);
    }
    public float Coverage(Rect region)
    {
        int total=0,seen=0;
        for(int y=0;y<Height;y++)for(int x=0;x<Width;x++)
        {
            if(!region.Contains(new Vector2((x+.5f)/Width,1-(y+.5f)/Height)))continue;
            total++;if(visited[y*Width+x])seen++;
        }
        return total==0?0:seen/(float)total;
    }
    public void Draw(Rect sheet,Texture2D ink,Rect viewport)
    {
        if(ink==null)return;
        int width=Mathf.Min(ink.width,1536),height=Mathf.RoundToInt(width*ink.height/(float)ink.width);
        if(revealedInk==null||revealedInk.width!=width||revealedInk.height!=height)
        {
            if(revealedInk!=null){revealedInk.Release();UnityEngine.Object.Destroy(revealedInk);}
            revealedInk=new RenderTexture(width,height,0,RenderTextureFormat.ARGB32);
            revealedInk.filterMode=FilterMode.Bilinear;revealedInk.Create();
        }
        var previous=RenderTexture.active;
        bool srgb=GL.sRGBWrite;
        try{Graphics.Blit(ink,revealedInk,material);}
        finally{RenderTexture.active=previous;GL.sRGBWrite=srgb;}
        PaperCanvas.DrawGui(sheet,revealedInk,viewport);
    }
    public void Dispose(){if(revealedInk!=null){revealedInk.Release();UnityEngine.Object.Destroy(revealedInk);}UnityEngine.Object.Destroy(mask);UnityEngine.Object.Destroy(material);}
}

public static class PaperCanvas
{
    public static void DrawGui(Rect sheet,Texture texture,Rect viewport)
    {
        float left=Mathf.Max(sheet.xMin,viewport.xMin),right=Mathf.Min(sheet.xMax,viewport.xMax);
        float top=Mathf.Max(sheet.yMin,viewport.yMin),bottom=Mathf.Min(sheet.yMax,viewport.yMax);
        if(left>=right||top>=bottom)return;
        var dest=Rect.MinMaxRect(left,top,right,bottom);
        var source=new Rect((left-sheet.xMin)/sheet.width,(sheet.yMax-bottom)/sheet.height,dest.width/sheet.width,dest.height/sheet.height);
        GUI.DrawTextureWithTexCoords(dest,texture,source,true);
    }
    // Graphics.DrawTexture preserves the original paper colours. Crop its geometry and
    // UVs explicitly, because unlike GUI.Label it does not obey the scroll-view clip.
    public static void Draw(Rect sheet,Texture2D texture,Rect viewport,Material material)
    {
        float left=Mathf.Max(sheet.xMin,viewport.xMin),right=Mathf.Min(sheet.xMax,viewport.xMax);
        float top=Mathf.Max(sheet.yMin,viewport.yMin),bottom=Mathf.Min(sheet.yMax,viewport.yMax);
        if(left>=right||top>=bottom)return;
        var dest=Rect.MinMaxRect(left,top,right,bottom);
        var source=new Rect((left-sheet.xMin)/sheet.width,(sheet.yMax-bottom)/sheet.height,dest.width/sheet.width,dest.height/sheet.height);
        Graphics.DrawTexture(dest,texture,source,0,0,0,0,Color.white,material);
    }
}
