using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

public sealed class CollectedShelfView : MonoBehaviour
{
    private readonly List<DemoReward> rewards=new List<DemoReward>();
    private Action closed;private Action<DemoReward> inspect;
    private DemoReward selected;
    private Material artwork;
    private GameObject closeupRoot;private RectTransform closeupRect;
    public bool IsOpen{get;private set;}
    public void Open(IEnumerable<DemoReward> collected,Action onClose,Action<DemoReward> onInspect)
    {rewards.Clear();rewards.AddRange(collected);closed=onClose;inspect=onInspect;selected=null;IsOpen=true;}
    public void Select(DemoReward reward)
    {
        ClearSelection();selected=reward;
        var texture=Resources.Load<Texture2D>("Demo/UI/ShelfCloseups/"+reward.Key);if(texture==null)return;
        closeupRoot=new GameObject("Осмотр награды",typeof(Canvas));
        var canvas=closeupRoot.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=2000;
        var shade=new GameObject("Чёрные поля",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image));shade.transform.SetParent(closeupRoot.transform,false);
        var bounds=(RectTransform)shade.transform;bounds.anchorMin=Vector2.zero;bounds.anchorMax=Vector2.one;bounds.offsetMin=bounds.offsetMax=Vector2.zero;
        shade.GetComponent<Image>().color=Color.black;shade.GetComponent<Image>().raycastTarget=false;
        var picture=new GameObject("Полка с предметом",typeof(RectTransform),typeof(CanvasRenderer),typeof(RawImage));picture.transform.SetParent(closeupRoot.transform,false);
        closeupRect=(RectTransform)picture.transform;closeupRect.anchorMin=closeupRect.anchorMax=new Vector2(.5f,.5f);
        var image=picture.GetComponent<RawImage>();image.texture=texture;image.raycastTarget=false;
        if(artwork==null)artwork=new Material(Resources.Load<Shader>("Demo/UI/OriginalImage"));image.material=artwork;
    }
    public void ClearSelection(){selected=null;if(closeupRoot!=null)Destroy(closeupRoot);closeupRoot=null;closeupRect=null;}
    private void LateUpdate()
    {
        if(closeupRect!=null)closeupRect.sizeDelta=DemoDirector.FitImage(new Rect(0,0,Screen.width,Screen.height),1.5f).size;
    }
    public void Close(){IsOpen=false;ClearSelection();var callback=closed;closed=null;callback?.Invoke();}
    private static Rect SpriteSource(Sprite sprite,out float aspect)
    {
        var opaque=SpriteHit.OpaqueBounds(sprite);
        Vector2 min=(Vector2)opaque.min*sprite.pixelsPerUnit+sprite.pivot;
        Vector2 size=(Vector2)opaque.size*sprite.pixelsPerUnit;
        aspect=size.x/size.y;
        return new Rect((sprite.rect.x+min.x)/sprite.texture.width,(sprite.rect.y+min.y)/sprite.texture.height,
            size.x/sprite.texture.width,size.y/sprite.texture.height);
    }
    private void DrawReward(DemoReward reward,Rect area)
    {
        Sprite sprite=reward.ShelfSprite;if(sprite==null)return;
        Rect source=SpriteSource(sprite,out float aspect);
        if(artwork==null)artwork=new Material(Resources.Load<Shader>("Demo/UI/OriginalImage"));
        if(Event.current.type!=EventType.Repaint)return;
        Rect fitted=DemoDirector.FitImage(area,aspect);
        if(reward.Key!="clock"){Graphics.DrawTexture(fitted,sprite.texture,source,0,0,0,0,Color.white,artwork);return;}
        var face=reward.GetComponentsInChildren<SpriteRenderer>(true).First(r=>r.sprite==sprite);
        Bounds bounds=SpriteHit.OpaqueBounds(sprite);
        GL.PushMatrix();
        try
        {
            GL.LoadPixelMatrix(0,Screen.width,Screen.height,0);
            foreach(var part in reward.GetComponentsInChildren<SpriteRenderer>(true).Where(r=>r.sprite!=null&&r.GetComponent<SpriteHalo>()==null).OrderBy(r=>r.sortingOrder))
            {
                Sprite item=part.sprite;Rect uv=item.rect;Bounds local=item.bounds;
                var corners=new[]{new Vector2(local.min.x,local.min.y),new Vector2(local.max.x,local.min.y),new Vector2(local.max.x,local.max.y),new Vector2(local.min.x,local.max.y)};
                artwork.SetTexture("_MainTex",item.texture);artwork.SetPass(0);GL.Begin(GL.QUADS);
                for(int i=0;i<4;i++)
                {
                    Vector3 at=face.transform.InverseTransformPoint(part.transform.TransformPoint(corners[i]));
                    GL.TexCoord2((i==0||i==3?uv.xMin:uv.xMax)/item.texture.width,(i<2?uv.yMin:uv.yMax)/item.texture.height);
                    GL.Vertex3(fitted.x+(at.x-bounds.min.x)/bounds.size.x*fitted.width,fitted.y+(bounds.max.y-at.y)/bounds.size.y*fitted.height,0);
                }
                GL.End();
            }
        }
        finally{GL.PopMatrix();}
    }
    private void OnGUI()
    {
        if(!IsOpen||RoomSettingsUI.IsOpen)return;
        if(closeupRoot!=null)
        {
            if(RoomReadableUi.BackButton())DemoDirector.Instance.CloseShelfReward();
            return;
        }
        var background=Resources.Load<Texture2D>("Demo/UI/shelves-background");
        Rect frame=DemoDirector.FitImage(new Rect(0,0,Screen.width,Screen.height),background.width/(float)background.height);
        GUI.color=Color.black;GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.whiteTexture);GUI.color=Color.white;
        GameUiArt.DrawTexture(background,frame);
        foreach(var reward in rewards)
        {
            int row=reward.Key=="glass_fish"||reward.Key=="empty_frame"?0:reward.Key=="paper_tram"||reward.Key=="sluice_token"?1:2;
            float x=reward.Key=="clock"?.5f:reward.Key=="glass_fish"||reward.Key=="paper_tram"?.35f:.65f;
            float y=row==0?.29f:row==1?.55f:.795f;
            var area=new Rect(frame.x+frame.width*(x-.085f),frame.y+frame.height*(y-.19f),frame.width*.17f,frame.height*.19f);
            // Anchor the visible bottom of each collectible to the shelf board.
            SpriteSource(reward.ShelfSprite,out float aspect);
            Rect fitted=DemoDirector.FitImage(area,aspect);fitted.y=area.yMax-fitted.height;
            DrawReward(reward,fitted);
            if(selected==null&&UiClickAudio.Button(fitted,new GUIContent("",reward.Title),GUIStyle.none))inspect?.Invoke(reward);
        }
        if(selected!=null)
        {
            GUI.color=new Color(0,0,0,.74f);GUI.DrawTexture(frame,Texture2D.whiteTexture);GUI.color=Color.white;
            var closeup=Resources.Load<Texture2D>("Demo/UI/ShelfCloseups/"+selected.Key);
            if(closeup!=null)GameUiArt.DrawTexture(closeup,new Rect(0,0,Screen.width,Screen.height),true);
            else DrawReward(selected,new Rect(Screen.width*.30f,Screen.height*.13f,Screen.width*.40f,Screen.height*.57f));
        }
        if(RoomReadableUi.BackButton())
        {
            if(selected!=null)DemoDirector.Instance.CloseShelfReward();else Close();
        }
    }
    private void OnDestroy(){if(artwork!=null)Destroy(artwork);if(closeupRoot!=null)Destroy(closeupRoot);}
}
