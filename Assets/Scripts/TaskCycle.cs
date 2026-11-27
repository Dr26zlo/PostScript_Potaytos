using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class TaskCycle : MonoBehaviour
{
    public enum TaskType
    {
        Phone,
        Typewriter
    }

    [Serializable]
    public struct Entry
    {
        [SerializeField] private TaskType type;
        [SerializeField] private Guest guest;
        [SerializeField] private GameObject rewardItem;
        [SerializeField] private DialogueObject dialogue;
        [SerializeField, Min(0f)] private float delayToNextTask;

        public TaskType Type => type;
        public Guest Guest => guest;
        public GameObject RewardItem => rewardItem;
        public DialogueObject Dialogue => dialogue;
        public float DelayToNextTask => delayToNextTask;

        internal Func<IEnumerator> RunModule { get; private set; }
        internal Func<Guest, GameObject> ConfigureGuest { get; private set; }
        internal Action VisitEnded { get; private set; }

        public static Entry Module(Func<IEnumerator> run)
        {
            if (run == null) throw new ArgumentNullException(nameof(run));
            return new Entry { RunModule = run };
        }

        public static Entry Visit(Guest source, Func<Guest, GameObject> configure, Action onEnded)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (configure == null) throw new ArgumentNullException(nameof(configure));
            return new Entry
            {
                type = TaskType.Typewriter,
                guest = source,
                ConfigureGuest = configure,
                VisitEnded = onEnded
            };
        }
    }

    [Header("Tasks")]
    [SerializeField] private Entry[] tasks = Array.Empty<Entry>();

    [Header("Other")]
    [SerializeField] private bool repeat;
    [SerializeField] private GuestDoor guestDoor;

    private bool manualStart;
    private RoomPhoneCall phone;

    public IReadOnlyList<Entry> Tasks => tasks;
    public int CurrentIndex { get; private set; }
    public bool IsRunning { get; private set; }
    public GuestDoor Door => guestDoor;

    public RoomPhoneCall Phone
    {
        get
        {
            if (phone == null && !TryGetComponent(out phone))
                phone = gameObject.AddComponent<RoomPhoneCall>();
            return phone;
        }
    }

    private void Awake()
    {
        foreach (Entry task in tasks)
        {
            Guest source = task.Guest;
            if (task.Type != TaskType.Typewriter || source == null) continue;

            GameObject reward = GetSceneReward(task);
            if (reward != null) reward.SetActive(false);
            if (source.gameObject.scene != gameObject.scene) continue;

            if (reward == null) source.LockReward();
            source.gameObject.SetActive(false);
        }
    }

    private GameObject GetSceneReward(Entry task)
    {
        GameObject reward = task.RewardItem;
        if (reward == null || reward.scene != gameObject.scene ||
            transform.IsChildOf(reward.transform) || task.Guest.transform.IsChildOf(reward.transform))
            return null;
        return reward;
    }

    public void UseManualStart() => manualStart = true;

    private void Start()
    {
        if (!manualStart) StartSequence(tasks, 0, loop: repeat);
    }

    public void StartSequence(IReadOnlyList<Entry> sequence, int startIndex, Action onEntryStarted = null, bool loop = false)
    {
        if (IsRunning) throw new InvalidOperationException("TaskCycle is already running.");
        IsRunning = true;
        StartCoroutine(Run(sequence, Mathf.Clamp(startIndex, 0, sequence.Count), onEntryStarted, loop));
    }

    private IEnumerator Run(IReadOnlyList<Entry> sequence, int startIndex, Action onEntryStarted, bool loop)
    {
        try
        {
            do
            {
                bool playedTask = false;
                for (int index = startIndex; index < sequence.Count; index++)
                {
                    CurrentIndex = index;
                    Entry task = sequence[index];
                    IEnumerator action = GetAction(task);
                    if (action == null) continue;

                    playedTask = true;
                    onEntryStarted?.Invoke();
                    yield return action;
                    if (task.DelayToNextTask > 0f)
                        yield return new WaitForSeconds(task.DelayToNextTask);
                }

                if (!playedTask) yield break;
                startIndex = 0;
            } while (loop);
        }
        finally
        {
            IsRunning = false;
        }
    }

    private IEnumerator GetAction(Entry task)
    {
        if (task.RunModule != null) return task.RunModule();
        if (task.Type == TaskType.Phone) return Phone.RingAndWait(conversation: task.Dialogue);
        if (task.Guest == null || (task.ConfigureGuest == null && !task.Guest.HasOrder)) return null;
        return RunVisit(task);
    }

    private IEnumerator RunVisit(Entry task)
    {
        Guest source = task.Guest;
        Guest guest = Instantiate(source, source.transform.parent);
        guest.name = source.name;
        GameObject reward = task.ConfigureGuest == null ? GetSceneReward(task) : task.ConfigureGuest(guest);
        guest.PrepareArrival(reward, guestDoor);
        guest.gameObject.SetActive(true);

        yield return new WaitUntil(() => guest == null);
        task.VisitEnded?.Invoke();
    }
}
