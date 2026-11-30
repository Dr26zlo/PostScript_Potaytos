using UnityEngine;

// A small additive halo; the original character sprite remains unchanged.
[DefaultExecutionOrder(500)]
public sealed class SpriteHalo : MonoBehaviour
{
    private static Sprite softDisc;
    private SpriteRenderer source,halo;
    private Material material;
    private Color tint;
    public static void Attach(SpriteRenderer source,Vector2 topLeftUv,Vector2 size,Color tint,string label)
    {
        if(source==null)return;
        if(softDisc==null)
        {
            const int sizePx=64;
            var texture=new Texture2D(sizePx,sizePx,TextureFormat.RGBA32,false);
            texture.wrapMode=TextureWrapMode.Clamp;
            var pixels=new Color32[sizePx*sizePx];
            for(int y=0;y<sizePx;y++)for(int x=0;x<sizePx;x++)
            {
                float r=new Vector2(x-31.5f,y-31.5f).magnitude/32;
                float alpha=.65f*Mathf.Exp(-r*r*5)*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.55f,1,r)));
                pixels[y*sizePx+x]=new Color32(255,255,255,(byte)Mathf.RoundToInt(alpha*255));
            }
            texture.SetPixels32(pixels);texture.Apply(false,true);
            softDisc=Sprite.Create(texture,new Rect(0,0,sizePx,sizePx),new Vector2(.5f,.5f),sizePx);
        }
        var obj=new GameObject(label);obj.transform.SetParent(source.transform,false);
        Sprite sprite=source.sprite;
        obj.transform.localPosition=new Vector3((topLeftUv.x*sprite.rect.width-sprite.pivot.x)/sprite.pixelsPerUnit,
            ((1-topLeftUv.y)*sprite.rect.height-sprite.pivot.y)/sprite.pixelsPerUnit,-.005f);
        obj.transform.localScale=new Vector3(size.x,size.y,1);
        var effect=obj.AddComponent<SpriteHalo>();effect.source=source;effect.tint=tint;
        effect.halo=obj.AddComponent<SpriteRenderer>();effect.halo.sprite=softDisc;
        effect.material=new Material(Resources.Load<Shader>("Demo/UI/SpriteHalo"));effect.halo.sharedMaterial=effect.material;
        effect.halo.sortingLayerID=source.sortingLayerID;effect.halo.sortingOrder=source.sortingOrder+1;
        effect.LateUpdate();
    }
    public void SetAnchor(Vector2 topLeftUv)
    {
        if(source==null||source.sprite==null)return;var sprite=source.sprite;
        transform.localPosition=new Vector3((topLeftUv.x*sprite.rect.width-sprite.pivot.x)/sprite.pixelsPerUnit,
            ((1-topLeftUv.y)*sprite.rect.height-sprite.pivot.y)/sprite.pixelsPerUnit,-.005f);
    }
    private void LateUpdate()
    {
        if(source==null||halo==null)return;
        halo.enabled=source.enabled;
        var color=tint;color.a*=source.color.a*(.96f+.04f*Mathf.Sin(Time.time*1.8f));halo.color=color;
    }
    private void OnDestroy(){if(material!=null)Destroy(material);}
}
