using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Decorative layers follow the guest's entrance/departure opacity without changing its hitbox.
public sealed class StoryPortrait : MonoBehaviour
{
    private struct Layer {public SpriteRenderer sprite;public Vector3 rest;public float angle,phase;public bool wing;public Transform hinge;public float side;}
    private readonly List<Layer> layers=new List<Layer>();
    private SpriteRenderer body;
    private string actor;
    private Transform decoration,floatRoot;
    private Vector3 floatRest;
    private float floatHeight;
    private Material starMaterial;
    private AudioSource flightBuzz;
    public void Configure(string id)
    {
        actor=id;body=GetComponent<SpriteRenderer>();
        decoration=new GameObject("Слои персонажа").transform;decoration.SetParent(transform,false);
        float h=body.sprite.bounds.size.y,w=body.sprite.bounds.size.x;
        if(id=="conductor")
        {
            Add("wing_left",new Vector2(-w*.42f,h*.16f),h*.52f,-12,0,true,-1);
            Add("wing_right",new Vector2(w*.42f,h*.16f),h*.52f,12,0,true,-1);
            Add("wing_left",new Vector2(-w*.36f,-h*.12f),h*.39f,26,.65f,true,-2);
            Add("wing_right",new Vector2(w*.36f,-h*.12f),h*.39f,-26,.65f,true,-2);
        }
        if(id=="doors")Add("keeper_keys",new Vector2(w*.29f,h*.16f),h*.22f,0,0,false,1);
        if(id=="duck")
        {
            var stars=Add("duck_stars",new Vector2(0,h*.42f),h*.16f,0,0,false,1);
            if(stars!=null)
            {
                starMaterial=new Material(Shader.Find("Sprites/Default"));stars.sharedMaterial=starMaterial;
                float d=stars.sprite.bounds.size.y*.66f;
                foreach(var point in new[]{new Vector2(.12f,.55f),new Vector2(.505f,.32f),new Vector2(.875f,.56f)})
                    SpriteHalo.Attach(stars,point,new Vector2(d,d),new Color(1,.69f,.18f,.24f),"Жёлтое сияние звезды");
            }
            SpriteHalo.Attach(body,new Vector2(.416f,.323f),new Vector2(h*.085f,h*.065f),new Color(.88f,.12f,.45f,.31f),"Красно-фиолетовый глаз");
            SpriteHalo.Attach(body,new Vector2(.501f,.345f),new Vector2(h*.085f,h*.065f),new Color(.65f,.14f,.95f,.29f),"Фиолетово-красный глаз");
        }
        if(id=="lantern")SpriteHalo.Attach(body,new Vector2(.55f,.298f),new Vector2(h*.14f,h*.135f),new Color(1,.66f,.20f,.92f),"Тёплое сияние глаза фонарщика");
        if(id=="conductor")
        {
            var originalParent=transform.parent;
            floatRoot=new GameObject("Парение кондукторши").transform;floatRoot.SetParent(originalParent,false);
            floatRoot.position=transform.position;transform.SetParent(floatRoot,true);
            floatRest=floatRoot.localPosition;floatHeight=body.bounds.size.y*.027f;
        }
    }
    private SpriteRenderer Add(string name,Vector2 position,float height,float angle,float phase,bool wing,int order)
    {
        var sprite=Resources.Load<Sprite>("Demo/Art/Story/"+name);if(sprite==null)return null;
        var go=new GameObject(name);go.transform.SetParent(decoration,false);go.transform.localPosition=position;
        go.transform.localScale=Vector3.one*(height/sprite.bounds.size.y);go.transform.localRotation=Quaternion.Euler(0,0,angle);
        var renderer=go.AddComponent<SpriteRenderer>();renderer.sprite=sprite;renderer.sharedMaterial=body.sharedMaterial;
        renderer.sortingLayerID=body.sortingLayerID;renderer.sortingOrder=body.sortingOrder+order;
        Transform hinge=null;float side=Mathf.Sign(position.x);
        if(wing)
        {
            hinge=new GameObject("Плечевой шарнир "+name).transform;hinge.SetParent(decoration,false);
            hinge.localPosition=new Vector3(side*body.sprite.bounds.size.x*.16f,position.y,0);
            go.transform.SetParent(hinge,true);
        }
        layers.Add(new Layer{sprite=renderer,rest=go.transform.localPosition,angle=angle,phase=phase,wing=wing,hinge=hinge,side=side});
        return renderer;
    }
    public void PlayArrivalBuzz(float duration)
    {
        if(actor!="conductor"||flightBuzz!=null)return;
        flightBuzz=gameObject.AddComponent<AudioSource>();flightBuzz.playOnAwake=false;flightBuzz.loop=true;
        flightBuzz.clip=Resources.Load<AudioClip>("RoomAudio/ConductorBuzz");flightBuzz.volume=0;
        if(flightBuzz.clip!=null)flightBuzz.Play();
    }

