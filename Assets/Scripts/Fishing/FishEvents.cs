using System;

public static class FishEvents
{
    public static event Action<CaughtFish> FishCaught;

    public static void RaiseFishCaught(CaughtFish fish) => FishCaught?.Invoke(fish);
}