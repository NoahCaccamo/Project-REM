using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class FishManager : MonoBehaviour
{
    [Serializable]
    public class FishLayer
    {
        public string name = "Layer";
        public List<WranglingSpline> wranglingSplines = new List<WranglingSpline>();
        [Tooltip("Each collider is a spawn area holding at most one fish.")]
        public List<Collider> spawnAreas = new List<Collider>();
        public List<FishDefinition> fishPool = new List<FishDefinition>();

        [NonSerialized] public bool locked; // true while a fish on this layer is being wrangled
        [NonSerialized] public Dictionary<Collider, FishWrangler> occupants = new Dictionary<Collider, FishWrangler>();
    }

    public static FishManager Instance { get; private set; }

    public List<FishLayer> layers = new List<FishLayer>();
    public float spawnCheckInterval = 2f;
    public float respawnDelayAfterWrangle = 3f;

    void Awake()
    {
        Instance = this;
    }

    void Start()
    {
        foreach (var layer in layers) TrySpawnAll(layer);
        StartCoroutine(SpawnLoop());
    }

    private IEnumerator SpawnLoop()
    {
        var wait = new WaitForSeconds(spawnCheckInterval);
        while (true)
        {
            yield return wait;
            foreach (var layer in layers)
            {
                if (!layer.locked) TrySpawnAll(layer);
            }
        }
    }

    private void TrySpawnAll(FishLayer layer)
    {
        foreach (var area in layer.spawnAreas)
        {
            if (area == null) continue;
            if (layer.occupants.TryGetValue(area, out var existing) && existing != null) continue;
            SpawnFish(layer, area);
        }
    }

    private void SpawnFish(FishLayer layer, Collider area)
    {
        FishDefinition def = PickFish(layer);
        if (def == null || def.fishPrefab == null) return;

        Vector3 pos = FishWrangler.RandomPointInCollider(area);
        GameObject go = Instantiate(def.fishPrefab, pos, UnityEngine.Random.rotation.Yawed(), transform);
        var fish = go.GetComponent<FishWrangler>();
        if (fish == null)
        {
            Debug.LogError($"{def.name} prefab has no FishWrangler", def);
            Destroy(go);
            return;
        }

        fish.Initialize(this, layers.IndexOf(layer), def, area);
        layer.occupants[area] = fish;
    }

    private FishDefinition PickFish(FishLayer layer)
    {
        float total = 0f;
        foreach (var d in layer.fishPool) if (d != null) total += d.SpawnWeight;
        if (total <= 0f) return null;

        float roll = UnityEngine.Random.value * total;
        foreach (var d in layer.fishPool)
        {
            if (d == null) continue;
            roll -= d.SpawnWeight;
            if (roll <= 0f) return d;
        }
        return layer.fishPool[layer.fishPool.Count - 1];
    }

    /// <summary>Called by a fish when the player grabs it.</summary>
    public WranglingSpline OnFishWrangled(FishWrangler fish)
    {
        var layer = layers[fish.LayerIndex];
        layer.locked = true;

        foreach (var other in new List<FishWrangler>(layer.occupants.Values))
        {
            if (other != null && other != fish) other.Scare(fish.transform.position);
        }

        return GetClosestSpline(layer, fish.transform.position);
    }

    /// <summary>Called when wrangling ends (captured or escaped).</summary>
    public void OnWrangleEnded(FishWrangler fish, bool captured)
    {
        var layer = layers[fish.LayerIndex];
        Release(layer, fish);
        if (captured) Destroy(fish.gameObject); else fish.Scare(fish.transform.position);
        StartCoroutine(UnlockAfterDelay(layer));
    }

    public void OnFishDespawned(FishWrangler fish)
    {
        Release(layers[fish.LayerIndex], fish);
        Destroy(fish.gameObject);
    }

    private void Release(FishLayer layer, FishWrangler fish)
    {
        if (fish.SpawnArea != null &&
            layer.occupants.TryGetValue(fish.SpawnArea, out var current) && current == fish)
        {
            layer.occupants.Remove(fish.SpawnArea);
        }
    }

    private IEnumerator UnlockAfterDelay(FishLayer layer)
    {
        yield return new WaitForSeconds(respawnDelayAfterWrangle);
        layer.locked = false;
    }

    private static WranglingSpline GetClosestSpline(FishLayer layer, Vector3 pos)
    {
        WranglingSpline best = null;
        float bestDist = float.MaxValue;
        foreach (var s in layer.wranglingSplines)
        {
            if (s == null) continue;
            s.GetClosestT(pos, out float d);
            if (d < bestDist) { bestDist = d; best = s; }
        }
        return best;
    }
}

public static class QuaternionExt
{
    public static Quaternion Yawed(this Quaternion q) => Quaternion.Euler(0f, q.eulerAngles.y, 0f);
}