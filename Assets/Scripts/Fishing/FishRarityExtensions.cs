using UnityEngine;

public static class FishRarityExtensions
{
    public static Color GetColor(this FishRarity rarity)
    {
        switch (rarity)
        {
            case FishRarity.Common: return new Color(0.85f, 0.85f, 0.85f);
            case FishRarity.Uncommon: return new Color(0.35f, 0.85f, 0.35f);
            case FishRarity.Rare: return new Color(0.3f, 0.55f, 1f);
            case FishRarity.Epic: return new Color(0.7f, 0.35f, 1f);
            default: return new Color(1f, 0.6f, 0.1f); // Legendary
        }
    }

    public static string ToHex(this FishRarity rarity) => ColorUtility.ToHtmlStringRGB(rarity.GetColor());
}