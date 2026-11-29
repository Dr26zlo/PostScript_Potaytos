using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

// Owns and restores the temporary room transforms used by the first Imp encounter.
public sealed class ImpDisturbance : MonoBehaviour
{
    private struct Prop {public Transform target;public Vector3 position;public Quaternion rotation;}
    private readonly List<Prop> props=new List<Prop>();
    private CameraMovement movement;
    private RoomLamp lamp;
    private Vector3 cameraRest;
    private Quaternion cameraRotation;
    private GameObject overlay;
    private Image black;
    private bool active,captured;
    public bool IsPlaying=>active;
    public float BlackAlpha=>black!=null?black.color.a:0;
    public IEnumerator Play(Transform imp,RoomLamp roomLamp,CameraMovement cameraMovement)
    {
        movement=cameraMovement;lamp=roomLamp;active=true;
        movement.HoldDialogueOverview();
        yield return new WaitForSeconds(.4f);
        movement.enabled=false;cameraRest=movement.transform.position;cameraRotation=movement.transform.rotation;captured=true;
        props.Clear();
        var targets=new List<Transform>();
        var machine=FindObjectOfType<TypewriterStation>();if(machine!=null)targets.Add(machine.transform);
        targets.AddRange(FindObjectsOfType<DemoReward>().Select(r=>r.transform));
        foreach(var item in FindObjectsOfType<Transform>())if(item.name=="Телефон")targets.Add(item);
        foreach(var target in targets.Distinct())
            if(target!=null&&!targets.Any(other=>other!=null&&other!=target&&target.IsChildOf(other)))
                props.Add(new Prop{target=target,position=target.localPosition,rotation=target.localRotation});
        overlay=new GameObject("Резкое затемнение после Импа",typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
        var canvas=overlay.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=32760;
        var shade=new GameObject("Чёрный кадр",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image));shade.transform.SetParent(overlay.transform,false);
        var rect=(RectTransform)shade.transform;rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;
        black=shade.GetComponent<Image>();black.color=Color.clear;
        lamp.BeginDisturbance();
        FindObjectOfType<RoomStorm>()?.Strike(true);
        const float duration=5.6f;
        for(float elapsed=0;elapsed<duration;elapsed+=Time.deltaTime)
        {
            float intensity=Mathf.Pow(Mathf.SmoothStep(0,1,elapsed/duration),1.35f);
            DemoDirector.Instance?.SetImpEscalation(intensity);
            lamp.AnimateDisturbance(elapsed,intensity);
            movement.transform.position=cameraRest+new Vector3(Mathf.Sin(elapsed*39f),Mathf.Sin(elapsed*31f+.7f),0)*(.17f*intensity);
            movement.transform.rotation=cameraRotation*Quaternion.Euler(0,0,Mathf.Sin(elapsed*29f)*.55f*intensity);
            for(int i=0;i<props.Count;i++)
            {
                var prop=props[i];if(prop.target==null)continue;
                prop.target.localPosition=prop.position+new Vector3(Mathf.Sin(elapsed*33+i),Mathf.Sin(elapsed*27+i*2),0)*(.055f*intensity);
                prop.target.localRotation=prop.rotation*Quaternion.Euler(0,0,Mathf.Sin(elapsed*30+i)*1.5f*intensity);
            }
            yield return null;
        }
        black.color=Color.black;
        lamp.BreakForStory(true);if(imp!=null)imp.gameObject.SetActive(false);
        RestoreTransforms();DemoDirector.Instance?.CutAudioForBlackout();
        yield return new WaitForSeconds(2.4f);
        movement.enabled=true;movement.ResetZoom();movement.BeginWakeBlur();
        var lower=Object.Instantiate(black,black.transform.parent);lower.name="Нижнее веко";
        var topRect=black.rectTransform;var bottomRect=lower.rectTransform;
        topRect.anchorMin=new Vector2(0,.5f);topRect.anchorMax=Vector2.one;
        bottomRect.anchorMin=Vector2.zero;bottomRect.anchorMax=new Vector2(1,.5f);
        const float fadeDuration=1.3f;
        for(float elapsed=0;elapsed<fadeDuration;elapsed+=Time.unscaledDeltaTime)
        {
            float opening=Mathf.SmoothStep(0,1,elapsed/fadeDuration);
            topRect.anchorMin=new Vector2(0,.5f+.5f*opening);
            bottomRect.anchorMax=new Vector2(1,.5f-.5f*opening);
            topRect.offsetMin=topRect.offsetMax=bottomRect.offsetMin=bottomRect.offsetMax=Vector2.zero;
            yield return null;
        }
        Destroy(overlay);overlay=null;active=false;
        if(DemoDirector.Instance!=null)yield return DemoDirector.Instance.RestoreAudioAfterBlackout();

    }
    private void RestoreTransforms()
    {
        foreach(var prop in props)if(prop.target!=null){prop.target.localPosition=prop.position;prop.target.localRotation=prop.rotation;}
        props.Clear();
        if(captured&&movement!=null){movement.transform.position=cameraRest;movement.transform.rotation=cameraRotation;}
        if(lamp!=null)lamp.EndDisturbance();
    }
    private void OnDestroy(){if(active)RestoreTransforms();if(overlay!=null)Destroy(overlay);if(movement!=null)movement.enabled=true;}
}
