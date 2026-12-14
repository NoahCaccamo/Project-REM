using System.Collections.Generic;
using KinematicCharacterController.Examples;
using UnityEngine;

/// <summary>
/// Hologram map shown above a cube. The player is the center dot; waypoints
/// are placed relative to the player. In-range waypoints use a pin marker at their
/// position, out-of-range waypoints use an arrow clamped to the edge of the map.
/// </summary>
public class HologramMap : MonoBehaviour
{
    [Header("References")]
    [Tooltip("Child transform that holds the dot and markers. Its local XZ plane is the map surface.")]
    public Transform mapRoot;

    [Tooltip("Dot at the center representing the player. Stays at local (0,0,0).")]
    public Transform playerDot;

    [Header("Waypoint Markers")]
    [Tooltip("Shown when the waypoint is inside the map. Model pivot should be at its base, pointing up (pin / beacon).")]
    public GameObject inRangeMarkerPrefab;

    [Tooltip("Shown on the rim when the waypoint is outside the map. Model should point along its local forward (arrow).")]
    public GameObject edgeMarkerPrefab;

    [Tooltip("Pulse size of the in-range marker (0 = no pulse).")]
    public float pulseAmount = 0.15f;
    public float pulseSpeed = 4f;

    [Header("Map Settings")]
    [Tooltip("World units shown from the center to the edge of the map.")]
    public float worldRange = 100f;

    [Tooltip("Radius of the map in local units.")]
    public float mapRadius = 0.1f;

    [Tooltip("If true, the player's facing direction is always 'up' on the map. Otherwise north (+Z) is up.")]
    public bool rotateWithPlayer = true;

    [Tooltip("If true, looking up/down also tilts the map.")]
    public bool rotateWithPitch = true;

    [Tooltip("1 = tilt matches the camera. Use -1 if the tilt goes the wrong way, or less than 1 for a subtler tilt.")]
    public float pitchMultiplier = 1f;

    [Header("Hologram Look")]
    public float bobAmplitude = 0.005f;
    public float bobSpeed = 2f;

    private class MarkerPair
    {
        public Transform inRange;
        public Transform edge;
    }

    private Transform player;
    private Camera playerCamera;
    private readonly Dictionary<MapWaypoint, MarkerPair> markers = new Dictionary<MapWaypoint, MarkerPair>();
    private readonly List<MapWaypoint> stale = new List<MapWaypoint>();
    private Vector3 mapRootBasePosition;
    private bool dirty = true;
    private MaterialPropertyBlock propertyBlock;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    void Awake()
    {
        if (mapRoot == null) mapRoot = transform;
        mapRootBasePosition = mapRoot.localPosition;
        propertyBlock = new MaterialPropertyBlock();
    }

    void OnEnable()
    {
        MapWaypointRegistry.Changed += MarkDirty;
        dirty = true;
    }

    void OnDisable()
    {
        MapWaypointRegistry.Changed -= MarkDirty;
    }

    void MarkDirty() => dirty = true;

    /// <summary>
    /// Rotation applied to the world so it appears oriented relative to where the player is looking.
    /// Shared by the miniature model and the waypoint markers.
    /// </summary>
    public Quaternion GetMapRotation()
    {
        if (!rotateWithPlayer) return Quaternion.identity;

        Transform reference = playerCamera != null ? playerCamera.transform : player;
        if (reference == null) return Quaternion.identity;

        float yaw = reference.eulerAngles.y;
        float pitch = rotateWithPitch
            ? Mathf.DeltaAngle(0f, reference.eulerAngles.x) * pitchMultiplier
            : 0f;

        return Quaternion.Inverse(Quaternion.Euler(pitch, yaw, 0f));
    }

    void LateUpdate()
    {
        if (player == null)
        {
            ExampleCharacterController controller = FindObjectOfType<ExampleCharacterController>();
            if (controller != null) player = controller.transform;
            playerCamera = Camera.main;
            if (player == null) return;
        }

        if (dirty) SyncMarkers();

        // Idle hologram bob
        mapRoot.localPosition = mapRootBasePosition + Vector3.up * (Mathf.Sin(Time.time * bobSpeed) * bobAmplitude);

        if (playerDot != null) playerDot.localPosition = Vector3.zero;

        Quaternion rotation = GetMapRotation();

        foreach (KeyValuePair<MapWaypoint, MarkerPair> pair in markers)
        {
            UpdateMarker(pair.Key, pair.Value, rotation);
        }
    }

    void UpdateMarker(MapWaypoint waypoint, MarkerPair pair, Quaternion rotation)
    {
        Vector3 delta = waypoint.worldPosition - player.position;

        // Same rotation as the miniature, scaled from world units to map units
        Vector3 local = rotation * delta * (mapRadius / worldRange);

        bool inRange = local.magnitude <= mapRadius;

        if (pair.inRange != null)
        {
            pair.inRange.gameObject.SetActive(inRange);
            if (inRange)
            {
                pair.inRange.localPosition = local;
                /*
                float pulse = 1f + Mathf.Sin(Time.time * pulseSpeed) * pulseAmount;
                pair.inRange.localScale = Vector3.one * pulse;
                */
            }
        }

        if (pair.edge != null)
        {
            pair.edge.gameObject.SetActive(!inRange);
            if (!inRange)
            {
                Vector3 direction = local.normalized;
                pair.edge.localPosition = direction * mapRadius;

                // Point outward, toward the waypoint
                if (Mathf.Abs(direction.y) < 0.99f)
                {
                    pair.edge.localRotation = Quaternion.LookRotation(direction, Vector3.up);
                }
            }
        }
    }

    void SyncMarkers()
    {
        dirty = false;

        foreach (MapWaypoint waypoint in MapWaypointRegistry.All)
        {
            MarkerPair pair;
            if (!markers.TryGetValue(waypoint, out pair))
            {
                pair = new MarkerPair();
                if (inRangeMarkerPrefab != null) pair.inRange = Instantiate(inRangeMarkerPrefab, mapRoot).transform;
                if (edgeMarkerPrefab != null) pair.edge = Instantiate(edgeMarkerPrefab, mapRoot).transform;
                markers[waypoint] = pair;
            }

            ApplyColor(pair.inRange, waypoint.color);
            ApplyColor(pair.edge, waypoint.color);
        }

        // Remove markers whose waypoint no longer exists
        stale.Clear();
        foreach (MapWaypoint existing in markers.Keys)
        {
            bool found = false;
            foreach (MapWaypoint current in MapWaypointRegistry.All)
            {
                if (current == existing) { found = true; break; }
            }
            if (!found) stale.Add(existing);
        }

        foreach (MapWaypoint waypoint in stale)
        {
            MarkerPair pair = markers[waypoint];
            if (pair.inRange != null) Destroy(pair.inRange.gameObject);
            if (pair.edge != null) Destroy(pair.edge.gameObject);
            markers.Remove(waypoint);
        }
    }

    void ApplyColor(Transform marker, Color color)
    {
        if (marker == null) return;

        foreach (Renderer r in marker.GetComponentsInChildren<Renderer>())
        {
            r.GetPropertyBlock(propertyBlock);
            propertyBlock.SetColor(BaseColorId, color); // URP Lit / Unlit
            propertyBlock.SetColor(ColorId, color);     // custom shaders
            r.SetPropertyBlock(propertyBlock);
        }
    }
}