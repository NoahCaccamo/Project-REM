using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class MapWaypoint
{
    public string id;
    public string label;
    public Vector3 worldPosition;
    public Color color = Color.yellow;
}

/// <summary>
/// Global list of waypoints shown on every hologram map.
/// Call from anywhere: MapWaypointRegistry.Set("home", new Vector3(120, 0, -40));
/// </summary>
public static class MapWaypointRegistry
{
    private static readonly Dictionary<string, MapWaypoint> waypoints = new Dictionary<string, MapWaypoint>();

    public static event Action Changed;

    public static IEnumerable<MapWaypoint> All => waypoints.Values;

    public static MapWaypoint Set(string id, Vector3 worldPosition, string label = null, Color? color = null)
    {
        MapWaypoint waypoint;
        if (!waypoints.TryGetValue(id, out waypoint))
        {
            waypoint = new MapWaypoint { id = id };
            waypoints[id] = waypoint;
        }

        waypoint.label = label ?? id;
        waypoint.worldPosition = worldPosition;
        waypoint.color = color ?? Color.yellow;
        Changed?.Invoke();
        return waypoint;
    }

    /// <summary>Convenience for 2D coordinates (x, z). Y is ignored by the map.</summary>
    public static MapWaypoint Set(string id, float x, float z, string label = null, Color? color = null)
    {
        return Set(id, new Vector3(x, 0f, z), label, color);
    }

    public static void Remove(string id)
    {
        if (waypoints.Remove(id)) Changed?.Invoke();
    }

    public static void Clear()
    {
        waypoints.Clear();
        Changed?.Invoke();
    }
}