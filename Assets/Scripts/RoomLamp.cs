using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
public sealed class RoomLamp : MonoBehaviour
{
    private SpriteRenderer lamp, wallSwitch;
    private CameraMovement cameraMovement;
    public bool IsOn => isOn;
    private Sprite litSprite, unlitSprite;
    private Light2D roomLight, shadeLight;
    private Light2D windowLight, moonLight, moonBeam;
    private Sprite moonCookie;
    private Texture2D moonMask;
    private readonly List<Light2D> moonFill = new List<Light2D>();
    private InteractiveObject interaction;
    private Camera roomCamera;
    private AudioSource audioSource;
    private AudioClip switchOnSound, switchOffSound;
    private bool isOn;
    private bool storyBroken,disturbing,retrying;
    private Vector3 fixtureRest,fixturePivot,beamRest,shadeRest;
    private Quaternion fixtureRotation,beamRotation;
    private readonly List<Light2D> accentLights = new List<Light2D>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void RegisterSceneHook()
    {
        SceneManager.sceneLoaded -= InstallInScene;
        SceneManager.sceneLoaded += InstallInScene;
    }

    private static void InstallInScene(Scene scene, LoadSceneMode mode)
    {
        Camera camera = Camera.main;
        if (camera == null || camera.gameObject.scene != scene || camera.GetComponent<CameraMovement>() == null)
            return;

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            Transform fixtures = root.transform.Find("Освещение");
            if (fixtures == null) continue;
            Transform lit = fixtures.Find("Включённая лампа");
            Transform unlit = fixtures.Find("Выключенная лампа");
            if (lit == null || unlit == null || fixtures.GetComponent<RoomLamp>() != null) continue;
            var litRenderer = lit.GetComponent<SpriteRenderer>();
            var unlitRenderer = unlit.GetComponent<SpriteRenderer>();
            if (litRenderer == null || unlitRenderer == null) continue;

            var controller = fixtures.gameObject.AddComponent<RoomLamp>();
            controller.Configure(camera, root, litRenderer, unlitRenderer);
            break;
        }
    }

    private void Configure(Camera camera, GameObject room, SpriteRenderer lit, SpriteRenderer unlit)
    {
        roomCamera = camera;
        lamp = lit;
        litSprite = lit.sprite;
        unlitSprite = unlit.sprite;
        isOn = lit.gameObject.activeSelf;
        unlit.gameObject.SetActive(false);
        lit.gameObject.SetActive(true);

        cameraMovement = camera.GetComponent<CameraMovement>();
        Sprite switchSprite = Resources.Load<Sprite>("RoomStations/WallSwitch");
        var switchObject = new GameObject("Выключатель на стене");
        switchObject.transform.SetParent(room.transform, false);
        switchObject.transform.localPosition = new Vector3(-2.25f, -.45f, 0);
        wallSwitch = switchObject.AddComponent<SpriteRenderer>();
        wallSwitch.sprite = switchSprite;
        wallSwitch.sortingLayerID = lamp.sortingLayerID;
        wallSwitch.sortingOrder = 60;
        if (switchSprite != null) switchObject.transform.localScale = Vector3.one * (0.62f / switchSprite.bounds.size.x);
        switchObject.AddComponent<BoxCollider2D>();
        interaction = switchObject.AddComponent<InteractiveObject>();
        interaction.UseAutomaticMouseClicks = false;
        if (interaction.onClick == null) interaction.onClick = new UnityEvent();
        interaction.onClick.AddListener(Toggle);

        audioSource = lamp.gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        switchOnSound = Resources.Load<AudioClip>("RoomAudio/LampOn");
        switchOffSound = Resources.Load<AudioClip>("RoomAudio/LampOff");

        Material litMaterial = Resources.Load<Material>("RoomLighting/RoomSpriteLit");
        if (litMaterial != null)
        {
            foreach (SpriteRenderer sprite in room.GetComponentsInChildren<SpriteRenderer>(true))
            {
                Material material = sprite.sharedMaterial;
                if (material == null || material.shader.name == "Sprites/Default" || material.shader.name.Contains("Sprite-Unlit"))
                    sprite.sharedMaterial = litMaterial;
            }
        }

        foreach (Light2D ambient in FindObjectsOfType<Light2D>())
        {
            if (ambient.gameObject.scene == gameObject.scene && ambient.lightType == Light2D.LightType.Global)
            {
                ambient.intensity = .14f;
                ambient.color = new Color(.58f, .67f, .90f);
            }
            else if (ambient.gameObject.scene == gameObject.scene) ambient.intensity *= .25f;
        }

        Vector3 center = lamp.bounds.center;
        roomLight = CreateLight("Свет вниз от абажура", center + Vector3.down * .15f,
            new Color(1f, .80f, .56f), .85f, .3f, 9.5f);
        roomLight.pointLightInnerAngle = 78f;
        roomLight.pointLightOuterAngle = 135f;
        roomLight.transform.rotation = Quaternion.Euler(0, 0, 180);
        roomLight.volumeIntensityEnabled = true;
        roomLight.volumeIntensity = .035f;
        shadeLight = CreateLight("Свет абажура", center, new Color(1f, 0.90f, 0.71f),
            1.25f, .30f, 1.6f);
        FitDoor(room.transform);
        AddAccent("Свет в зоне клиента", new Vector3(.54f, -.7f, 0),
            new Color(1f, .82f, .66f), .38f, .45f, 2.6f);
        AddAccent("Свет на двери", FindCentre(room.transform, "Закрытая дверь", Vector3.zero),
            new Color(1f, .86f, .72f), .38f, .5f, 2.8f);
        AddAccent("Свет на доске", room.transform.TransformPoint(new Vector3(15.6f, .4f, 0)),
            new Color(1f, .87f, .71f), .40f, .65f, 3.3f);
        AddAccent("Свет на рабочем столе", room.transform.TransformPoint(new Vector3(-.2f, -7.2f, 0)),
            new Color(1f, .86f, .69f), .42f, 1f, 4.4f);
        AddAccent("Свет на архиве", room.transform.TransformPoint(new Vector3(10.5f,-7.2f,0)),
            new Color(1f,.86f,.71f),.48f,.8f,3.8f);
        // Window light remains when the lamp is off, keeping the scene legible.
        windowLight = CreateLight("Холодный свет окна", room.transform.TransformPoint(new Vector3(-10.4f, 1.1f, 0)),
            new Color(.48f, .65f, 1f), .24f, 1.2f, 6.4f);
        moonLight = CreateLight("Лунный отблеск на ближней поверхности", room.transform.TransformPoint(new Vector3(-5.4f,-4.8f,0)),
            new Color(.52f,.69f,1f),.16f,.6f,4.6f);
        CreateMoonBeam(room.transform);
        var cold = new Color(.61f, .70f, 1f);
        moonFill.Add(CreateLight("Лунный свет на двери", FindCentre(room.transform, "Закрытая дверь", Vector3.zero), cold, .04f, .5f, 3.7f));
        moonFill.Add(CreateLight("Лунный свет на архиве", room.transform.TransformPoint(new Vector3(10.5f, -7.2f, 0)), cold, .04f, .5f, 3.6f));
        moonFill.Add(CreateLight("Лунный свет на клавишах", room.transform.TransformPoint(new Vector3(0f, -7.2f, 0)), cold, .04f, .5f, 4.4f));
        ApplyState();
    }

    private void CreateMoonBeam(Transform room)
    {
        const int width = 384;
        const int height = 160;
        moonMask = new Texture2D(width, height, TextureFormat.RGBA32, false);
        moonMask.wrapMode = TextureWrapMode.Clamp;
        var pixels = new Color32[width * height];
        for (int y = 0; y < height; y++)
        {
            float across = ((y + .5f) / height) * 2f - 1f;
            for (int x = 0; x < width; x++)
            {
                float along = (x + .5f) / width;
                float edge = SmoothRange(.02f, .11f + along * .15f, .82f - Mathf.Abs(across + along * .21f));
                float mullion = Mathf.Lerp(SmoothRange(.031f, .065f, Mathf.Abs(across - .06f + along * .14f)), 1f, along * .73f);
                float crossbar = Mathf.Lerp(.45f, 1f, SmoothRange(.025f, .050f, Mathf.Abs(along - .27f + across * .067f)));
                float fade = SmoothRange(0f, .075f, along) * (1f - SmoothRange(.18f, .99f, along));
                pixels[y * width + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(255 * edge * mullion * crossbar * fade));
            }
        }
        moonMask.SetPixels32(pixels);
        moonMask.Apply(false, true);
        moonCookie = Sprite.Create(moonMask, new Rect(0, 0, width, height), new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect);

        moonBeam = CreateLight("Лунная полоса с перекладинами", room.TransformPoint(new Vector3(-4.4f, -2.5f, 0)), new Color(.49f, .66f, 1f), .08f, 0, 1);
        moonBeam.lightType = Light2D.LightType.Sprite;
        moonBeam.lightCookieSprite = moonCookie;
        moonBeam.transform.rotation = Quaternion.Euler(0, 0, -31f);
        moonBeam.transform.localScale = new Vector3(3.6f, 2.4f, 1f);
    }

    private static float SmoothRange(float min, float max, float value) =>
        Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(min, max, value));

    private void AddAccent(string name, Vector3 position, Color color, float intensity, float inner, float outer)
    {
        accentLights.Add(CreateLight(name, position, color, intensity, inner, outer));
    }
    private static Vector3 FindCentre(Transform room, string name, Vector3 fallback)
    {
        foreach (Transform part in room.GetComponentsInChildren<Transform>(true))
        {
            if (part.name != name) continue;
            var sprite = part.GetComponent<SpriteRenderer>();
            if (sprite != null) return sprite.bounds.center;
        }
        return fallback;
    }
    private static void FitDoor(Transform room)
    {
        Transform door = room.Find("Дверь");
        if (door == null) return;
        SpriteRenderer closed = null;
        foreach (var sprite in door.GetComponentsInChildren<SpriteRenderer>(true))
            if (sprite.name == "Закрытая дверь") closed = sprite;
        if (closed == null) return;
        float bottom = closed.bounds.min.y;
        door.localScale = Vector3.Scale(door.localScale, new Vector3(1.07f, 1.035f, 1));
        door.position += Vector3.up * (bottom - closed.bounds.min.y);
    }

    private Light2D CreateLight(string label, Vector3 position, Color color, float intensity, float innerRadius, float outerRadius)
    {
        var lightObject = new GameObject(label);
        lightObject.transform.SetParent(transform, false);
        lightObject.transform.position = position;
        Light2D light = lightObject.AddComponent<Light2D>();
        light.lightType = Light2D.LightType.Point;
        light.color = color;
        light.intensity = intensity;
        light.pointLightOuterRadius = outerRadius;
        light.pointLightInnerRadius = innerRadius;
        return light;
    }

    public void BeginDisturbance()
    {
        if(disturbing)return;
        disturbing=true;fixtureRest=lamp.transform.localPosition;fixtureRotation=lamp.transform.localRotation;
        fixturePivot=fixtureRest+fixtureRotation*(Vector3.up*lamp.sprite.bounds.max.y*lamp.transform.localScale.y);
        beamRest=roomLight.transform.position;beamRotation=roomLight.transform.rotation;shadeRest=shadeLight.transform.position;
    }
    public void AnimateDisturbance(float time,float strength)
    {
        if(!disturbing)return;
        float angle=Mathf.Sin(time*5.4f)*14f*strength;
        var swing=Quaternion.Euler(0,0,angle);
        lamp.transform.localRotation=swing*fixtureRotation;
        lamp.transform.localPosition=fixturePivot+swing*(fixtureRest-fixturePivot);
        roomLight.transform.position=lamp.bounds.center+Vector3.down*.15f;
        roomLight.transform.rotation=Quaternion.Euler(0,0,angle)*beamRotation;
        shadeLight.transform.position=lamp.bounds.center;
        bool flash=Mathf.Sin(time*13f)+Mathf.Sin(time*27f)>.15f;
        if(isOn!=flash){isOn=flash;ApplyState();}
    }
    public void EndDisturbance()
    {
        if(!disturbing)return;
        lamp.transform.localPosition=fixtureRest;lamp.transform.localRotation=fixtureRotation;
        roomLight.transform.position=beamRest;roomLight.transform.rotation=beamRotation;shadeLight.transform.position=shadeRest;
        disturbing=false;
    }
    public void BreakForStory(bool playSound = false)
    {
        EndDisturbance();
        storyBroken = true;
        isOn = false;
        ApplyState();
        if (playSound && switchOffSound != null) audioSource.PlayOneShot(switchOffSound, .68f);
    }

    private void OnDestroy()
    {
        if (moonCookie != null) Destroy(moonCookie);
        if (moonMask != null) Destroy(moonMask);
    }

    private void Update()
    {
        if (RoomSettingsUI.IsOpen) return;
        if (windowLight != null) windowLight.intensity = Mathf.MoveTowards(windowLight.intensity, isOn ? .18f : 1.05f, Time.unscaledDeltaTime * 2f);
        if (moonLight != null) moonLight.intensity = Mathf.MoveTowards(moonLight.intensity, isOn ? .10f : .72f, Time.unscaledDeltaTime * 2f);
        if (moonBeam != null)
        {
            float target = isOn ? (storyBroken ? .04f : .11f) : 1.05f + Mathf.Sin(Time.unscaledTime * .61f) * .065f;
            moonBeam.intensity = Mathf.MoveTowards(moonBeam.intensity, target, Time.unscaledDeltaTime * (isOn && storyBroken ? 12f : 1.9f));
        }
        foreach (Light2D fill in moonFill)
            fill.intensity = Mathf.MoveTowards(fill.intensity, isOn ? .04f : .31f, Time.unscaledDeltaTime * 2f);
        if(disturbing||retrying)return;
        if (DemoDirector.Instance != null && DemoDirector.Instance.Mode != "room") return;
        if (RoomSettingsUI.BlocksPointer) return;
        if (!Input.GetMouseButtonDown(0) || wallSwitch == null || cameraMovement.HasFocus) return;
        Vector3 mouse = Input.mousePosition;
        // The room camera renders to the full-screen RawImage through a RenderTexture.
        Ray ray = roomCamera.ViewportPointToRay(new Vector3(mouse.x / Screen.width, mouse.y / Screen.height));
        var plane = new Plane(wallSwitch.transform.forward, wallSwitch.transform.position);
        if (!plane.Raycast(ray, out float distance)) return;
        Vector3 point = ray.GetPoint(distance);
        if (SpriteHit.Contains(wallSwitch,point))
            interaction.Click();
    }

    public void ToggleFromReader() => Toggle();

    private void Toggle()
    {
        if(storyBroken){if(!retrying)StartCoroutine(RetryBrokenLamp());return;}
        isOn = !isOn;
        ApplyState();
        AudioClip switchSound = isOn ? switchOnSound : switchOffSound;
        if (switchSound != null)
        {
            audioSource.pitch = 1f;
            audioSource.PlayOneShot(switchSound, 0.78f);
        }
    }

    private IEnumerator RetryBrokenLamp()
    {
        retrying=true;
        if(switchOnSound!=null)audioSource.PlayOneShot(switchOnSound,.5f);
        isOn=true;ApplyState();yield return new WaitForSeconds(.12f);
        for(int i=0;i<12;i++)
        {
            isOn=!isOn;ApplyState();
            yield return new WaitForSeconds(Random.Range(.025f,.095f));
        }
        isOn=false;ApplyState();retrying=false;
        if(switchOffSound!=null)audioSource.PlayOneShot(switchOffSound,.35f);
    }

    private void ApplyState()
    {
        lamp.sprite = isOn ? litSprite : unlitSprite;
        if (wallSwitch != null) wallSwitch.flipY = !isOn;
        roomLight.enabled = isOn;
        shadeLight.enabled = isOn;
        foreach (Light2D light in accentLights) if (light != null) light.enabled = isOn;
    }
}
