using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DefaultExecutionOrder(-200)]
public sealed class RoomSettingsUI : MonoBehaviour
{
    private const string VolumeKey = "PostScriptum.MasterVolume";
    private static RoomSettingsUI instance;
    private GameObject modal;
    private RectTransform gearRect, shelfRect, mapRect;
    private Button mapButton,shelfButton;
    private float mapArrival;private bool mapAcquired;
    private bool previousAudioPause;
    private float previousTimeScale;
    private bool ownsPause;
    private int closedFrame = -1;
    public static bool IsOpen => instance != null && instance.modal != null && instance.modal.activeSelf;

    public static bool BlocksPointer
    {
        get
        {
            if (instance == null) return false;
            return IsOpen || instance.closedFrame == Time.frameCount ||
                RectTransformUtility.RectangleContainsScreenPoint(instance.gearRect, Input.mousePosition) ||
                RectTransformUtility.RectangleContainsScreenPoint(instance.shelfRect, Input.mousePosition) ||
                (instance.mapRect.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(instance.mapRect, Input.mousePosition)) || BookmarkNavigation.Hit;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        SceneManager.sceneLoaded -= Install;
        SceneManager.sceneLoaded += Install;
    }

    private static void Install(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != "SampleScene" || instance != null) return;
        new GameObject("Настройки и полка").AddComponent<RoomSettingsUI>();
    }

