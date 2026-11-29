using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;

// One event owns both thunder and window illumination, keeping their timing together.
public sealed class RoomStorm : MonoBehaviour
{
    private AudioSource audioSource;
    private Light2D lightning;
    private float remaining;
    private bool striking;
    private void Start()
    {
        audioSource=gameObject.AddComponent<AudioSource>();audioSource.playOnAwake=false;audioSource.volume=.32f;
        audioSource.clip=Resources.Load<AudioClip>("RoomAudio/Thunder");
        var root=new GameObject("Вспышка молнии у окна");root.transform.SetParent(transform,false);
        lightning=root.AddComponent<Light2D>();lightning.lightType=Light2D.LightType.Point;
        lightning.color=new Color(.76f,.83f,1);lightning.pointLightInnerRadius=2.5f;lightning.pointLightOuterRadius=15;lightning.intensity=0;
        var lamp=FindObjectOfType<RoomLamp>();
        if(lamp!=null)root.transform.SetParent(lamp.transform,false);
        root.transform.position=lamp!=null?lamp.transform.parent.TransformPoint(new Vector3(-10.4f,1.1f,0)):new Vector3(-8,1,0);
        remaining=Random.Range(20f,32f);
    }
    private void Update()
    {
        var d=DemoDirector.Instance;
        if(d==null||RoomSettingsUI.IsOpen||d.Mode=="welcome"||d.Mode=="awakening"||d.Mode=="imp_event"||d.Mode.StartsWith("ending"))return;
        if(!striking&&(remaining-=Time.deltaTime)<=0)Strike();
    }
    public void Strike(){if(!striking&&lightning!=null)StartCoroutine(Flash());}
    private IEnumerator Flash()
    {
        striking=true;audioSource.Play();
        // A hard flash followed by two shorter returns, at the start of the thunder.
        float[] power={3.8f,0,.9f,0,2.7f,0};float[] duration={.07f,.055f,.045f,.11f,.09f,.10f};
        for(int i=0;i<power.Length;i++){lightning.intensity=power[i];yield return new WaitForSeconds(duration[i]);}
        lightning.intensity=0;
        yield return new WaitForSeconds(audioSource.clip!=null?audioSource.clip.length:2);
        striking=false;remaining=Random.Range(28f,55f);
    }
    private void OnDestroy(){if(lightning!=null)Destroy(lightning.gameObject);}
}
