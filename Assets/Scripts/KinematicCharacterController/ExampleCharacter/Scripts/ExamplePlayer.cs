using KinematicCharacterController;
using KinematicCharacterController.Examples;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace KinematicCharacterController.Examples
{
    public class ExamplePlayer : MonoBehaviour
    {
        public ExampleCharacterController Character;
        public ExampleCharacterCamera CharacterCamera;

        public BackpackSurface BackpackSurface;

        private const string MouseXInput = "Mouse X";
        private const string MouseYInput = "Mouse Y";
        private const string MouseScrollInput = "Mouse ScrollWheel";
        private const string HorizontalInput = "Horizontal";
        private const string VerticalInput = "Vertical";

        public static ExamplePlayer Instance { get; private set; }

        private void Awake()
        {
            Instance = this;
        }

        private void Start()
        {
            Object.DontDestroyOnLoad(this.gameObject);
            Cursor.lockState = CursorLockMode.Locked;

            // Tell camera to follow transform
            CharacterCamera.SetFollowTransform(Character.CameraFollowPoint);

            // Ignore the character's collider(s) for camera obstruction checks
            CharacterCamera.IgnoredColliders.Clear();
            CharacterCamera.IgnoredColliders.AddRange(Character.GetComponentsInChildren<Collider>());


            // force First person
            CharacterCamera.TargetDistance = 0;
        }

        private void Update()
        {
            if (Input.GetMouseButtonDown(0) && !IsPointerOverUI())
            {
                Cursor.lockState = CursorLockMode.Locked;
            }

            if (Input.GetKeyDown(KeyCode.R))
            {
                if (GameObject.Find("Spawn") != null)
                {
                    Character.Motor.SetPosition(GameObject.Find("Spawn").transform.position);
                } else
                {
                    Character.Motor.SetPosition(new Vector3(26.4899998f, 430.589996f, 202.509995f));
                }

                Character.DropPackage();
            }

            if (Input.GetKeyDown(KeyCode.F))
            {
                if (GameObject.Find("Fishpondspawn") != null)
                {
                    Character.Motor.SetPosition(GameObject.Find("Fishpondspawn").transform.position);
                }
            }

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                // Close the application if we're not in the editor
                #if !UNITY_EDITOR
                Application.Quit();
                #endif
            }

            if (!InDialogue)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1)) Character.DropHeldItem(false); // left hand
                if (Input.GetKeyDown(KeyCode.Alpha3)) Character.DropHeldItem(true);  // right hand
            }

            HandleCharacterInput();
        }

        private void LateUpdate()
        {
            // Handle rotating the camera along with physics movers
            if (CharacterCamera.RotateWithPhysicsMover && Character.Motor.AttachedRigidbody != null)
            {
                CharacterCamera.PlanarDirection = Character.Motor.AttachedRigidbody.GetComponent<PhysicsMover>().RotationDeltaFromInterpolation * CharacterCamera.PlanarDirection;
                CharacterCamera.PlanarDirection = Vector3.ProjectOnPlane(CharacterCamera.PlanarDirection, Character.Motor.CharacterUp).normalized;
            }

            HandleCameraInput();
        }

        public float WrangleLookSharpness = 6f;

        private void HandleCameraInput()
        {
            // Create the look input vector for the camera
            float mouseLookAxisUp = Input.GetAxisRaw(MouseYInput);
            float mouseLookAxisRight = Input.GetAxisRaw(MouseXInput);
            Vector3 lookInputVector = new Vector3(mouseLookAxisRight, mouseLookAxisUp, 0f);

            // Prevent moving the camera while the cursor isn't locked
            if (Cursor.lockState != CursorLockMode.Locked)
            {
                lookInputVector = Vector3.zero;
            }

            // Input for zooming the camera (disabled in WebGL because it can cause problems)
            float scrollInput = -Input.GetAxis(MouseScrollInput);
#if UNITY_WEBGL
        scrollInput = 0f;
#endif


            if (InDialogue && _dialogueLookTarget != null)
            {
                // Dialogue: lock look input and interpolate the camera toward the NPC
                lookInputVector = Vector3.zero;
                CharacterCamera.SmoothLookAt(_dialogueLookTarget.position, Time.deltaTime, DialogueLookSharpness);
            }
            // Fish wrangling with both hands: lock look input and face the point between the hands
            else if (Character.TryGetWrangleLookPoint(out Vector3 wrangleLookPoint))
            {
                lookInputVector = Vector3.zero;
                CharacterCamera.SmoothLookAt(wrangleLookPoint, Time.deltaTime, WrangleLookSharpness);
            }
            else
            {
                // Gentle auto-yaw toward wall-parallel while wall running and looking into the wall
                CharacterCamera.AddYaw(Character.GetWallRunCameraYaw(CharacterCamera.PlanarDirection, Time.deltaTime));
            }

            CharacterCamera.CrouchCameraActive = Character.WantsLowCamera;

            // Apply inputs to the camera
            CharacterCamera.UpdateWithInput(Time.deltaTime, scrollInput, lookInputVector);

            // Handle toggling zoom level
            if (Input.GetMouseButtonDown(1))
            {
                // CharacterCamera.TargetDistance = (CharacterCamera.TargetDistance == 0f) ? CharacterCamera.DefaultDistance : 0f;
            }

            if (Input.GetKeyDown(KeyCode.Tab))
            {
                BackpackSurface.OpenBackpack();
            }

            if (Input.GetKeyUp(KeyCode.Tab))
            {
                BackpackSurface.CloseBackpack();
            }
        }

        private void HandleCharacterInput()
        {
            PlayerCharacterInputs characterInputs = new PlayerCharacterInputs();

            // Build the CharacterInputs struct
            characterInputs.MoveAxisForward = Input.GetAxisRaw(VerticalInput);
            characterInputs.MoveAxisRight = Input.GetAxisRaw(HorizontalInput);
            characterInputs.CameraRotation = CharacterCamera.Transform.rotation;
            characterInputs.JumpDown = Input.GetKeyDown(KeyCode.Space);
            characterInputs.JumpHeld = Input.GetKey(KeyCode.Space);
            characterInputs.CrouchDown = Input.GetKeyDown(KeyCode.C) || Input.GetMouseButtonDown(3);
            characterInputs.CrouchUp = Input.GetKeyUp(KeyCode.C) || Input.GetMouseButtonUp(3);
            characterInputs.LeftHand = Input.GetMouseButton(0);
            characterInputs.RightHand = Input.GetMouseButton(1);
            characterInputs.LeftHandDown = Input.GetMouseButtonDown(0);
            characterInputs.RightHandDown = Input.GetMouseButtonDown(1);

            characterInputs.SprintDown = Input.GetKeyDown(KeyCode.LeftShift);

            // No movement, jumping or hand input while talking
            if (InDialogue)
            {
                characterInputs = new PlayerCharacterInputs
                {
                    CameraRotation = characterInputs.CameraRotation
                };
            }

            // Apply inputs to character
            Character.SetInputs(ref characterInputs);
        }

        // Helper method to check if pointer is over UI
        private bool IsPointerOverUI()
        {
            return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        }

        [Header("Dialogue")]
        public float DialogueLookSharpness = 5f;
        public bool InDialogue { get; private set; }
        private Transform _dialogueLookTarget;

        public void EnterDialogue(Transform lookTarget)
        {
            _dialogueLookTarget = lookTarget;
            InDialogue = true;
        }

        public void ExitDialogue()
        {
            InDialogue = false;
            _dialogueLookTarget = null;
        }

    }
}