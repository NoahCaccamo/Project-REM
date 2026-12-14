using UnityEngine;

[CreateAssetMenu(fileName = "New Map", menuName = "Items/Hologram Map")]
public class MapItemObject : ItemObject
{
    [Header("Map Settings")]
    [Tooltip("Waypoints registered when the game starts. Use MapWaypointRegistry.Set at runtime for others.")]
    public MapWaypoint[] startingWaypoints;

    private void OnEnable()
    {
        type = ItemType.Equipment;
    }

    public void RegisterStartingWaypoints()
    {
        if (startingWaypoints == null) return;

        foreach (MapWaypoint waypoint in startingWaypoints)
        {
            MapWaypointRegistry.Set(waypoint.id, waypoint.worldPosition, waypoint.label, waypoint.color);
        }
    }

    public override void OnUse(PlayerContext context, Hand hand)
    {
        // Passive item: the hologram updates itself. Hook toggles/zoom here later.
    }
}