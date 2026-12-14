using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace BON
{
    public class WeaponPickup : Interactable
    {
        public WeaponItem weapon;

        // Items on the ground are loose physics objects: the player shoves them aside when
        // walking through, but can't stand on them or be pushed by them. Done at runtime so
        // every pickup prefab (including newly created ones) behaves the same.
        private void Awake()
        {
            LooseObject.Assign(gameObject);
            if (!GetComponents<Collider>().Any(c => c.enabled && !c.isTrigger))
                FitSolidCollider();
            // Explicit check: Unity's fake-null GetComponent result defeats '??'.
            var body = GetComponent<Rigidbody>();
            if (body == null) body = gameObject.AddComponent<Rigidbody>();
            body.mass = 2f;
            body.linearDamping = 0.5f;
            body.angularDamping = 0.5f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        }

        // Stay exactly where placed (tables, displays) until something disturbs it.
        private void Start() => GetComponent<Rigidbody>().Sleep();

        private void FitSolidCollider()
        {
            var renderers = GetComponentsInChildren<Renderer>().Where(r => r.enabled && !(r is ParticleSystemRenderer)).ToArray();
            var box = gameObject.AddComponent<BoxCollider>();
            if (renderers.Length == 0) { box.size = Vector3.one * 0.2f; return; }
            // Fit the visible model in this object's local space.
            Bounds local = new Bounds(transform.InverseTransformPoint(renderers[0].bounds.center), Vector3.zero);
            foreach (var renderer in renderers)
            {
                Bounds world = renderer.bounds;
                for (int corner = 0; corner < 8; corner++)
                {
                    Vector3 point = world.center + Vector3.Scale(world.extents,
                        new Vector3((corner & 1) == 0 ? -1 : 1, (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1));
                    local.Encapsulate(transform.InverseTransformPoint(point));
                }
            }
            box.center = local.center;
            box.size = Vector3.Max(local.size, Vector3.one * 0.05f);
        }

        public override void Interact(PlayerManager playerManager)
        {
            base.Interact(playerManager);

            PickUpItem(playerManager);
        }

        private void PickUpItem(PlayerManager playerManager)
        {
            PlayerInventory playerInventory;
            PlayerLocomotion playerLocomotion;
            PlayerAnimatorHandler animatorHandler;

            playerInventory = playerManager.GetComponent<PlayerInventory>();
            playerLocomotion = playerManager.GetComponent<PlayerLocomotion>();
            animatorHandler = playerManager.GetComponentInChildren<PlayerAnimatorHandler>();

            //playerLocomotion.rigidbody.linearVelocity = Vector3.zero; // Stops the player from moving while pickup up an item
            //animatorHandler.PlayTargetAnimation("Pickup", true);    //  Plays the animation of looting the item
            playerInventory.weaponsInventory.Add(weapon);

            playerManager.itemPopUp.GetComponentInChildren<TextMeshProUGUI>().text = weapon.itemName;
            playerManager.itemPopUp.GetComponentInChildren<RawImage>().texture = weapon.itemIcon.texture;
            playerManager.itemPopUp.gameObject.SetActive(true);
            Debug.Log("Item found: " + weapon.itemName);
            Destroy(gameObject);
        }
    }
}

