using System;
using Characters.Clients;
using Characters.Clients.Plates;
using Characters.Player;
using Cinemachine;
using DialogueEditor;
using Interfaces;
using Items.Core;
using Items.Inventory;
using Managers;
using UnityEngine;

namespace Characters.Customers
{
    public class Customer : MonoBehaviour, IInteractable
    {
        [SerializeField] private Transform playerTransform;
        [SerializeField] private CinemachineVirtualCamera cinemachineVirtualCamera;
        [SerializeField] private NPCSpeaker npcSpeaker;
        [SerializeField] public ClientSO soClient;
        [SerializeField] private CustomerSignal customerSignal;
        private NPCConversation conversation;
        private CustomerState state = CustomerState.Waiting;
        
        
        
        [Header("Eyes")]
        [SerializeField] Texture2D[] eyeTex;
        [SerializeField] Material eyeMat;

        [Header("Mouth")]
        [SerializeField] Texture2D[] mouthTex;
        [SerializeField] Material mouthMat;

        [Header("Icon")]
        [SerializeField] Texture2D[] iconTex;
        [SerializeField] Material iconMat;
        
        [Header("Refs Face")]
        [SerializeField] private SkinnedMeshRenderer eyeMesh;
        [SerializeField] private SkinnedMeshRenderer mouthMesh;
        [SerializeField] private MeshRenderer iconMesh;
        
        private Animator animator;
        
        private enum CustomerState
        {
            Waiting,
            Ordered,
            Served
        }
        
        private void Awake()
        {
            animator = GetComponent<Animator>();
            conversation = GetComponent<NPCConversation>();

            if (eyeMesh != null && eyeMat != null)
            {
                eyeMat = new Material(eyeMat);
                eyeMesh.material = eyeMat;
            }

            if (mouthMesh != null && mouthMat != null)
            {
                mouthMat = new Material(mouthMat);
                mouthMesh.material = mouthMat;
            }

            if (iconMesh != null && iconMat != null)
            {
                iconMat = new Material(iconMat);
                iconMesh.material = iconMat;
            }
        }

        private void Start()
        {
            SetExpression(1);
            Invoke(nameof(SetCritic),0.01f);
        }

        private void SetCritic()
        {
            if (soClient.isCritic)
            {
                GameManager.Player.critics.Add(this);
                customerSignal.SetSignal(-1);
            }
        }

        public void Interact(GameObject interactableObject)
        {
            ConversationManager.Instance.StartConversation(conversation);
            PlayerInputs.SetCursor(true);
            GameManager.Player.SetMoveActive(false);
            GameManager.Player.SetCamera(cinemachineVirtualCamera);
            GameManager.Player.SetPositionAndRotation(playerTransform.position, playerTransform.rotation);
            GameManager.Canvas.InvSlotUI.gameObject.SetActive(false);
            if (state == CustomerState.Ordered) ConversationManager.Instance.SetBool("Requested", true);
            if (state == CustomerState.Served) ConversationManager.Instance.SetBool("Served", true);
        }

        public void LeaveInteraction()
        {
            PlayerInputs.SetCursor(false);
            GameManager.Player.SetMoveActive(true);
            GameManager.Player.SetThirdPersonCamera();
            GameManager.Canvas.InvSlotUI.gameObject.SetActive(false);
            GameManager.Canvas.InvManager.ForceInventory(false);
        }

        public void SetCriticSignal()
        {
            if (state == CustomerState.Waiting)
            {
                customerSignal.SetSignal(0);
            }
        }

        public void EnableInteract()
        {
            
        }

        public void DisableInteract()
        {
            
        }

        public void Speak(string text)
        {
            SpeakerManager.Speak(text, npcSpeaker);
        }

        public void ShowSlot()
        {
            GameManager.Canvas.InvManager.ForceInventory(true);
            GameManager.Canvas.InvSlotUI.gameObject.SetActive(true);
            
            InvSystem invPlayer = GameManager.Player.Inventory;
            InvSystem invPlayer2 = GameManager.Canvas.InvSlotUI.InvView.InventorySystem;
            invPlayer.otherInvVinc = invPlayer2;
            invPlayer2.otherInvVinc = invPlayer;
        }

        public void SetRequested()
        {
            state = CustomerState.Ordered;
            customerSignal.SetSignal(1);
            PlatesOrdered.AddCustomer(this);
            animator.SetTrigger("Order");
        }
        
        public void SetExpression(int index)
        {
            if (eyeMat != null && eyeTex != null && index >= 0 && index < eyeTex.Length)
                eyeMat.SetTexture("_BaseMap", eyeTex[index]);

            if (mouthMat != null && mouthTex != null && index >= 0 && index < mouthTex.Length)
                mouthMat.SetTexture("_BaseMap", mouthTex[index]);

            if (iconMat != null && iconTex != null && index >= 0 && index < iconTex.Length)
                iconMat.SetTexture("_BaseMap", iconTex[index]);
        }

        public void SetCriticScore()
        {
            ConversationManager.Instance.SetInt("Score", GameManager.Player.GetScore());
        }

        public void TestPlate()
        {
            var itemTested = GameManager.Canvas.InvSystem.Items[0];
            if (!itemTested.IsEmpty && soClient.requestedSoPlate == itemTested.SoItem)
            {
                ConversationManager.Instance.SetInt("Quality", itemTested.Rating);
                if (itemTested.Rating >= 3)
                {
                    customerSignal.SetSignal(-1);
                    state = CustomerState.Served;
                    PlatesOrdered.RemoveCustomer(this);
                    GameManager.Player.AddScore(!soClient.isCritic ? 1 : 10);
                    if (soClient.isCritic) GameManager.Novas.TryAward(soClient);
                    animator.SetBool("IsCorrect", true);
                }
                else
                {
                    PlatesOrdered.UpdateCustomerOrder(this);
                    animator.SetBool("IsCorrect", false);
                }
            }
            else
            {
                ConversationManager.Instance.SetInt("Quality", -1);
                PlatesOrdered.UpdateCustomerOrder(this);
                customerSignal.SetSignal(1);
                animator.SetBool("IsCorrect", false);
            }
            GameManager.Canvas.InvSystem.ClearSlot(0);
            GameManager.Canvas.InvSlotUI.gameObject.SetActive(false);
            GameManager.Canvas.InvManager.ForceInventory(false);
            animator.SetTrigger("React");
            
            InvSystem invPlayer = GameManager.Player.Inventory;
            InvSystem invPlayer2 = GameManager.Canvas.InvSlotUI.InvView.InventorySystem;
            invPlayer.otherInvVinc = null;
            invPlayer2.otherInvVinc = null;
        }

        public Transform InteractionPoint => transform;
    }
}