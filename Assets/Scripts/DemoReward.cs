using UnityEngine;
public sealed class DemoReward : MonoBehaviour
{
 private Transform focusPoint;
 public Sprite ShelfSprite
 {
  get
  {
   SpriteRenderer best=null;float largest=-1;
   foreach(var r in GetComponentsInChildren<SpriteRenderer>(true))
   {
    if(r.sprite==null||r.GetComponent<SpriteHalo>()!=null)continue;
    float area=SpriteHit.OpaqueBounds(r.sprite).size.sqrMagnitude;
    if(best==null||area>largest){best=r;largest=area;}
    if(Key=="clock"&&r.sprite.name=="Кривые часы"){best=r;break;}
   }
   return best!=null?best.sprite:null;
  }
 }
 public Transform FocusPoint
 {
  get
  {
   if(focusPoint==null)
   {
    SpriteRenderer artwork=null;float largest=-1;
    foreach(var r in GetComponentsInChildren<SpriteRenderer>(true))
    {
     if(r.sprite==null)continue;
     var opaque=SpriteHit.OpaqueBounds(r.sprite);
     float area=opaque.size.x*opaque.size.y*Mathf.Abs(r.transform.lossyScale.x*r.transform.lossyScale.y);
     if(artwork==null||area>largest){artwork=r;largest=area;}
     if(Key=="clock"&&r.sprite.name=="Кривые часы"){artwork=r;break;}
    }
    focusPoint=new GameObject("Фокус осмотра предмета").transform;
    focusPoint.SetParent(artwork!=null?artwork.transform:transform,false);
    if(artwork!=null)focusPoint.localPosition=SpriteHit.OpaqueBounds(artwork.sprite).center;
   }
   return focusPoint;
  }
 }
 public string Key { get; private set; }
 public string Title { get; private set; } public string Description { get; private set; }

 public static void Attach(GameObject item,string key)
 {
  var reward=item.GetComponent<DemoReward>();if(reward==null)reward=item.AddComponent<DemoReward>();
  reward.Key=key;
  foreach(var interaction in item.GetComponentsInChildren<InteractiveObject>(true))interaction.UseAutomaticMouseClicks=false;
  switch(key)
  {
   case "glass_fish":reward.Title="Стеклянная рыба";reward.Description="Он носил её как пресс-папье. Пузырёк внутри всё время смотрит в мою сторону.";break;
   case "paper_tram":reward.Title="Бумажный трамвай";reward.Description="Кондукторша сложила его из старого билета. Если подуть, тихо звенит.";break;
   case "clock":reward.Title="Часы Ключницы";reward.Description="У Ключницы они шли, только когда кто-то стучал. Здесь пока тикают.";break;
   case "sluice_token":reward.Title="Жетон Кряка";reward.Description="Кряк оставил его за имя, которое мы вернули его другу. Тяжёлая вещица для такого короткого слова.";break;
   case "theatre_ticket":reward.Title="Театральный билет";reward.Description="Билет на двоих. Сгиб затёрт — будто я долго носил его с собой. А вспомнить спектакль не могу.";break;
   case "old_boot":reward.Title="Ботинок с травой";reward.Description="Кто-то посадил сюда траву. Ботинок своё отходил, а корни всё ещё ищут дорогу.";break;
   default:reward.Title="Рамка для письма";reward.Description="За стеклом сухо, даже когда в комнате сырость. Для письма самое место.";break;
  }
  item.name=reward.Title;
 }
 private void Update()
 {
  if(RoomSettingsUI.BlocksPointer)return;
  if(DemoDirector.Instance==null||DemoDirector.Instance.Mode!="room")return;
  var cam=Camera.main;if(cam==null)return;var move=cam.GetComponent<CameraMovement>();if(move.HasFocus)return;
  var ray=cam.ViewportPointToRay(new Vector3(Input.mousePosition.x/Screen.width,Input.mousePosition.y/Screen.height));
  if(!new Plane(Vector3.forward,transform.position).Raycast(ray,out float distance))return;var p=ray.GetPoint(distance);
  bool hovered=false;
  foreach(var r in GetComponentsInChildren<SpriteRenderer>())if(SpriteHit.Contains(r,p))hovered=true;
  if(hovered&&Input.GetMouseButtonDown(0))DemoDirector.Instance.InspectReward(this);
 }
}
