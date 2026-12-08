using KinematicCharacterController.Examples;
using UnityEngine;

/// <summary>
/// Per-fish controller. Idle: wanders inside its spawn collider. When grabbed it swims to the
/// nearest wrangling spline on its layer, then follows it while bucking. Scared fish flee and fade out.
/// </summary>
public class FishWrangler : MonoBehaviour
{
    public enum FishState { Idle, Approaching, Wrangling, Fleeing }
    public enum MinigameType { GuitarHero, BulletHell, Platformer }

    [Header("Fish Behavior")]
    public FishState currentState = FishState.Idle;
    public float idleSpeed = 1.5f;
    public float turnSpeed = 3f;
    public float wrangleSpeed = 8f;
    public float approachSpeed = 10f;
    public float fleeSpeed = 12f;
    public float fleeFadeDuration = 1.5f;
    public float fleeDistance = 15f;

    [Header("Bucking Behavior")]
    public float buckDuration = 2f;
    public float buckCooldownMin = 3f;
    public float buckCooldownMax = 6f;
    public Color normalColor = Color.blue;
    public Color buckingColor = Color.red;
    public MeshRenderer fishRenderer;

    [Header("Wrangling Requirements")]
    public int notesRequiredToCapture = 10;

    // Runtime data (set by FishManager)
    public FishDefinition Definition { get; private set; }
    public FishManager Manager { get; private set; }
    public int LayerIndex { get; private set; }
    public Collider SpawnArea { get; private set; }
    public float DifficultyModifier => Definition != null ? Definition.difficultyModifier : 1f;

    private ExampleCharacterController wranglingPlayer;
    private MinigameRoot chosenMinigame;
    private bool isBeingWrangled;
    private bool isBucking;
    private float buckTimer;
    private float buckCooldownTimer;

    // Idle wander
    private Vector3 wanderTarget;

    // Spline following
    private WranglingSpline spline;
    private float splineT;

    // Fleeing
    private Vector3 fleeTarget;
    private float fadeTimer;
    private bool fleeFading;

    // This should be used by like fish manager or handled by data. Treat as temporary for now.
    public float SizeMultiplier { get; private set; } = 1f;

    public void Initialize(FishManager manager, int layerIndex, FishDefinition definition, Collider spawnArea)
    {
        Manager = manager;
        LayerIndex = layerIndex;
        Definition = definition;
        SpawnArea = spawnArea;

        SizeMultiplier = Random.Range(definition.sizeRange.x, definition.sizeRange.y);
        transform.localScale *= SizeMultiplier;

        if (definition.possibleMinigames.Count > 0)
        {
            chosenMinigame = definition.possibleMinigames[Random.Range(0, definition.possibleMinigames.Count)];
        }

        PickWanderTarget();
        ResetBuckCooldown();
    }

    void Update()
    {
        switch (currentState)
        {
            case FishState.Idle: UpdateIdle(); break;
            case FishState.Approaching: UpdateApproaching(); break;
            case FishState.Wrangling: UpdateWrangling(); break;
            case FishState.Fleeing: UpdateFleeing(); break;
        }
    }

    // ---------- Idle ----------
    private void UpdateIdle()
    {
        if (SpawnArea == null) return;

        if ((transform.position - wanderTarget).sqrMagnitude < 0.5f) PickWanderTarget();
        SwimToward(wanderTarget, idleSpeed);
    }

    private void PickWanderTarget()
    {
        wanderTarget = SpawnArea != null ? RandomPointInCollider(SpawnArea) : transform.position;
    }

    private void SwimToward(Vector3 target, float speed)
    {
        Vector3 dir = target - transform.position;
        if (dir.sqrMagnitude < 0.0001f) return;

        Quaternion look = Quaternion.LookRotation(dir.normalized);
        transform.rotation = Quaternion.Slerp(transform.rotation, look, turnSpeed * Time.deltaTime);
        transform.position += transform.forward * speed * Time.deltaTime;
    }

