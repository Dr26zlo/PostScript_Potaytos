using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Only earned objects enter this gallery; each entry is one complete painted scene.
public sealed class CollectedShelfView : MonoBehaviour
{
    private readonly List<DemoReward> rewards=new List<DemoReward>();
    private Action closed;private Action<DemoReward> inspect;
    private GameObject galleryRoot;
    private RawImage current,incoming;
    private Material spotlight,arrowMaterial;
    private Texture2D arrow;
    private Rect arrowCrop;
    private int index;
    private bool sliding;
    private float shakeLeft=-10,shakeRight=-10;
    public bool IsOpen{get;private set;}
    public int SelectedIndex=>index;
    public int Count=>rewards.Count;
    public void Open(IEnumerable<DemoReward> collected,Action onClose,Action<DemoReward> onInspect)
    {
        rewards.Clear();rewards.AddRange(collected);closed=onClose;inspect=onInspect;index=0;IsOpen=true;
        galleryRoot=new GameObject("Галерея полученных предметов",typeof(Canvas));
        var canvas=galleryRoot.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=2000;
        var shade=new GameObject("Темнота вокруг предмета",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image));shade.transform.SetParent(galleryRoot.transform,false);
        var rect=(RectTransform)shade.transform;rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;
        shade.GetComponent<Image>().color=Color.black;shade.GetComponent<Image>().raycastTarget=false;
        spotlight=new Material(Resources.Load<Shader>("Demo/UI/GallerySpotlight"));spotlight.SetTexture("_SpotTex",Resources.Load<Texture2D>("Demo/UI/gallery-light"));
        current=Picture("Текущий предмет");incoming=Picture("Следующий предмет");incoming.gameObject.SetActive(false);
        if(rewards.Count>0)current.texture=SceneFor(rewards[0]);else current.gameObject.SetActive(false);
        arrow=Resources.Load<Texture2D>("Demo/UI/gallery-arrow");
        var crop=Resources.Load<TextAsset>("Demo/UI/GalleryArrow");if(crop!=null){var r=JsonUtility.FromJson<ArrowBounds>(crop.text);arrowCrop=new Rect(r.x,r.y,r.width,r.height);}
    }
    [Serializable] private class ArrowBounds {public float x,y,width,height;}
    private RawImage Picture(string title)
    {
        var go=new GameObject(title,typeof(RectTransform),typeof(CanvasRenderer),typeof(RawImage));go.transform.SetParent(galleryRoot.transform,false);
        var rect=(RectTransform)go.transform;rect.anchorMin=rect.anchorMax=new Vector2(.5f,.5f);
        var picture=go.GetComponent<RawImage>();picture.material=spotlight;picture.raycastTarget=false;return picture;
    }
    private static Texture2D SceneFor(DemoReward reward)=>Resources.Load<Texture2D>("Demo/UI/ShelfCloseups/"+reward.Key);
    public void Select(DemoReward reward)
    {
        int found=rewards.IndexOf(reward);if(found>=0&&!sliding){index=found;current.texture=SceneFor(reward);}
    }
    public void ClearSelection(){} // Closing a description keeps the same gallery page.
    public bool Navigate(int direction)
    {
        if(!IsOpen||sliding)return false;
        int next=index+direction;
        if(next<0||next>=rewards.Count)
        {if(direction<0)shakeLeft=Time.unscaledTime;else shakeRight=Time.unscaledTime;return false;}
        if(DemoDirector.Instance.Mode=="shelf_reward")DemoDirector.Instance.CloseShelfReward();
        StartCoroutine(Slide(next,direction));return true;
    }
    private IEnumerator Slide(int next,int direction)
    {
        sliding=true;incoming.texture=SceneFor(rewards[next]);incoming.gameObject.SetActive(true);
        const float duration=.48f;
        for(float t=0;t<duration;)
        {
            if(RoomSettingsUI.IsOpen){yield return null;continue;}
            t+=Time.unscaledDeltaTime;
            float x=1-Mathf.Pow(1-Mathf.Clamp01(t/duration),3);
            current.rectTransform.anchoredPosition=Vector2.left*(Screen.width*direction*x);
            incoming.rectTransform.anchoredPosition=Vector2.right*(Screen.width*direction*(1-x));
            yield return null;
        }
        var old=current;current=incoming;incoming=old;incoming.gameObject.SetActive(false);
        current.rectTransform.anchoredPosition=Vector2.zero;index=next;sliding=false;
    }
    private void LateUpdate()
    {
        if(!IsOpen)return;
        var size=DemoDirector.FitImage(new Rect(0,0,Screen.width,Screen.height),1.5f).size;
        current.rectTransform.sizeDelta=incoming.rectTransform.sizeDelta=size;
    }
    public void Close()
    {
        StopAllCoroutines();sliding=false;IsOpen=false;
        if(galleryRoot!=null)Destroy(galleryRoot);galleryRoot=null;
        if(spotlight!=null)Destroy(spotlight);spotlight=null;
        var callback=closed;closed=null;callback?.Invoke();
    }
    private void Arrow(Rect area,bool left,float since)
    {
        area.x+=Mathf.Sin((Time.unscaledTime-since)*55)*9*RoomReadableUi.Scale*Mathf.Clamp01(1-(Time.unscaledTime-since)/.32f);
        if(arrow!=null&&Event.current.type==EventType.Repaint)
        {
            if(arrowMaterial==null)arrowMaterial=new Material(Resources.Load<Shader>("Demo/UI/OriginalImage"));
            var dest=DemoDirector.FitImage(area,arrowCrop.width/arrowCrop.height);
            var uv=new Rect((left?arrowCrop.xMax:arrowCrop.x)/arrow.width,1-arrowCrop.yMax/arrow.height,(left?-1:1)*arrowCrop.width/arrow.width,arrowCrop.height/arrow.height);
            Graphics.DrawTexture(dest,arrow,uv,0,0,0,0,Color.white,arrowMaterial);
        }
        if(UiClickAudio.Button(area,GUIContent.none,GUIStyle.none))Navigate(left?-1:1);
    }
    private void OnGUI()
    {
        if(!IsOpen||RoomSettingsUI.IsOpen)return;
        float s=RoomReadableUi.Scale;
        if(rewards.Count==0)
        {
            var text=RoomReadableUi.PaperLabel(Mathf.RoundToInt(27*s));text.alignment=TextAnchor.MiddleCenter;RoomReadableUi.SetTextColor(text,new Color(.85f,.81f,.72f));
            GUI.Label(new Rect(Screen.width*.2f,Screen.height*.4f,Screen.width*.6f,100*s),"Пока здесь пусто.\nЗдесь появятся предметы, полученные за заказы.",text);
        }
        else if(!sliding&&DemoDirector.Instance.Mode=="shelves")
        {
            var title=RoomReadableUi.PaperLabel(Mathf.RoundToInt(22*s));title.alignment=TextAnchor.MiddleCenter;RoomReadableUi.SetTextColor(title,new Color(.9f,.85f,.74f));
            GUI.Label(new Rect(Screen.width*.25f,Screen.height*.88f,Screen.width*.5f,45*s),rewards[index].Title,title);
            if(GUI.Button(new Rect(Screen.width*.27f,Screen.height*.19f,Screen.width*.46f,Screen.height*.55f),GUIContent.none,GUIStyle.none))inspect?.Invoke(rewards[index]);
        }
        Arrow(new Rect(35*s,Screen.height*.45f,82*s,78*s),true,shakeLeft);
        Arrow(new Rect(Screen.width-117*s,Screen.height*.45f,82*s,78*s),false,shakeRight);
        if(RoomReadableUi.BackButton()){if(DemoDirector.Instance.Mode=="shelf_reward")DemoDirector.Instance.CloseShelfReward();else Close();}
    }
    private void OnDestroy(){if(galleryRoot!=null)Destroy(galleryRoot);if(spotlight!=null)Destroy(spotlight);if(arrowMaterial!=null)Destroy(arrowMaterial);}
}
