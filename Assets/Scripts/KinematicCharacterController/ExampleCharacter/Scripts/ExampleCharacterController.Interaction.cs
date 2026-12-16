using UnityEngine;

namespace KinematicCharacterController.Examples
{
    public partial class ExampleCharacterController
    {
        private bool _interactRequestedL = false;
        private bool _interactRequestedR = false;

        private void HandleItemPickup(ItemPickup pickup)
        {
            ItemObject item = pickup.ItemData;

            switch (item.type)
            {
                case ItemType.Equipment:
                    EquipmentObject equipment = item as EquipmentObject;
                    if (equipment != null)
                    {
                        // add item to inventory here

                        Debug.Log($"Picked up Equipment: {item.name}");
                    }
                    break;
                default:
                    break;
            }

            pickup.OnPickedUp();
        }

        [Header("Dropping Items")]
        [Tooltip("How far in front of the camera the item spawns when there is room.")]
        public float dropDistance = 0.8f;

        [Tooltip("Largest radius used for the clearance checks, so huge models don't refuse to drop.")]
        public float dropMaxRadius = 0.5f;

        [Tooltip("Gap kept between the dropped item and a wall.")]
        public float dropSkin = 0.03f;

        [Tooltip("Layers that block the drop (level geometry). The player is always ignored.")]
        public LayerMask dropBlockingLayers = ~0;

        /// <summary>
        /// Drops the item in the given hand as its pickup prefab, in front of the camera.
        /// Returns false (and keeps the item) if there's no room or no pickup prefab.
        /// </summary>
        public bool DropHeldItem(bool isRight)
        {
            Hand hand = isRight ? rightHand : leftHand;
            if (hand.IsEmpty) return false;

            ItemObject item = hand.heldItem;
            GameObject pickupPrefab = item.prefab; // change to item.altPrefab if that's your pickup form
            if (pickupPrefab == null)
            {
                Debug.LogWarning($"Can't drop {item.name}: no pickup prefab assigned.");
                return false;
            }

            Transform camT = playerCamera.transform;
            Vector3 origin = camT.position;
            Vector3 direction = camT.forward;

            Quaternion rotation = Quaternion.Euler(0f, camT.eulerAngles.y, 0f) * pickupPrefab.transform.rotation;
            GameObject instance = Instantiate(pickupPrefab, origin, rotation);

            // The pickup needs a collider to be interactable and to measure
            Collider[] colliders = instance.GetComponentsInChildren<Collider>();
            if (colliders.Length == 0)
            {
                SphereCollider fallback = instance.AddComponent<SphereCollider>();
                fallback.radius = 0.15f;
                colliders = new Collider[] { fallback };
                Debug.LogWarning($"{pickupPrefab.name} has no collider, added a default one.");
            }

            Bounds bounds = colliders[0].bounds;
            for (int i = 1; i < colliders.Length; i++) bounds.Encapsulate(colliders[i].bounds);
            float radius = Mathf.Min(bounds.extents.magnitude, dropMaxRadius);

            if (!TryFindDropPosition(instance.transform, origin, direction, radius, out Vector3 position))
            {
                Debug.Log($"No room to drop {item.name}.");
                Destroy(instance);
                return false;
            }

            // Keep the item's centre offset from its pivot
            Vector3 pivotOffset = instance.transform.position - bounds.center;
            instance.transform.position = position + pivotOffset;

            ItemPickup pickup = instance.GetComponent<ItemPickup>();
            if (pickup == null) pickup = instance.AddComponent<ItemPickup>();
            pickup.SetItemData(item);

            Rigidbody body = instance.GetComponent<Rigidbody>();
            if (body == null) body = instance.AddComponent<Rigidbody>();
            body.isKinematic = false;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            // body.linearVelocity = Motor.BaseVelocity + direction * dropForwardSpeed;

            hand.Drop();
            return true;
        }

        private bool TryFindDropPosition(Transform ownInstance, Vector3 origin, Vector3 direction, float radius, out Vector3 position)
        {
            // How far can the item travel before it touches level geometry?
            float travel = dropDistance;
            RaycastHit[] hits = Physics.SphereCastAll(origin, radius, direction, dropDistance, dropBlockingLayers, QueryTriggerInteraction.Ignore);
            foreach (RaycastHit hit in hits)
            {
                if (IsOwnCollider(hit.collider, ownInstance)) continue;
                travel = Mathf.Min(travel, hit.distance);
            }

            // Back off a little, then verify there's really nothing overlapping. Step back toward the player if there is.
            const int steps = 5;
            for (int i = 0; i <= steps; i++)
            {
                float t = Mathf.Max(0f, travel - dropSkin) * (1f - (float)i / (steps + 1));
                Vector3 candidate = origin + direction * t;

                if (!IsOverlapping(candidate, radius * 0.95f, ownInstance))
                {
                    position = candidate;
                    return true;
                }
            }

            position = origin;
            return false;
        }

