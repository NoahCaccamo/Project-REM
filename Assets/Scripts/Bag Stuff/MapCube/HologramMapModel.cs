using KinematicCharacterController.Examples;
using UnityEngine;

/// <summary>
/// Shows a hand-made low detail model of the world as a small hologram,
/// centered on the player and clipped to a radius.
/// Put this on the same object as HologramMap (MapRoot).
/// </summary>
public class HologramMapModel : MonoBehaviour
{
    [Header("References")]
    [Tooltip("Provides worldRange (world units from center to edge), mapRadius (local units) and rotateWithPlayer.")]
    public HologramMap hologramMap;

    [Tooltip("Your low detail world model prefab.")]
    public GameObject miniatureWorldPrefab;

    [Header("Model Alignment")]
    [Tooltip("Model units per world unit. 1 = the model is authored at the same size as the world.")]
    public float modelUnitsPerWorldUnit = 1f;

    [Tooltip("Position in the model's own space that corresponds to world (0,0,0).")]
    public Vector3 modelOriginOffset = Vector3.zero;

    [Header("Hologram Look")]
    public Color tint = new Color(0.3f, 0.9f, 1f, 1f);

    [Tooltip("How far (in map local units) the model shows below the map plane.")]
    public float heightBelow = 0.02f;

    [Tooltip("How far (in map local units) the model shows above the map plane.")]
    public float heightAbove = 0.06f;

    [Range(0f, 1f)]
    public float edgeFade = 0.2f;

    private Transform modelRoot;
    private Material material;
    private Transform player;
    private Camera playerCamera;

    private static readonly int WorldToMapId = Shader.PropertyToID("_MapWorldToLocal");
    private static readonly int RadiusId = Shader.PropertyToID("_MapRadius");
    private static readonly int HeightId = Shader.PropertyToID("_MapHeightRange");
    private static readonly int FadeId = Shader.PropertyToID("_EdgeFade");

    void Awake()
    {
        if (hologramMap == null) hologramMap = GetComponent<HologramMap>();
        if (miniatureWorldPrefab == null || hologramMap == null) return;

        Transform mapRoot = hologramMap.mapRoot != null ? hologramMap.mapRoot : transform;

        GameObject instance = Instantiate(miniatureWorldPrefab, mapRoot);
        instance.name = "MiniatureWorld";
        modelRoot = instance.transform;

        // The miniature is visual only
        foreach (Collider c in instance.GetComponentsInChildren<Collider>())
        {
            Destroy(c);
        }

        material = new Material(Shader.Find("Hologram/ClippedMapModel"));
        material.SetColor("_Color", tint);

        foreach (Renderer r in instance.GetComponentsInChildren<Renderer>())
        {
            Material[] mats = new Material[r.sharedMaterials.Length];
            for (int i = 0; i < mats.Length; i++) mats[i] = material;
            r.sharedMaterials = mats;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
    }

    void OnDestroy()
    {
        if (material != null) Destroy(material);
    }

    void LateUpdate()
    {
        if (modelRoot == null) return;

        if (player == null)
        {
            ExampleCharacterController controller = FindObjectOfType<ExampleCharacterController>();
            if (controller != null) player = controller.transform;
            playerCamera = Camera.main;
            if (player == null) return;
        }

        float mapRadius = hologramMap.mapRadius;
        float worldRange = Mathf.Max(0.01f, hologramMap.worldRange);

        // Map units per world unit, then per model unit
        float mapPerWorld = mapRadius / worldRange;
        float modelScale = mapPerWorld / Mathf.Max(0.0001f, modelUnitsPerWorldUnit);

        Quaternion rotation = hologramMap.GetMapRotation();
        Vector3 playerModelPos = player.position * modelUnitsPerWorldUnit + modelOriginOffset;

        modelRoot.localRotation = rotation;
        modelRoot.localScale = Vector3.one * modelScale;
        modelRoot.localPosition = -(rotation * (playerModelPos * modelScale));

        // Clip cylinder in MapRoot local space, so it follows the cube's tilt and scale
        Transform mapRoot = modelRoot.parent;
        material.SetMatrix(WorldToMapId, mapRoot.worldToLocalMatrix);
        material.SetFloat(RadiusId, mapRadius);
        material.SetVector(HeightId, new Vector4(heightBelow, heightAbove, 0f, 0f));
        material.SetFloat(FadeId, edgeFade);
    }
}