    private void Awake()
    {
        instance = this;
        AudioListener.volume = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey, 1f));
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32000;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = .8f;
        gameObject.AddComponent<GraphicRaycaster>();
        if (FindObjectOfType<EventSystem>() == null)
            new GameObject("UI EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

        var gear = ImageButton("Настройки", transform, "gear", new Vector2(1790, 70), new Vector2(78, 78));
        gear.onClick.AddListener(Open);
        gearRect = (RectTransform)gear.transform;
        gearRect.anchorMin = gearRect.anchorMax = Vector2.one;
        gearRect.anchoredPosition = new Vector2(-80, -70);
        var shelf = ImageButton("Полка предметов", transform, "shelf", new Vector2(1685, 70), new Vector2(90, 82));
        shelfButton=shelf;
        shelf.onClick.AddListener(()=>DemoDirector.Instance?.OpenShelves());
        shelfRect = (RectTransform)shelf.transform;
        shelfRect.anchorMin = shelfRect.anchorMax = Vector2.one;
        shelfRect.anchoredPosition = new Vector2(-185, -70);
        mapButton=ImageButton("Карта города",transform,"map",new Vector2(1580,70),new Vector2(94,82));
        mapRect=(RectTransform)mapButton.transform;
        mapRect.anchorMin=mapRect.anchorMax=Vector2.one;
        mapRect.anchoredPosition=new Vector2(-290,-70);
        mapButton.onClick.AddListener(()=>DemoDirector.Instance?.OpenMap());
        mapRect.gameObject.SetActive(false);
        gameObject.AddComponent<BookmarkNavigation>();gameObject.AddComponent<GameCursor>();
        BuildModal();
    }

    private static RectTransform Rect(string name, Transform parent, Vector2 position, Vector2 size)
    {
        var item = new GameObject(name, typeof(RectTransform));
        var rect = (RectTransform)item.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
        rect.pivot = new Vector2(.5f, .5f);
        rect.anchoredPosition = new Vector2(position.x, -position.y);
        rect.sizeDelta = size;
        return rect;
    }

    private static Sprite Art(string name) => Resources.Load<Sprite>("Demo/UI/Settings/" + name);

    private static Image Picture(string name, Transform parent, string asset, Vector2 at, Vector2 size)
    {
        var image = Rect(name, parent, at, size).gameObject.AddComponent<Image>();
        image.sprite = Art(asset);
        image.preserveAspect = true;
        image.raycastTarget = false;
        return image;
    }

    private static Button ImageButton(string name, Transform parent, string asset, Vector2 at, Vector2 size)
    {
        var image = Picture(name, parent, asset, at, size);
        image.raycastTarget = true;
        var button = image.gameObject.AddComponent<Button>();
        UiClickAudio.Hook(button);
        button.targetGraphic = image;
        var colors = button.colors;
        colors.highlightedColor = new Color(.93f, .89f, .82f);
        colors.pressedColor = new Color(.80f, .74f, .65f);
        colors.selectedColor = Color.white;
        button.colors = colors;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        return button;
    }

    private void BuildModal()
    {
        modal = Rect("Панель настроек", transform, Vector2.zero, Vector2.zero).gameObject;
        var bounds = (RectTransform)modal.transform;
        bounds.anchorMin = Vector2.zero;
        bounds.anchorMax = Vector2.one;
        bounds.offsetMin = bounds.offsetMax = Vector2.zero;
        var shade = modal.AddComponent<Image>();
        shade.color = new Color(.015f, .02f, .035f, .82f);

        var content = Rect("Содержимое настроек", modal.transform, Vector2.zero, new Vector2(1920, 1080));
        content.anchorMin = content.anchorMax = new Vector2(.5f, .5f);
        content.anchoredPosition = Vector2.zero;
        Picture("Бумага", content, "panel", new Vector2(960, 540), new Vector2(610, 840));
        Picture("Заголовок", content, "title", new Vector2(960, 255), new Vector2(340, 72));
        Picture("Громкость звука", content, "volume-label", new Vector2(960, 400), new Vector2(315, 54));

        var track = Picture("Регулятор громкости", content, "track", new Vector2(960, 492), new Vector2(432, 34));
        track.raycastTarget = true;
        var handle = Picture("Бегунок", track.transform, "handle", new Vector2(0, 0), new Vector2(52, 52));
        var handleRect = (RectTransform)handle.transform;
        handleRect.anchorMin = handleRect.anchorMax = new Vector2(.5f, .5f);
        handleRect.anchoredPosition = Vector2.zero;
        var area = Rect("Область хода", track.transform, Vector2.zero, Vector2.zero);
        area.anchorMin = Vector2.zero;
        area.anchorMax = Vector2.one;
        area.offsetMin = new Vector2(26, 0);
        area.offsetMax = new Vector2(-26, 0);
        handleRect.SetParent(area, false);
        var slider = track.gameObject.AddComponent<Slider>();
        slider.handleRect = handleRect;
        slider.targetGraphic = handle;
        slider.minValue = 0;
        slider.maxValue = 1;
        slider.SetValueWithoutNotify(AudioListener.volume);
        slider.navigation = new Navigation { mode = Navigation.Mode.None };
        slider.onValueChanged.AddListener(SetVolume);

        var resume = ImageButton("Продолжить", content, "button", new Vector2(960, 678), new Vector2(405, 92));
        Picture("Надпись продолжить", resume.transform, "resume-label", Vector2.zero, new Vector2(255, 54));
        CenterLabel(resume.transform);
        resume.onClick.AddListener(Close);
        var quit = ImageButton("Выйти", content, "button", new Vector2(960, 800), new Vector2(405, 92));
        Picture("Надпись выйти", quit.transform, "quit-label", Vector2.zero, new Vector2(146, 48));
        CenterLabel(quit.transform);
        quit.onClick.AddListener(Quit);
        modal.SetActive(false);
    }

    private static void CenterLabel(Transform button)
    {
        var label = (RectTransform)button.GetChild(0);
        label.anchorMin = label.anchorMax = new Vector2(.5f, .5f);
        label.anchoredPosition = Vector2.zero;
    }

    private static void SetVolume(float value)
    {
        AudioListener.volume = value;
        PlayerPrefs.SetFloat(VolumeKey, value);
    }

    public void Open()
    {
        if (IsOpen) return;
        previousTimeScale = Time.timeScale;
        previousAudioPause = AudioListener.pause;
        ownsPause = true;
        Time.timeScale = 0;
        AudioListener.pause = true;
        modal.SetActive(true);
        modal.transform.SetAsLastSibling();
    }

    public void Close()
    {
        if (!IsOpen) return;
        modal.SetActive(false);
        ownsPause = false;
        Time.timeScale = previousTimeScale;
        AudioListener.pause = previousAudioPause;
        closedFrame = Time.frameCount;
        PlayerPrefs.Save();
    }

    private static void Quit()
    {
        PlayerPrefs.Save();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void Update()
    {
        if (IsOpen && (Input.GetKeyDown(KeyCode.Escape)||BookmarkNavigation.ConsumeClick())) Close();
        var director=DemoDirector.Instance;
        bool toolbar=director!=null&&director.Mode!="welcome"&&director.Mode!="awakening"&&!director.Mode.StartsWith("ending")&&director.Mode!="imp_event";
        gearRect.gameObject.SetActive(toolbar);shelfRect.gameObject.SetActive(toolbar);
        if(director!=null&&director.HasMap&&!mapAcquired){mapAcquired=true;if(director.MapWasRestored)mapArrival=1;}
        bool hasMap=toolbar&&mapAcquired;
        mapRect.gameObject.SetActive(hasMap);
        if(mapAcquired)mapArrival=Mathf.MoveTowards(mapArrival,1,Time.unscaledDeltaTime/0.5f);
        mapRect.anchoredPosition=new Vector2(-290,Mathf.Lerp(90,-70,Mathf.SmoothStep(0,1,mapArrival)));
        bool canBrowse=director!=null&&director.CanOpenMap;
        if(mapButton!=null)mapButton.interactable=canBrowse&&mapArrival>=1;
        if(shelfButton!=null)shelfButton.interactable=canBrowse;
    }

    private void OnDestroy()
    {
        if (ownsPause)
        {
            Time.timeScale = previousTimeScale;
            AudioListener.pause = previousAudioPause;
        }
        if (instance == this) instance = null;
    }
}
