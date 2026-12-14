using UnityEngine;

/// <summary>
/// Registers a waypoint on the hologram map. Either follows this transform,
/// or uses manually entered coordinates.
/// </summary>
public class MapWaypointSource : MonoBehaviour
{
    public string id = "waypoint";
    public string label = "Waypoint";
    public Color color = Color.yellow;

    [Tooltip("If true, uses this object's position. Otherwise uses the coordinates below.")]
    public bool useTransformPosition = true;

    [Tooltip("World X (x) and Z (y) coordinates.")]
    public Vector2 coordinates;

    void OnEnable()
    {
        Vector3 position = useTransformPosition
            ? transform.position
            : new Vector3(coordinates.x, 0f, coordinates.y);

        MapWaypointRegistry.Set(id, position, label, color);
    }

    void OnDisable()
    {
        MapWaypointRegistry.Remove(id);
    }
}