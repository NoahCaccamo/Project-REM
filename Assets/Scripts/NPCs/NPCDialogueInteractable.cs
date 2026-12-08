using KinematicCharacterController.Examples;
using UnityEngine;
using Yarn.Unity;
using Yarn.Unity.Samples;

/// <summary>
/// Player-facing wrapper around the Yarn Spinner sample <see cref="DialogueInteractable"/>.
/// The base class handles the dialogue reference, runner, events and NPC turning
/// (via SimpleCharacter.lookTarget). This adds:
///  - IInteractable, so either hand can start the conversation
///  - the player's camera interpolating to look at the NPC for the duration
///  - a fallback yaw turn if the NPC has no SimpleCharacter
/// </summary>
[RequireComponent(typeof(ChatterNPC))]
public class NPCDialogueInteractable : DialogueInteractable, IInteractable
{
    [Header("Player Look At")]
    [Tooltip("Point the player's camera looks at (e.g. the head). Defaults to this transform.")]
    [SerializeField] private Transform lookAtPoint;

    [Header("Fallback NPC Turning (used when there is no SimpleCharacter)")]
    [SerializeField] private float turnSharpness = 6f;

    private DialogueRunner runner;
    private bool inConversation;
    private Transform turnTarget;
    private Quaternion originalRotation;

    public Transform LookAtPoint => lookAtPoint != null ? lookAtPoint : transform;

    private void Start()
    {
        runner = FindAnyObjectByType<DialogueRunner>();
        originalRotation = transform.rotation;
    }

    public bool CanInteract()
    {
        return !inConversation && runner != null && !runner.IsDialogueRunning;
    }

    public void OnInteract(PlayerContext context)
    {
        if (!CanInteract()) return;

        _ = Interact(context.playerTransform.gameObject);
    }

    public override async YarnTask Interact(GameObject interactor)
    {
        inConversation = true;

        ExamplePlayer player = interactor.GetComponentInParent<ExamplePlayer>();
        if (player == null)
        {
            player = ExamplePlayer.Instance;
        }
        if (player == null)
        {
            Debug.LogWarning("NPCDialogueInteractable: no ExamplePlayer found, camera won't look at the NPC.", this);
        }

        bool useFallbackTurn = InteractorShouldTurnToFaceWhenInteracted
            && !TryGetComponent<SimpleCharacter>(out _)
            && !TryGetComponent<SimpleCharacter2D>(out _);

        if (useFallbackTurn)
        {
            originalRotation = transform.rotation;
            turnTarget = interactor.transform;
        }

        if (player != null)
        {
            player.EnterDialogue(LookAtPoint);
        } else
        {
            Debug.LogError(interactor);
        }

            var destroyToken = destroyCancellationToken;

        try
        {
            // Runs the Yarn node, fires onInteractionStarted and handles SimpleCharacter turning
            await base.Interact(interactor);
        }
        finally
        {
            if (!destroyToken.IsCancellationRequested)
            {
                if (player != null)
                {
                    player.ExitDialogue();
                }
                turnTarget = null;
                inConversation = false;
            }
        }
    }

    private void Update()
    {
        Quaternion target;

        if (turnTarget != null)
        {
            // Yaw only, so the NPC doesn't tilt toward a high or low camera
            Vector3 toPlayer = Vector3.ProjectOnPlane(turnTarget.position - transform.position, Vector3.up);
            if (toPlayer.sqrMagnitude < 0.0001f) return;
            target = Quaternion.LookRotation(toPlayer.normalized, Vector3.up);
        }
        else if (!inConversation && Quaternion.Angle(transform.rotation, originalRotation) > 0.1f
                 && !TryGetComponent<SimpleCharacter>(out _) && !TryGetComponent<SimpleCharacter2D>(out _))
        {
            target = originalRotation;
        }
        else
        {
            return;
        }

        transform.rotation = Quaternion.Slerp(transform.rotation, target, 1f - Mathf.Exp(-turnSharpness * Time.deltaTime));
    }
}