    public void SetPoseDecoration(string key)
    {
        foreach(var layer in layers)
        {
            if(layer.sprite.name!="keeper_keys")continue;
            var sprite=Resources.Load<Sprite>(key=="keeper_wary"?"Demo/Art/Poses/keeper_keys_wary":"Demo/Art/Story/keeper_keys");
            if(sprite!=null){float height=layer.sprite.sprite.bounds.size.y*layer.sprite.transform.localScale.y;layer.sprite.sprite=sprite;layer.sprite.transform.localScale=Vector3.one*height/sprite.bounds.size.y;}
        }
        // A covered face has no floating eye halo; the stars remain independent artwork.
        foreach(var halo in body.GetComponentsInChildren<SpriteHalo>(true))if(halo.transform.parent==transform)
        {
            halo.gameObject.SetActive(actor=="lantern"||key=="neutral");
            if(actor=="lantern")halo.SetAnchor(key=="lantern-happy"?new Vector2(.55f,.28f):key=="lantern-angry"?new Vector2(.532f,.29f):new Vector2(.55f,.298f));
        }
    }

    private void LateUpdate()
    {
        if(body==null||decoration==null)return;
        if(RoomSettingsUI.IsOpen)return;
        float time=Time.time;
        if(flightBuzz!=null)flightBuzz.volume=(body.enabled?body.color.a:0)*.22f;
        if(floatRoot!=null)floatRoot.localPosition=floatRest+new Vector3(Mathf.Sin(time*1.1f)*floatHeight*.35f,Mathf.Sin(time*2.1f)*floatHeight,0);
        // Sway the artwork around its feet, while Guest keeps ownership of travel and camera focus.
        if(actor=="duck")
        {
            float angle=Mathf.Sin(time*1.55f)*1.8f;
            transform.localRotation=Quaternion.Euler(0,0,angle);
        }
        foreach(var layer in layers)
        {
            layer.sprite.enabled=body.enabled;layer.sprite.color=body.color;
            float phase=time*9.5f+layer.phase;
            float stroke=Mathf.Sin(phase)+.22f*Mathf.Sin(2*phase);
            if(layer.wing)
            {
                layer.hinge.localRotation=Quaternion.Euler(0,0,layer.side*stroke*23f);
                layer.hinge.localScale=new Vector3(.70f+.30f*Mathf.Cos(phase-.5f)*Mathf.Cos(phase-.5f),1,1);
            }
            else
            {
                float wave=Mathf.Sin(time*1.6f+layer.phase);
                layer.sprite.transform.localPosition=layer.rest+Vector3.up*(wave*body.sprite.bounds.size.y*.009f);
                layer.sprite.transform.localRotation=Quaternion.Euler(0,0,layer.angle+wave*2f);
            }
        }
    }
    private void OnDestroy()
    {
        if(starMaterial!=null)Destroy(starMaterial);
        if(floatRoot!=null)Destroy(floatRoot.gameObject);
    }
}
