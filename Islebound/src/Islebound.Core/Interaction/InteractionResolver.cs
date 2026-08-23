using System;
using System.Collections.Generic;
using Islebound.Core.Maths;

namespace Islebound.Core.Interaction
{
    /// <summary>
    /// Picks the one interactable the player means out of everything in reach.
    ///
    /// Scoring blends distance with view alignment, so standing between a tree and a chest and
    /// looking at the chest selects the chest even when the tree is marginally closer. This is
    /// the whole reason interaction focus lives in a system rather than on each object: only
    /// something that sees all the candidates can arbitrate between them.
    /// </summary>
    public sealed class InteractionResolver
    {
        private readonly Dictionary<string, IInteractable> registered =
            new Dictionary<string, IInteractable>(StringComparer.Ordinal);

        public InteractionResolver()
        {
            // Anything more than 60 degrees off-centre is not what the player is looking at.
            MinimumViewAlignment = 0.5f;
            AlignmentWeight = 3f;
        }

        /// <summary>Raised whenever the focused interactable changes, so the prompt can animate in.</summary>
        public event Action<IInteractable> FocusChanged;

        /// <summary>Currently focused interactable, or null when nothing is in reach.</summary>
        public IInteractable Focus { get; private set; }

        /// <summary>Dot-product floor between the player's facing and the direction to the object.</summary>
        public float MinimumViewAlignment { get; set; }

        /// <summary>How strongly alignment outweighs proximity when scoring candidates.</summary>
        public float AlignmentWeight { get; set; }

        public int Count { get { return registered.Count; } }

        public void Register(IInteractable interactable)
        {
            if (interactable != null && !string.IsNullOrEmpty(interactable.InteractableId))
            {
                registered[interactable.InteractableId] = interactable;
            }
        }

        public void Unregister(IInteractable interactable)
        {
            if (interactable != null)
            {
                registered.Remove(interactable.InteractableId);
            }
        }

        public IInteractable Get(string interactableId)
        {
            IInteractable interactable;
            return interactableId != null && registered.TryGetValue(interactableId, out interactable)
                ? interactable
                : null;
        }

        public IEnumerable<IInteractable> All { get { return registered.Values; } }

        /// <summary>Rescans for the best candidate. Call once per frame before reading <see cref="Focus"/>.</summary>
        public IInteractable UpdateFocus(InteractionContext context)
        {
            IInteractable best = null;
            float bestScore = float.MinValue;

            Vec3 forward = context.PlayerForward.Flat.Normalized;

            foreach (IInteractable candidate in registered.Values)
            {
                if (!candidate.IsAvailable(context))
                {
                    continue;
                }

                Vec3 toTarget = candidate.Position - context.PlayerPosition;
                float distance = toTarget.Magnitude;
                if (distance > candidate.InteractionRange)
                {
                    continue;
                }

                float alignment = 1f;
                if (forward.SqrMagnitude > MathUtil.Epsilon && distance > MathUtil.Epsilon)
                {
                    alignment = Vec3.Dot(forward, toTarget.Flat.Normalized);

                    // Something at arm's length is selectable even when off to the side.
                    bool withinGrabRange = distance < 1f;
                    if (alignment < MinimumViewAlignment && !withinGrabRange)
                    {
                        continue;
                    }
                }

                float proximity = 1f - MathUtil.Clamp01(distance / MathUtil.Max(0.01f, candidate.InteractionRange));
                float score = proximity + (alignment * AlignmentWeight);

                if (score > bestScore)
                {
                    bestScore = score;
                    best = candidate;
                }
            }

            if (!ReferenceEquals(best, Focus))
            {
                Focus = best;
                if (FocusChanged != null)
                {
                    FocusChanged(best);
                }
            }

            return Focus;
        }

        /// <summary>
        /// Interacts with the focused object, re-checking range first so a result can never be
        /// produced for something the player has already walked away from.
        /// </summary>
        public InteractionResult InteractWithFocus(InteractionContext context)
        {
            IInteractable target = Focus;
            if (target == null)
            {
                return InteractionResult.Failed(InteractionFailure.Unavailable, "Nothing to interact with.");
            }

            if (Vec3.Distance(target.Position, context.PlayerPosition) > target.InteractionRange)
            {
                return InteractionResult.Failed(InteractionFailure.OutOfRange, "Too far away.");
            }

            return target.Interact(context);
        }
    }
}