    // ---------- Approaching spline ----------
    private void UpdateApproaching()
    {
        if (spline == null) { currentState = FishState.Wrangling; return; }

        Vector3 target = spline.Evaluate(splineT);
        transform.position = Vector3.MoveTowards(transform.position, target, approachSpeed * Time.deltaTime);
        Vector3 dir = target - transform.position;
        if (dir.sqrMagnitude > 0.001f)
        {
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), turnSpeed * 2f * Time.deltaTime);
        }

        if (dir.sqrMagnitude < 0.25f) currentState = FishState.Wrangling;
    }

    // ---------- Wrangling ----------
    private void UpdateWrangling()
    {
        if (!isBeingWrangled || spline == null) return;

        float speed = wrangleSpeed * DifficultyModifier;
        splineT = Mathf.Repeat(splineT + speed / spline.Length * Time.deltaTime, 1f);

        transform.position = spline.Evaluate(splineT);
        Vector3 tangent = spline.EvaluateTangent(splineT);
        if (tangent != Vector3.zero) transform.forward = tangent;

        UpdateBucking();
    }

    private void UpdateBucking()
    {
        if (isBucking)
        {
            buckTimer -= Time.deltaTime;
            if (buckTimer <= 0f) EndBuck();
        }
        else
        {
            buckCooldownTimer -= Time.deltaTime;
            if (buckCooldownTimer <= 0f) StartBuck();
        }
    }

    private void StartBuck()
    {
        isBucking = true;
        buckTimer = buckDuration;
        SetColor(buckingColor);
        Debug.Log("Fish is BUCKING! Use one hand only!");
    }

    private void EndBuck()
    {
        isBucking = false;
        ResetBuckCooldown();
        SetColor(normalColor);
    }

    private void ResetBuckCooldown()
    {
        // Higher difficulty => shorter cooldowns
        buckCooldownTimer = Random.Range(buckCooldownMin, buckCooldownMax) / Mathf.Max(0.1f, DifficultyModifier);
    }

    private void SetColor(Color c)
    {
        if (fishRenderer == null) return;
        Color current = fishRenderer.material.color;
        c.a = current.a;
        fishRenderer.material.color = c;
    }

    // Called whenever player grabs (one or two hands)
    public void OnGrabbedByPlayer(ExampleCharacterController player, bool leftHand, bool rightHand)
    {
        if (isBeingWrangled || currentState == FishState.Fleeing) return;

        isBeingWrangled = true;
        wranglingPlayer = player;

        spline = Manager.OnFishWrangled(this); // scares the rest of the layer
        if (spline != null)
        {
            splineT = spline.GetClosestT(transform.position, out _);
            currentState = FishState.Approaching;
        }
        else
        {
            Debug.LogWarning($"Layer {LayerIndex} has no wrangling splines; fish cannot be wrangled.");
            currentState = FishState.Wrangling;
        }

        MinigameManager.Instance.StartMinigame(chosenMinigame, OnMinigameFinished);
        Debug.Log($"Fish wrangling started ({chosenMinigame})! Collect {notesRequiredToCapture} to capture!");
    }

    private void OnMinigameFinished(bool success)
    {
        if (!isBeingWrangled) return;
        isBeingWrangled = false;

        if (wranglingPlayer != null)
        {
            wranglingPlayer.OnFishCaptured();
            wranglingPlayer = null;
        }

        if (success && Definition != null)
        {
            FishEvents.RaiseFishCaught(new CaughtFish(Definition, SizeMultiplier));
        }

        if (isBucking) EndBuck();
        Manager.OnWrangleEnded(this, success);
    }

    /// <summary>
    /// Called by the player controller when both hands let go (Approaching or Wrangling).
    /// Stops the minigame and sends the fish away.
    /// </summary>
    public void OnReleasedByPlayer()
    {
        if (!isBeingWrangled) return;
        isBeingWrangled = false;
        wranglingPlayer = null;

        if (isBucking) EndBuck();

        // Stop() doesn't invoke the completion callback, so OnMinigameFinished won't run twice
        if (MinigameManager.Instance != null)
        {
            MinigameManager.Instance.Stop();
        }

        Manager.OnWrangleEnded(this, false); // releases the spawn slot, scares the fish, unlocks the layer
    }

    // ---------- Fleeing ----------
    /// <summary>Swim away from a point, then fade out and despawn.</summary>
    public void Scare(Vector3 threatPosition)
    {
        if (currentState == FishState.Fleeing) return;

        currentState = FishState.Fleeing;
        isBeingWrangled = false;
        Vector3 away = transform.position - threatPosition;
        away.y = 0f;
        if (away.sqrMagnitude < 0.01f) away = Random.insideUnitSphere;
        fleeTarget = transform.position + away.normalized * fleeDistance;
        fadeTimer = 0f;
        fleeFading = true;
    }

    private void UpdateFleeing()
    {
        SwimToward(fleeTarget, fleeSpeed);

        if (!fleeFading) return;
        fadeTimer += Time.deltaTime;
        float alpha = 1f - Mathf.Clamp01(fadeTimer / fleeFadeDuration);

        if (fishRenderer != null)
        {
            Color c = fishRenderer.material.color;
            c.a = alpha;
            fishRenderer.material.color = c;
        }

        if (alpha <= 0f)
        {
            fleeFading = false;
            Manager.OnFishDespawned(this);
        }
    }

    // ---------- Helpers ----------
    public static Vector3 RandomPointInCollider(Collider col)
    {
        Bounds b = col.bounds;
        for (int i = 0; i < 20; i++)
        {
            Vector3 p = new Vector3(
                Random.Range(b.min.x, b.max.x),
                Random.Range(b.min.y, b.max.y),
                Random.Range(b.min.z, b.max.z));
            if (col.ClosestPoint(p) == p) return p; // point is inside the collider
        }
        return b.center;
    }
}