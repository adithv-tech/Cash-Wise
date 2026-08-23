using System.Collections.Generic;
using Islebound.Core.Data;
using Islebound.Core.Factions;
using Islebound.Core.Maths;
using Islebound.Core.Survival;
using Islebound.Core.World;

namespace Islebound.Core.Interaction
{
    /// <summary>Broad category, used for prompt iconography and interaction filtering.</summary>
    public enum InteractionKind
    {
        Generic = 0,
        ResourceNode,
        Npc,
        Container,
        BuildSocket,
        Waystone
    }

    /// <summary>Why an interaction did not happen, so the UI can say something useful.</summary>
    public enum InteractionFailure
    {
        None = 0,
        Unavailable,
        OutOfRange,
        MissingTool,
        MissingItem,
        InsufficientStamina,
        InsufficientReputation,
        InventoryFull,
        Depleted
    }

    /// <summary>
    /// Everything an interaction is allowed to touch. Passing one context object rather than a
    /// pile of parameters means adding a new system later (quests, journals) does not change the
    /// interface every interactable implements.
    /// </summary>
    public sealed class InteractionContext
    {
        public InteractionContext(
            PlayerState player, Vitals vitals, IslandWorld world, FactionRegistry factions)
        {
            Player = player;
            Vitals = vitals;
            World = world;
            Factions = factions;
        }

        public PlayerState Player { get; private set; }

        public Vitals Vitals { get; private set; }

        public IslandWorld World { get; private set; }

        public FactionRegistry Factions { get; private set; }

        /// <summary>Where the interacting player is standing this frame.</summary>
        public Vec3 PlayerPosition { get; set; }

        /// <summary>Horizontal facing, used to pick the interactable the player is looking at.</summary>
        public Vec3 PlayerForward { get; set; }

        /// <summary>Id of the tool in hand, or null when empty-handed.</summary>
        public string EquippedToolId { get; set; }

        /// <summary>Tier of the equipped tool; resource nodes gate on it.</summary>
        public int EquippedToolTier { get; set; }

        /// <summary>Seconds since the last interaction tick, for held interactions.</summary>
        public float DeltaSeconds { get; set; }
    }

    /// <summary>The label the world-space prompt renders, plus whether the action is currently legal.</summary>
    public struct InteractionPrompt
    {
        public string Verb;
        public string Subject;
        public bool IsEnabled;

        /// <summary>Populated when <see cref="IsEnabled"/> is false, e.g. "Needs a stone axe".</summary>
        public string DisabledReason;

        public static InteractionPrompt Enabled(string verb, string subject)
        {
            InteractionPrompt prompt = new InteractionPrompt();
            prompt.Verb = verb;
            prompt.Subject = subject;
            prompt.IsEnabled = true;
            return prompt;
        }

        public static InteractionPrompt Disabled(string verb, string subject, string reason)
        {
            InteractionPrompt prompt = new InteractionPrompt();
            prompt.Verb = verb;
            prompt.Subject = subject;
            prompt.IsEnabled = false;
            prompt.DisabledReason = reason;
            return prompt;
        }
    }

    /// <summary>Outcome of one interaction, for UI feedback, audio, and quest listeners.</summary>
    public struct InteractionResult
    {
        public bool Success;
        public InteractionFailure Failure;
        public string Message;

        /// <summary>Items actually placed in the player's inventory.</summary>
        public IReadOnlyList<ItemStack> ItemsGranted;

        /// <summary>Items that did not fit and should be spawned as world drops.</summary>
        public IReadOnlyList<ItemStack> ItemsOverflowed;

        /// <summary>True while a held interaction (chopping, mining) still has work left.</summary>
        public bool InProgress;

        /// <summary>0-1 completion of a held interaction, for the radial progress ring.</summary>
        public float Progress;

        public static InteractionResult Ok(string message)
        {
            InteractionResult result = new InteractionResult();
            result.Success = true;
            result.Message = message;
            result.ItemsGranted = Empty;
            result.ItemsOverflowed = Empty;
            return result;
        }

        public static InteractionResult Failed(InteractionFailure failure, string message)
        {
            InteractionResult result = new InteractionResult();
            result.Success = false;
            result.Failure = failure;
            result.Message = message;
            result.ItemsGranted = Empty;
            result.ItemsOverflowed = Empty;
            return result;
        }

        public static InteractionResult Working(float progress)
        {
            InteractionResult result = new InteractionResult();
            result.Success = true;
            result.InProgress = true;
            result.Progress = MathUtil.Clamp01(progress);
            result.ItemsGranted = Empty;
            result.ItemsOverflowed = Empty;
            return result;
        }

        private static readonly ItemStack[] Empty = new ItemStack[0];
    }

    /// <summary>
    /// The universal interaction contract required by the GDD: resource nodes, NPCs, loot chests,
    /// and building sockets all implement it, so the player's interaction code has exactly one
    /// path regardless of what is being looked at.
    /// </summary>
    public interface IInteractable
    {
        /// <summary>Stable id, used by the save system to restore per-object state.</summary>
        string InteractableId { get; }

        InteractionKind Kind { get; }

        /// <summary>World position of the interaction point.</summary>
        Vec3 Position { get; }

        /// <summary>How close the player must be, in metres.</summary>
        float InteractionRange { get; }

        /// <summary>
        /// False hides the prompt entirely — a depleted node mid-respawn, a chest already looted,
        /// an NPC asleep. Distinct from a prompt that shows but is disabled, which teaches the
        /// player what they are missing.
        /// </summary>
        bool IsAvailable(InteractionContext context);

        InteractionPrompt GetPrompt(InteractionContext context);

        InteractionResult Interact(InteractionContext context);
    }
}
