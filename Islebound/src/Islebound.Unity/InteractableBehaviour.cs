using Islebound.Core.Interaction;
using UnityEngine;

namespace Islebound.Unity
{
    /// <summary>
    /// Base component that registers a core <see cref="IInteractable"/> with the session's
    /// resolver for as long as the object is enabled, and keeps its position in sync.
    ///
    /// Subclasses build the interactable in <see cref="CreateInteractable"/>; nothing else in the
    /// engine layer needs to know which kind it is, because the resolver only ever sees the
    /// interface.
    /// </summary>
    public abstract class InteractableBehaviour : MonoBehaviour
    {
        [SerializeField] private IsleboundPawn pawn;

        private IInteractable interactable;

        /// <summary>The core object this component owns.</summary>
        public IInteractable Interactable { get { return interactable; } }

        protected abstract IInteractable CreateInteractable();

        /// <summary>Pushes the transform position into the core object. Override for movers.</summary>
        protected virtual void SyncPosition()
        {
            ResourceNode node = interactable as ResourceNode;
            if (node != null) { node.Position = transform.position.ToCore(); return; }

            LootChest chest = interactable as LootChest;
            if (chest != null) { chest.Position = transform.position.ToCore(); return; }

            IslanderNpc npc = interactable as IslanderNpc;
            if (npc != null) { npc.Position = transform.position.ToCore(); return; }

            WaystoneMonolith waystone = interactable as WaystoneMonolith;
            if (waystone != null) { waystone.Position = transform.position.ToCore(); return; }

            BuildSocket socket = interactable as BuildSocket;
            if (socket != null) { socket.Position = transform.position.ToCore(); }
        }

        protected virtual void Awake()
        {
            if (pawn == null)
            {
                pawn = FindObjectOfType<IsleboundPawn>();
            }

            interactable = CreateInteractable();
            SyncPosition();
        }

        protected virtual void OnEnable()
        {
            if (pawn != null && interactable != null)
            {
                pawn.Session.Interactables.Register(interactable);
            }
        }

        protected virtual void OnDisable()
        {
            if (pawn != null && interactable != null)
            {
                pawn.Session.Interactables.Unregister(interactable);
            }
        }
    }

    /// <summary>Authoring component for a harvestable node.</summary>
    public sealed class ResourceNodeBehaviour : InteractableBehaviour
    {
        [SerializeField] private string nodeId = "node";
        [SerializeField] private string displayName = "Palm";
        [SerializeField] private string harvestVerb = "Chop";
        [SerializeField] private int totalHits = 5;
        [SerializeField] private int requiredToolTier;
        [SerializeField] private float staminaPerHit = 8f;
        [SerializeField] private float respawnSeconds = 300f;
        [SerializeField] private string yieldItemId = "wood";
        [SerializeField] private int yieldMin = 2;
        [SerializeField] private int yieldMax = 3;

        protected override IInteractable CreateInteractable()
        {
            ResourceNode node = new ResourceNode(nodeId, displayName, totalHits);
            node.HarvestVerb = harvestVerb;
            node.RequiredToolTier = requiredToolTier;
            node.StaminaPerHit = staminaPerHit;
            node.RespawnSeconds = respawnSeconds;
            node.WithYield(ResourceYield.Always(yieldItemId, yieldMin, yieldMax));
            return node;
        }
    }
}
