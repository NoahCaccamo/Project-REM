using Yarn.Unity;

/// <summary>
/// FoodType
/// </summary>
/// <remarks>
/// Automatically generated from Yarn project at Assets/Samples/Yarn Spinner Samples/3.3.0/Custom Actions/CustomActions.yarnproject.
/// </remarks>
[System.CodeDom.Compiler.GeneratedCode("YarnSpinner", "3.3.2.0")]
[Yarn.Unity.Attributes.YarnGeneratedEnum(Yarn.Shared.YarnEnum.BackingType.String)]
public enum FoodType {

    /// <summary>
    /// None
    /// </summary>
    /// <remarks>
    /// Backing value: "none"
    /// </remarks>
    // "none"
    None = 2140143823,

    /// <summary>
    /// Apple
    /// </summary>
    /// <remarks>
    /// Backing value: "apple"
    /// </remarks>
    // "apple"
    Apple = -1456549808,

    /// <summary>
    /// Orange
    /// </summary>
    /// <remarks>
    /// Backing value: "orange"
    /// </remarks>
    // "orange"
    Orange = 499495288,

    /// <summary>
    /// Blueberry
    /// </summary>
    /// <remarks>
    /// Backing value: "blueberry"
    /// </remarks>
    // "blueberry"
    Blueberry = 2032018643,
}

[System.CodeDom.Compiler.GeneratedCode("YarnSpinner", "3.3.2.0")]
internal static class CustomFunctionsVariablesTypeExtensions {
    internal static string GetBackingValue(this FoodType enumValue) {
        switch (enumValue) {
                case FoodType.None:
                    return "none";
                case FoodType.Apple:
                    return "apple";
                case FoodType.Orange:
                    return "orange";
                case FoodType.Blueberry:
                    return "blueberry";
                default:
            throw new System.ArgumentException($"{enumValue} is not a valid enum case.");
        }
    }
}
[System.CodeDom.Compiler.GeneratedCode("YarnSpinner", "3.3.2.0")]
public static class FoodTypeEnumHelper
{
    public static bool TryGetFoodTypeFromBacking(string backingInput, out FoodType foodtype)
    {
        switch (backingInput)
        {
            case "none":
                foodtype = FoodType.None;
                return true;
            case "apple":
                foodtype = FoodType.Apple;
                return true;
            case "orange":
                foodtype = FoodType.Orange;
                return true;
            case "blueberry":
                foodtype = FoodType.Blueberry;
                return true;
        }

        foodtype = default;
        return false;
    }
    public static bool TryGetFoodTypeByName(string name, out FoodType foodtype)
    {
        // because in yarn both EnumType.Value and .Value are valid forms of the enum we need to test if we are the short or full form first.
        if (name.StartsWith('.'))
        {
            name = $"FoodType{name}";
        }

        switch(name)
        {
            case "FoodType.None":
                foodtype = FoodType.None;
                return true;
            case "FoodType.Apple":
                foodtype = FoodType.Apple;
                return true;
            case "FoodType.Orange":
                foodtype = FoodType.Orange;
                return true;
            case "FoodType.Blueberry":
                foodtype = FoodType.Blueberry;
                return true;
        }

        foodtype = default;
        return false;
    }
}
[System.CodeDom.Compiler.GeneratedCode("YarnSpinner", "3.3.2.0")]
public partial class CustomFunctionsVariables : Yarn.Unity.InMemoryVariableStorage, Yarn.Unity.IGeneratedVariableStorage {
    // Accessor for FoodType $desired_food
    /// <summary>
    /// The current type of food that Henry wants
    /// </summary>
    public FoodType DesiredFood {
        get => this.GetEnumValueOrDefault<FoodType>("$desired_food");
        set => this.SetValue("$desired_food", value.GetBackingValue());
    }

    // Accessor for String $selected_food
    /// <summary>
    /// The type of food that the player has just selected
    /// </summary>
    public string SelectedFood {
        get => this.GetValueOrDefault<string>("$selected_food");
        set => this.SetValue<string>("$selected_food", value);
    }

    // Accessor for Number $dice
    /// <summary>
    /// A temporary variable to store dice rolls in
    /// </summary>
    public float Dice {
        get => this.GetValueOrDefault<float>("$dice");
        set => this.SetValue<float>("$dice", value);
    }

}
