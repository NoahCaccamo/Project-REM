using KinematicCharacterController.Examples;
using TMPro;
using UnityEngine;

/// <summary>
/// Shows the next fish in the CaughtFishQueue in front of the camera. Grabbing the fish with a hand
/// (normal item pickup) puts it in that hand and brings up the next one until the queue is empty.
/// </summary>
public class FishResultsScreen : MonoBehaviour
{
    public static FishResultsScreen Instance { get; private set; }

    [Header("References")]
    [SerializeField] GameObject root;           // empty, scale 1, disabled. Holds the canvas and model anchor
    [SerializeField] Transform modelAnchor;     // child of root, scale 1, at the centre of the screen
    [SerializeField] TMP_Text nameText;
    [SerializeField] TMP_Text rarityText;
    [SerializeField] TMP_Text valueText;
    [SerializeField] TMP_Text sizeText;
    [SerializeField] TMP_Text remainingText;

    [Header("Placement")]
    [Tooltip("Distance in front of the camera. Clamped to the player's grabDistance so the hand cast can reach the fish.")]
    [SerializeField] float distanceFromCamera = 1.2f;
    [SerializeField] float modelSize = 0.35f;
    [SerializeField] float pickupRadius = 0.2f;
    [SerializeField] float spinSpeed = 45f;

    [Header("Interaction")]
    [Tooltip("Same layer mask as the character controller's interactableLayer.")]
    [SerializeField] LayerMask interactableLayer;

    bool active;
    ItemPickup currentPickup;
    Transform visual;

    void Awake()
    {
        Instance = this;
        root.SetActive(false);
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Update()
    {
        if (visual != null)
        {
            visual.Rotate(0f, spinSpeed * Time.unscaledDeltaTime, 0f, Space.Self);
        }
    }

    /// <summary>Opens the results screen if there are caught fish waiting.</summary>
    public void Begin()
    {
        if (active) return;

        CaughtFishQueue queue = CaughtFishQueue.Instance;
        Camera cam = Camera.main;
        if (queue == null || queue.Count == 0 || cam == null) return;

        float distance = distanceFromCamera;
        ExampleCharacterController controller = CheckpointManager.Instance != null ? CheckpointManager.Instance.Character : null;
        if (controller != null && controller.grabDistance * 0.9f < distance)
        {
            distance = controller.grabDistance * 0.9f;
            Debug.LogWarning($"FishResultsScreen: distance clamped to {distance:0.00} so hands can reach the fish. Raise grabDistance or lower distanceFromCamera.", this);
        }

        root.transform.SetParent(cam.transform, false);
        root.transform.localPosition = new Vector3(0f, 0f, distance);
        root.transform.localRotation = Quaternion.identity;
        root.SetActive(true);
        active = true;

        ShowCurrent();
    }

    void ShowCurrent()
    {
        ClearCurrent();

        CaughtFishQueue queue = CaughtFishQueue.Instance;
        while (queue != null && queue.TryPeek(out CaughtFish fish))
        {
            if (Present(fish, queue.Count - 1)) return;

            // Fish without a usable item can never be picked up, so drop it instead of getting stuck
            queue.TryDequeue(out _);
        }

        Close();
    }

    bool Present(CaughtFish fish, int remaining)
    {
        FishDefinition def = fish.Definition;
        ItemObject item = def.capturedFishItem;
        if (item == null)
        {
            Debug.LogError($"{def.DisplayName} has no capturedFishItem and can't be given to the player.", def);
            return false;
        }

        int layer = LayerFromMask(interactableLayer);

        GameObject pickupGo = new GameObject("FishPickup");
        pickupGo.layer = layer;
        pickupGo.transform.SetParent(modelAnchor, false);

        SphereCollider col = pickupGo.AddComponent<SphereCollider>();
        col.radius = pickupRadius;

        currentPickup = pickupGo.AddComponent<ItemPickup>();
        currentPickup.SetItemData(item);
        currentPickup.PickedUp += OnPickedUp;

        visual = new GameObject("Visual").transform;
        visual.SetParent(pickupGo.transform, false);
        FishDisplayUtil.CreateModel(def, visual, modelSize, layer);

        nameText.text = def.DisplayName;
        nameText.color = def.rarity.GetColor();
        rarityText.text = def.rarity.ToString();
        rarityText.color = def.rarity.GetColor();
        valueText.text = $"Value: {fish.Value}";
        sizeText.text = $"Size: {fish.Size:0.00}x";
        remainingText.text = remaining > 0 ? $"{remaining} more to collect" : string.Empty;

        return true;
    }

    void OnPickedUp(ItemPickup pickup)
    {
        pickup.PickedUp -= OnPickedUp;
        currentPickup = null; // ItemPickup destroys its own GameObject
        visual = null;

        CaughtFishQueue.Instance?.TryDequeue(out _);
        ShowCurrent();
    }

    void ClearCurrent()
    {
        if (currentPickup != null)
        {
            currentPickup.PickedUp -= OnPickedUp;
            Destroy(currentPickup.gameObject);
        }
        currentPickup = null;
        visual = null;
    }

    void Close()
    {
        ClearCurrent();
        active = false;
        root.SetActive(false);
    }

    static int LayerFromMask(LayerMask mask)
    {
        for (int i = 0; i < 32; i++)
        {
            if ((mask.value & (1 << i)) != 0) return i;
        }
        return 0;
    }
}