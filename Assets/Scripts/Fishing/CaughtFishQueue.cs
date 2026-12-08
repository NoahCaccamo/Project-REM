using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Holds every fish caught since the last results screen. Put this on the persistent player object.
/// </summary>
public class CaughtFishQueue : MonoBehaviour
{
    public static CaughtFishQueue Instance { get; private set; }

    private readonly Queue<CaughtFish> queue = new Queue<CaughtFish>();

    public int Count => queue.Count;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("More than one CaughtFishQueue found; disabling the extra one.");
            enabled = false;
            return;
        }
        Instance = this;
    }

    void OnEnable() => FishEvents.FishCaught += Enqueue;
    void OnDisable() => FishEvents.FishCaught -= Enqueue;

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void Enqueue(CaughtFish fish)
    {
        if (fish != null) queue.Enqueue(fish);
    }

    public bool TryPeek(out CaughtFish fish)
    {
        if (queue.Count > 0)
        {
            fish = queue.Peek();
            return true;
        }
        fish = null;
        return false;
    }

    public bool TryDequeue(out CaughtFish fish)
    {
        if (queue.Count > 0)
        {
            fish = queue.Dequeue();
            return true;
        }
        fish = null;
        return false;
    }
}