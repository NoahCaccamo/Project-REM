using KinematicCharacterController.Examples;
using UnityEngine;

/// <summary>
/// Moves the held map to the center of the screen, close to the player's face,
/// while the button of the hand holding it is held. Position only: rotation and scale are untouched.
/// Optionally dims the scene behind it.
/// </summary>
[DefaultExecutionOrder(1000)] // run before HologramMap / HologramMapModel so they read the final pose
public class HeldMapViewer : MonoBehaviour
{
    [Header("View Position")]
    [Tooltip("Distance in front of the camera when fully raised.")]
    public float viewDistance = 0.45f;

    [Tooltip("Offset from screen center when fully raised. X = right, Y = up (camera units).")]
    public Vector2 viewOffset = Vector2.zero;

    [Tooltip("Optional. The part of the model that should sit at screen center (e.g. MapRoot). If empty, this object's pivot is used.")]
    public Transform centerPoint;

    [Header("Timing")]
    public float raiseDuration = 0.35f;
    public float lowerDuration = 0.25f;
    public AnimationCurve ease = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [Header("Backdrop Dim (optional)")]
    public bool enableDim = true;

    [Range(0f, 1f)]
    public float dimAmount = 0.6f;

    [Tooltip("How far behind the map the dim plane sits.")]
    public float dimExtraDistance = 0.15f;

    [Tooltip("Optional. Transparent material for the dim plane. Falls back to the Hologram/DimPlane shader.")]
    public Material dimMaterial;

    [Header("Camera")]
    [Tooltip("Near clip plane used while the map is fully raised, so the close part of the map isn't cut off.")]
    public float raisedNearClip = 0.01f;

    private float originalNearClip;
    private bool nearClipOverridden;

    private HandController handController;
    private Camera cam;
    private bool useLeftButton;
    private float progress;

    private Vector3 baseLocalPosition;

    private Renderer dimRenderer;
    private Material dimMaterialInstance;

    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    void Start()
    {
        handController = GetComponentInParent<HandController>();
        Debug.Log($"HeldMapViewer Start: handController={(handController != null ? handController.name : "NULL")}, parent={(transform.parent != null ? transform.parent.name : "NULL")}", this);

        if (handController == null || transform.parent == null)
        {
            Debug.LogWarning("HeldMapViewer: must be on a model held under a HandController.", this);
            enabled = false;
            return;
        }

        ExampleCharacterController character = FindObjectOfType<ExampleCharacterController>();
        useLeftButton = character != null && character.LeftHandController == handController;
        Debug.Log($"HeldMapViewer: character={(character != null)}, useLeftButton={useLeftButton}", this);

        baseLocalPosition = transform.localPosition;

        if (enableDim) CreateDimPlane();
    }

    void OnDisable()
    {
        if (handController != null) handController.IsUsingItem = false;
        RestoreNearClip();
    }

    void OnDestroy()
    {
        if (handController != null) handController.IsUsingItem = false;
        RestoreNearClip();
        if (dimRenderer != null) Destroy(dimRenderer.gameObject);
        if (dimMaterialInstance != null) Destroy(dimMaterialInstance);
    }

    void Update()
    {
        bool locked = Cursor.lockState == CursorLockMode.Locked;
        bool held = locked && Input.GetMouseButton(useLeftButton ? 0 : 1);

        if (Input.GetMouseButtonDown(useLeftButton ? 0 : 1))
        {
            Debug.Log($"HeldMapViewer: button down, cursor locked={locked}, progress={progress}", this);
        }

        float duration = held ? raiseDuration : lowerDuration;
        progress = Mathf.MoveTowards(progress, held ? 1f : 0f, Time.deltaTime / Mathf.Max(0.0001f, duration));

        handController.IsUsingItem = held;
    }

    void LateUpdate()
    {
        if (cam == null) cam = Camera.main;
        if (cam == null) return;

        float e = ease.Evaluate(progress);

        if (e <= 0f)
        {
            transform.localPosition = baseLocalPosition;
            RestoreNearClip();
            SetDim(0f);
            return;
        }

        // Lower the near clip plane so the close part of the map isn't chopped off
        if (!nearClipOverridden)
        {
            originalNearClip = cam.nearClipPlane;
            nearClipOverridden = true;
        }
        cam.nearClipPlane = Mathf.Lerp(originalNearClip, Mathf.Min(raisedNearClip, originalNearClip), e);

        Transform camT = cam.transform;

        // Rest position follows the hand, so the map also tracks it while lowering
        Vector3 restPos = transform.parent.TransformPoint(baseLocalPosition);

        Vector3 targetCenter = camT.position
                               + camT.forward * viewDistance
                               + camT.right * viewOffset.x
                               + camT.up * viewOffset.y;

        // Shift so centerPoint (not just the pivot) lands on the target
        Vector3 pivotToCenter = centerPoint != null ? centerPoint.position - transform.position : Vector3.zero;
        Vector3 targetPos = targetCenter - pivotToCenter;

        // Position only: rotation and scale are left alone
        transform.position = Vector3.LerpUnclamped(restPos, targetPos, e);

        SetDim(e * dimAmount);
    }

    void RestoreNearClip()
    {
        if (!nearClipOverridden) return;

        if (cam != null) cam.nearClipPlane = originalNearClip;
        nearClipOverridden = false;
    }

    void CreateDimPlane()
    {
        Shader fallback = Shader.Find("Hologram/DimPlane");
        if (dimMaterial == null && fallback == null)
        {
            Debug.LogWarning("HeldMapViewer: no dim material or Hologram/DimPlane shader found. Dim disabled.", this);
            enableDim = false;
            return;
        }

        GameObject plane = GameObject.CreatePrimitive(PrimitiveType.Quad);
        plane.name = "MapDimPlane";
        plane.layer = gameObject.layer;
        Destroy(plane.GetComponent<Collider>());

        dimMaterialInstance = dimMaterial != null ? new Material(dimMaterial) : new Material(fallback);

        dimRenderer = plane.GetComponent<Renderer>();
        dimRenderer.sharedMaterial = dimMaterialInstance;
        dimRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        dimRenderer.receiveShadows = false;
        dimRenderer.enabled = false;
    }

    void SetDim(float alpha)
    {
        if (!enableDim || dimRenderer == null) return;

        if (alpha <= 0.001f || cam == null)
        {
            dimRenderer.enabled = false;
            return;
        }

        dimRenderer.enabled = true;

        float distance = viewDistance + dimExtraDistance;
        Transform camT = cam.transform;
        Transform planeT = dimRenderer.transform;

        planeT.SetPositionAndRotation(camT.position + camT.forward * distance, camT.rotation);

        // Size the quad so it always covers the full screen at that distance
        float height = 2f * distance * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        planeT.localScale = new Vector3(height * cam.aspect * 1.1f, height * 1.1f, 1f);

        Color color = new Color(0f, 0f, 0f, alpha);
        if (dimMaterialInstance.HasProperty(ColorId)) dimMaterialInstance.SetColor(ColorId, color);
        if (dimMaterialInstance.HasProperty(BaseColorId)) dimMaterialInstance.SetColor(BaseColorId, color);
    }

}