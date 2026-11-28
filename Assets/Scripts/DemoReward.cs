using UnityEngine;
public sealed class DemoReward : MonoBehaviour
{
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
   case "clock":reward.Title="Часы смотрительницы";reward.Description="У смотрительницы они шли, только когда кто-то стучал. Здесь пока тикают.";break;
   case "sluice_token":reward.Title="Жетон обходчика";reward.Description="Тяжёлый жетон. Два прохода по одной бумаге — теперь это хотя бы записано.";break;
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