        private bool IsOverlapping(Vector3 center, float radius, Transform ownInstance)
        {
            Collider[] overlaps = Physics.OverlapSphere(center, radius, dropBlockingLayers, QueryTriggerInteraction.Ignore);
            foreach (Collider overlap in overlaps)
            {
                if (!IsOwnCollider(overlap, ownInstance)) return true;
            }
            return false;
        }

        private bool IsOwnCollider(Collider collider, Transform ownInstance)
        {
            return collider.transform.IsChildOf(ownInstance) || collider.transform.IsChildOf(transform);
        }

        void Interact(bool isRight = false)
        {
            Hand activeHand = isRight ? rightHand : leftHand;

            PlayerContext context = new PlayerContext(transform, playerCamera, Motor);

            if (!activeHand.IsEmpty)
            {
                activeHand.Use(context);

                // Reset the interact request right after use
                if (!isRight)
                {
                    _interactRequestedL = false;
                    return;
                }
                else
                {
                    _interactRequestedR = false;
                    return;
                }
            }

            Vector3 origin = playerCamera.transform.position;
            Vector3 direction = playerCamera.transform.forward;

            RaycastHit hit = isRight ? rightHandHit : leftHandHit;

            if (Physics.SphereCast(origin, grabRadius, direction, out hit, grabDistance, interactableLayer))
            {

                // Update the appropriate hand hit variable
                if (isRight)
                {
                    rightHandHit = hit;
                }
                else
                {
                    leftHandHit = hit;
                }

                IInteractable interactable = hit.collider.GetComponent<IInteractable>();
                if (interactable != null && interactable.CanInteract())
                {
                    interactable.OnInteract(context);
                    ResetInteractRequest(isRight);
                    return;
                }

                ItemPickup pickup = hit.collider.GetComponent<ItemPickup>();
                if (pickup != null)
                {
                    Debug.Log("picking up item" + pickup.ItemData.name);
                    activeHand.PickUp(pickup);
                    // HandleItemPickup(pickup);
                    ResetInteractRequest(isRight);
                    return;
                }

                // Next, check if it's a package
                PackagePickup packagePickup = hit.collider.GetComponent<PackagePickup>();
                if (packagePickup != null)
                {
                    HandlePackagePickup(packagePickup);
                    ResetInteractRequest(isRight);
                    return;
                }

                // THIS SUCKS - change later
                if (hit.collider.name.Contains("PackageDropoff"))
                {
                    DropPackage();
                    ResetInteractRequest(isRight);
                    return;
                }
            }



            // We interacted so stop the request
            ResetInteractRequest(isRight);

        }

        void ResetInteractRequest(bool isRight)
        {
            if (isRight)
            {
                _interactRequestedR = false;
            }
            else
            {
                _interactRequestedL = false;
            }
        }

        void HandlePackagePickup(PackagePickup packagePickup)
        {
            if (playerCharacter.currentPackage != null)
            {
                Debug.Log("Already carrying a package!");
                return;
            }
            // Apply package modifiers
            playerCharacter.AcceptPackage(packagePickup.PackageData);

            //Transform pickup
            Transform dropoff = LocationRegistry.ResolveDropoff(packagePickup.PackageData.dropoffLocation);
            deliveryWaypoint.target = dropoff.position;

            // Update world sections if needed
            WorldSectionManager.Instance.RefreshWorld(packagePickup.PackageData);

            Debug.Log($"Picked up package: {packagePickup.PackageData.themeName}");
        }

        public void DropPackage()
        {
            if (playerCharacter.currentPackage == null) return;

            // Remove all modifiers applied by the package
            playerCharacter.modifierHandler.RemoveAll();

            // Optionally reset world sections
            WorldSectionManager.Instance.RefreshWorld(defaultMemoryType);

            Transform pickup = LocationRegistry.FindNearestPickup(playerCamera.transform);
            deliveryWaypoint.target = pickup.position;

            playerCharacter.currentPackage = null;
        }

    }
}

