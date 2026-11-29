using UnityEngine;
using System.Collections;

[DisallowMultipleComponent]
public sealed class GuestDoor : MonoBehaviour
{
    [SerializeField] private Transform threshold;
    [SerializeField] private GameObject openDoor;
    [SerializeField] private GameObject closedDoor;
    [SerializeField, Range(0.1f, 1f)] private float guestScale = 0.48f;

    public bool IsWaiting { get; private set; }
    private AudioSource knock;
    private Coroutine knockMotion;
    private Vector3 doorRestPosition, doorRestScale;
    private Quaternion doorRestRotation;
    private bool doorRestCached;
    private const float KnockInterval = 3.5f;

    private void CacheDoorRest()
    {
        if (closedDoor == null || doorRestCached) return;
        var panel = closedDoor.transform;
        doorRestPosition = panel.localPosition;
        doorRestRotation = panel.localRotation;
        doorRestScale = panel.localScale;
        doorRestCached = true;
    }

    private void ResetDoorMotion()
    {
        if (knockMotion != null) { StopCoroutine(knockMotion); knockMotion = null; }
        if (!doorRestCached || closedDoor == null) return;
        var panel = closedDoor.transform;
        panel.localPosition = doorRestPosition;
        panel.localRotation = doorRestRotation;
        panel.localScale = doorRestScale;
    }

    private IEnumerator AnimateKnock()
    {
        CacheDoorRest();
        float elapsed = 0f;
        float[] beats = { .07f, .36f, .68f };
        while (elapsed < 1.15f && IsWaiting && closedDoor != null)
        {
            float movement = 0f;
            foreach (float beat in beats)
            {
                float after = elapsed - beat;
                if (after >= 0f && after < .24f)
                    movement += Mathf.Exp(-13f * after) * Mathf.Sin(49f * after);
            }
            var panel = closedDoor.transform;
            panel.localPosition = doorRestPosition + new Vector3(.018f * movement, -.004f * Mathf.Abs(movement), 0f);
            panel.localRotation = doorRestRotation * Quaternion.Euler(0f, 0f, .45f * movement);
            panel.localScale = Vector3.Scale(doorRestScale, new Vector3(1f + .009f * Mathf.Abs(movement), 1f, 1f));
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }
        knockMotion = null;
        ResetDoorMotion();
    }

    public IEnumerator WaitForPlayer()
    {
        ResetDoorMotion();
        SetOpen(false);
        IsWaiting = true;
        if (knock == null) { knock = gameObject.AddComponent<AudioSource>(); knock.playOnAwake = false; }
        knock.clip = Resources.Load<AudioClip>("RoomAudio/DoorKnock");
        while (IsWaiting)
        {
            if (knock.clip != null) knock.Play();
            knockMotion = StartCoroutine(AnimateKnock());
            float elapsed = 0f;
            while (IsWaiting && elapsed < KnockInterval)
            {
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }
        }
    }
    public void OpenForWaitingGuest() { if (IsWaiting) { IsWaiting = false; if (knock != null) knock.Stop(); ResetDoorMotion(); } }
    private void Update()
    {
        if (RoomSettingsUI.BlocksPointer) return;
        if (DemoDirector.Instance != null && DemoDirector.Instance.Mode != "room") return;
        if (!IsWaiting || !Input.GetMouseButtonDown(0)) return;
        var camera = Camera.main;
        if (camera == null) return;
        var move = camera.GetComponent<CameraMovement>();
        if (move != null && move.HasFocus) return;
        var ray = camera.ViewportPointToRay(new Vector3(Input.mousePosition.x / Screen.width, Input.mousePosition.y / Screen.height));
        var plane = new Plane(Vector3.forward, transform.position);
        if (!plane.Raycast(ray, out float distance)) return;
        var point = ray.GetPoint(distance);
        foreach (var sprite in closedDoor.GetComponentsInChildren<SpriteRenderer>())
        {
            var b = sprite.bounds;
            if (SpriteHit.Contains(sprite,point))
                OpenForWaitingGuest();
        }
    }

    internal float GuestScale => guestScale;
    internal Vector3 Centre => closedDoor!=null?closedDoor.GetComponentInChildren<SpriteRenderer>(true).bounds.center:Threshold;
    internal Vector3 Threshold => threshold != null ? threshold.position : transform.position;

    internal void SetOpen(bool open)
    {
        if (open) ResetDoorMotion();
        if (closedDoor != null) closedDoor.SetActive(!open);
        if (openDoor != null) openDoor.SetActive(open);
    }
    private void OnDisable() { ResetDoorMotion(); }
}
