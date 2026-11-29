using UnityEngine;

// Import the original art unchanged, then normalize it once for a readable native cursor.
public sealed class GameCursor : MonoBehaviour
{
    private Texture2D cursor;
    private void Awake()
    {
        var source=Resources.Load<Texture2D>("Demo/UI/game-cursor");if(source==null)return;
        const int size=32;cursor=new Texture2D(size,size,TextureFormat.RGBA32,false);cursor.name="Курсор PostScriptum 32px";
        var pixels=new Color[size*size];
        for(int y=0;y<size;y++)for(int x=0;x<size;x++)pixels[y*size+x]=source.GetPixelBilinear((x+.5f)/size,(y+.5f)/size);
        cursor.SetPixels(pixels);cursor.Apply(false,false);Apply();
    }
    private void Apply(){if(cursor!=null)Cursor.SetCursor(cursor,new Vector2(1,1),CursorMode.Auto);}
    private void OnApplicationFocus(bool focused){if(focused)Apply();else Cursor.SetCursor(null,Vector2.zero,CursorMode.Auto);}
    private void OnDestroy(){Cursor.SetCursor(null,Vector2.zero,CursorMode.Auto);if(cursor!=null)Destroy(cursor);}
}
