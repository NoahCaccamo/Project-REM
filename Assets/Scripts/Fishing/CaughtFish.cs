using UnityEngine;

/// <summary>One successfully caught fish. Created when the wrangle minigame is won.</summary>
public class CaughtFish
{
    public FishDefinition Definition { get; }
    public float Size { get; }  // size multiplier rolled from Definition.sizeRange
    public int Value { get; }

    public CaughtFish(FishDefinition definition, float size)
    {
        Definition = definition;
        Size = size;
        Value = Mathf.RoundToInt(definition.baseValue * size);
    }
}