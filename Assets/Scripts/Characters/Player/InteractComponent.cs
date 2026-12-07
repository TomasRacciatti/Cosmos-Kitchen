
using System.Collections.Generic;
using Interfaces;
using Managers;
using UI;
using UnityEngine;

namespace Characters.Player
{
    [DefaultExecutionOrder(100)]
    public class InteractComponent : MonoBehaviour
    {
        [Header("Detection")]
        [SerializeField] private LayerMask interactableLayers;
        [SerializeField] private float detectionRadius = 5f;

        [Header("Selection")]
        [SerializeField] private float detectionInterval = 0.1f;

        private readonly List<IInteractable> interactables = new();

        private IInteractable activeInteractable;
        private Camera mainCamera;
        private float detectionTimer;

        public void Interact()
        {
            activeInteractable?.Interact(gameObject);
        }

        private void Start()
        {
            mainCamera = GameManager.Player.MainCamera;
        }

        private void Update()
        {
            detectionTimer += Time.deltaTime;

            if (detectionTimer < detectionInterval)
                return;

            detectionTimer = 0f;

            DetectInteractable();
        }

        private void DetectInteractable()
        {
            if (!mainCamera)
                return;

            IInteractable bestInteractable = null;
            float bestDot = float.NegativeInfinity;

            foreach (IInteractable interactable in interactables)
            {
                if (interactable == null)
                    continue;

                Transform target = ((MonoBehaviour)interactable).transform;

                Vector3 direction = (target.position - mainCamera.transform.position).normalized;

                float dot = Vector3.Dot(mainCamera.transform.forward, direction);

                if (dot > bestDot)
                {
                    bestDot = dot;
                    bestInteractable = interactable;
                }
            }

            if (bestInteractable == activeInteractable)
                return;

            ClearActiveInteractable();

            if (bestInteractable == null)
            {
                CrosshairManager.StopAnimate();
                return;
            }

            activeInteractable = bestInteractable;
            activeInteractable.EnableInteract();

            InteractButton.Show();
            CrosshairManager.StartAnimate();
        }

        private void ClearActiveInteractable()
        {
            if (activeInteractable == null)
                return;

            activeInteractable.DisableInteract();

            InteractButton.Hide();

            activeInteractable = null;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (((1 << other.gameObject.layer) & interactableLayers) == 0)
                return;

            if (other.TryGetComponent<IInteractable>(out var interactable))
            {
                if (!interactables.Contains(interactable))
                    interactables.Add(interactable);
                DetectInteractable();
            }
        }

        private void OnTriggerExit(Collider other)
        {
            if (other.TryGetComponent<IInteractable>(out var interactable))
            {
                interactables.Remove(interactable);

                if (activeInteractable == interactable)
                {
                    ClearActiveInteractable();
                    CrosshairManager.StopAnimate();
                }
            }
        }

        private void OnDisable()
        {
            ClearActiveInteractable();
            interactables.Clear();
            CrosshairManager.StopAnimate();
        }
    }
}