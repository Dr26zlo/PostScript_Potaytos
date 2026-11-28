using System.Collections.Generic;
using UnityEngine;

// Decorative layers follow the guest's entrance/departure opacity without changing its hitbox.
public sealed class StoryPortrait : MonoBehaviour
{
    private struct Layer {public SpriteRenderer sprite;public Vector3 rest;public float angle,phase;public bool wing;}
    private readonly List<Layer> layers=new List<Layer>();
    private SpriteRenderer body;
    private string actor;
    private Transform decoration;
    public void Configure(string id)
    {
        actor=id;body=GetComponent<SpriteRenderer>();
        decoration=new GameObject("Слои персонажа").transform;decoration.SetParent(transform,false);
        float h=body.sprite.bounds.size.y,w=body.sprite.bounds.size.x;
        if(id=="conductor")
        {
            Add("wing_left",new Vector2(-w*.42f,h*.16f),h*.52f,-12,0,true,-1);
            Add("wing_right",new Vector2(w*.42f,h*.16f),h*.52f,12,.2f,true,-1);
            Add("wing_left",new Vector2(-w*.36f,-h*.12f),h*.39f,26,1,true,-2);
            Add("wing_right",new Vector2(w*.36f,-h*.12f),h*.39f,-26,1.2f,true,-2);
        }
        if(id=="doors")Add("keeper_keys",Vector2.zero,h,0,0,false,1);
        if(id=="duck")Add("duck_stars",new Vector2(0,h*.53f),h*.16f,0,0,false,1);
    }
    private void Add(string name,Vector2 position,float height,float angle,float phase,bool wing,int order)
    {
        var sprite=Resources.Load<Sprite>("Demo/Art/Story/"+name);if(sprite==null)return;
        var go=new GameObject(name);go.transform.SetParent(decoration,false);go.transform.localPosition=position;
        go.transform.localScale=Vector3.one*(height/sprite.bounds.size.y);go.transform.localRotation=Quaternion.Euler(0,0,angle);
        var renderer=go.AddComponent<SpriteRenderer>();renderer.sprite=sprite;renderer.sharedMaterial=body.sharedMaterial;
        renderer.sortingLayerID=body.sortingLayerID;renderer.sortingOrder=body.sortingOrder+order;
        layers.Add(new Layer{sprite=renderer,rest=position,angle=angle,phase=phase,wing=wing});
    }
    private void LateUpdate()
    {
        if(body==null||decoration==null)return;
        if(RoomSettingsUI.IsOpen)return;
        float time=Time.time;
        // Sway the artwork around its feet, while Guest keeps ownership of travel and camera focus.
        if(actor=="duck")
        {
            float angle=Mathf.Sin(time*1.55f)*1.8f;
            transform.localRotation=Quaternion.Euler(0,0,angle);
        }
        foreach(var layer in layers)
        {
            layer.sprite.enabled=body.enabled;layer.sprite.color=body.color;
            float wave=Mathf.Sin(time*(layer.wing?2.1f:1.6f)+layer.phase);
            layer.sprite.transform.localPosition=layer.rest+Vector3.up*(wave*body.sprite.bounds.size.y*(layer.wing?.003f:.009f));
            layer.sprite.transform.localRotation=Quaternion.Euler(0,0,layer.angle+wave*(layer.wing?2.5f:2f));
        }
    }
}
