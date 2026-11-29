using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;

// Atmosphere loops separately from timed thunder, so the Imp can cut both at blackout.
public sealed class RoomStorm : MonoBehaviour
{
    private AudioSource audioSource,ambience;
    private Light2D lightning;
    private AudioClip[] thunder;
    private float remaining;
    private bool striking;
    private int lastVariant=-1;
    private Coroutine strike;
    private void Start()
    {
        audioSource=gameObject.AddComponent<AudioSource>();audioSource.playOnAwake=false;audioSource.volume=.42f;
        thunder=new[]{Resources.Load<AudioClip>("RoomAudio/Thunder"),Resources.Load<AudioClip>("RoomAudio/Thunder2"),Resources.Load<AudioClip>("RoomAudio/Thunder3")};
        ambience=gameObject.AddComponent<AudioSource>();ambience.playOnAwake=false;ambience.loop=true;ambience.volume=.13f;
        ambience.clip=Resources.Load<AudioClip>("RoomAudio/StormAmbience");if(ambience.clip!=null)ambience.Play();
        var root=new GameObject("Вспышка молнии у окна");
        lightning=root.AddComponent<Light2D>();lightning.lightType=Light2D.LightType.Point;
        lightning.color=new Color(.76f,.83f,1);lightning.pointLightInnerRadius=2.5f;lightning.pointLightOuterRadius=15;lightning.intensity=0;
        var lamp=FindObjectOfType<RoomLamp>();root.transform.SetParent(lamp!=null?lamp.transform:transform,false);
        root.transform.position=lamp!=null?lamp.transform.parent.TransformPoint(new Vector3(-10.4f,1.1f,0)):new Vector3(-8,1,0);
        remaining=Random.Range(20f,32f);
    }
    private void Update()
    {
        var d=DemoDirector.Instance;
        if(d==null||RoomSettingsUI.IsOpen||d.Mode=="welcome"||d.Mode=="awakening"||d.Mode=="imp_event"||d.Mode.StartsWith("ending"))return;
        if(!striking&&(remaining-=Time.deltaTime)<=0)Strike();
    }
    public void Strike(bool forceLoud=false)
    {
        if(lightning==null||striking&&!forceLoud)return;
        if(strike!=null)StopCoroutine(strike);
        strike=StartCoroutine(Flash(forceLoud));
    }
    private IEnumerator Flash(bool loud)
    {
        striking=true;
        int variant=Random.Range(0,thunder.Length);if(variant==lastVariant)variant=(variant+1)%thunder.Length;lastVariant=variant;
        audioSource.clip=thunder[variant];audioSource.volume=loud?.83f:.42f;audioSource.Play();
        float strength=loud?2.3f:1;
        float[] power={3.8f,0,.9f,0,2.7f,0};float[] duration={.07f,.055f,.045f,.11f,.09f,.10f};
        for(int i=0;i<power.Length;i++){lightning.intensity=power[i]*strength;yield return new WaitForSeconds(duration[i]);}
        lightning.intensity=0;
        if(loud)
        {
            for(int burst=0;burst<2;burst++)
            {
                yield return new WaitForSeconds(1.55f);
                lightning.intensity=7.5f+burst;yield return new WaitForSeconds(.10f);lightning.intensity=0;
                yield return new WaitForSeconds(.07f);lightning.intensity=5.2f+burst;yield return new WaitForSeconds(.14f);lightning.intensity=0;
            }
        }
        yield return new WaitForSeconds(audioSource.clip!=null?audioSource.clip.length:2);
        striking=false;remaining=Random.Range(28f,55f);strike=null;
    }
    private void OnDestroy(){if(lightning!=null)Destroy(lightning.gameObject);}
}
