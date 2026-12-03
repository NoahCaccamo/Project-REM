using System.Collections.Generic;
using UnityEngine;

public enum FishRarity
{
    Common,
    Uncommon,
    Rare,
    Epic,
    Legendary
}

[CreateAssetMenu(fileName = "NewFish", menuName = "Fishing/Fish Definition")]
public class FishDefinition : ScriptableObject
{
    [Header("Info")]
    public string fishName;
    [TextArea] public string description;
    public Sprite image; // optional

    [Header("Stats")]
    public int baseValue = 10;
    public Vector2 sizeRange = new Vector2(0.8f, 1.2f); // x = min scale, y = max scale
    public FishRarity rarity = FishRarity.Common;
    [Tooltip("Scales wrangle speed / bucking frequency. 1 = normal.")]
    public float difficultyModifier = 1f;

    [Header("Wrangling")]
    public List<MinigameRoot> possibleMinigames = new List<MinigameRoot>
    {

    };
    [Header("Rewards / Spawning")]
    public ItemObject capturedFishItem;
    public GameObject fishPrefab; // prefab must have a FishWrangler
    [Tooltip("Optional model for the catch notification and results screen. Falls back to the fish prefab.")]
    public GameObject displayModel;

    public string DisplayName => string.IsNullOrEmpty(fishName) ? name : fishName;
    public GameObject DisplayModel => displayModel != null ? displayModel : fishPrefab;

    public float SpawnWeight {
        get {
            switch (rarity)
            {
                case FishRarity.Common: return 100f;
                case FishRarity.Uncommon: return 50f;
                case FishRarity.Rare: return 20f;
                case FishRarity.Epic: return 8f;
                default: return 2f;
            }
        }
    }
}