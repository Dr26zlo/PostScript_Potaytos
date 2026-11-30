using UnityEngine;
using UnityEngine.UI;

// One physical bookmark for every view, independent of each view's canvas scale.
[DefaultExecutionOrder(-1000)]
public sealed class BookmarkNavigation : MonoBehaviour
{
    private static BookmarkNavigation instance;
    private RectTransform bookmark;
    private GameObject navigationRoot;
    private Button button;
    private float progress;
    private int clickedFrame=-10;
    public static Rect Area
    {
        get {float scale=Screen.height/720f;return new Rect(18*scale,0,78*scale,100*scale);}
    }
    public static bool Hit => instance!=null&&instance.progress>.01f&&Area.Contains(new Vector2(Input.mousePosition.x,Screen.height-Input.mousePosition.y));
    public static bool ConsumeClick()
    {
        if(instance==null||Time.frameCount-instance.clickedFrame>1)return false;
        instance.clickedFrame=-10;return true;
    }
    private void Update()
    {
        if(progress>.01f&&Input.GetKeyDown(KeyCode.Escape))clickedFrame=Time.frameCount;
    }
    private void Awake()
    {
        instance=this;
        var root=new GameObject("Общая закладка назад",typeof(Canvas),typeof(GraphicRaycaster));navigationRoot=root;
        var canvas=root.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=32755;
        var go=new GameObject("Назад",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image),typeof(Button));go.transform.SetParent(root.transform,false);
        bookmark=(RectTransform)go.transform;bookmark.anchorMin=bookmark.anchorMax=new Vector2(0,1);bookmark.pivot=new Vector2(0,1);
        var image=go.GetComponent<Image>();image.sprite=Resources.Load<Sprite>("Demo/UI/back-bookmark");image.preserveAspect=true;image.color=new Color(1,1,1,0);
        button=go.GetComponent<Button>();UiClickAudio.Hook(button);button.onClick.AddListener(()=>clickedFrame=Time.frameCount);
    }
    private void LateUpdate()
    {
        var d=DemoDirector.Instance;
        bool show=RoomSettingsUI.IsOpen;
        if(d!=null&&!show)
        {
            string mode=d.Mode;
            show=mode=="journal"||mode=="archive"||mode=="document"||mode=="puzzle"||mode=="memory"||mode=="reward"||mode=="shelves"||mode=="shelf_reward";
            if(mode=="room")
            {
                var machine=FindObjectOfType<TypewriterStation>();var camera=Camera.main!=null?Camera.main.GetComponent<CameraMovement>():null;
                show=(machine!=null&&machine.IsFocused)||(camera!=null&&camera.HasFocus)||d.HasClientDialogue;
            }
        }
        progress=Mathf.MoveTowards(progress,show?1:0,Time.unscaledDeltaTime/.3f);
        Rect area=Area;bookmark.sizeDelta=area.size;
        bookmark.anchoredPosition=new Vector2(area.x,Mathf.Lerp(area.height+4,0,Mathf.SmoothStep(0,1,progress)));
        button.interactable=progress>.01f;
        bookmark.gameObject.SetActive(progress>0);
    }
    private void OnGUI()
    {
        if(progress<=0)return;
        GUI.depth=-32000;
        var area=Area;area.y=-Mathf.Lerp(area.height+4,0,Mathf.SmoothStep(0,1,progress));
        GameUiArt.DrawTexture(Resources.Load<Texture2D>("Demo/UI/back-bookmark"),area,true);
    }
    private void OnDestroy(){if(instance==this)instance=null;if(navigationRoot!=null)Destroy(navigationRoot);}
}
