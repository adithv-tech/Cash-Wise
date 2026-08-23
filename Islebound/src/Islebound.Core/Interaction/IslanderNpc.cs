using System.Collections.Generic;
using Islebound.Core.Data;
using Islebound.Core.Factions;
using Islebound.Core.Maths;
using Islebound.Core.Npc;

namespace Islebound.Core.Interaction
{
    /// <summary>A goods-for-goods exchange, gated on the faction trade tier it belongs to.</summary>
    public sealed class TradeOffer
    {
        public TradeOffer(string tradeId, string wantedItemId, int wantedQuantity,
            string offeredItemId, int offeredQuantity)
        {
            TradeId = tradeId;
            WantedItemId = wantedItemId;
            WantedQuantity = wantedQuantity;
            OfferedItemId = offeredItemId;
            OfferedQuantity = offeredQuantity;
            ReputationReward = 2f;
        }

        public string TradeId { get; private set; }
        public string WantedItemId { get; private set; }
        public int WantedQuantity { get; private set; }
        public string OfferedItemId { get; private set; }
        public int OfferedQuantity { get; private set; }
        public float ReputationReward { get; set; }
    }

    /// <summary>A fetch-style task. Completing it is the main reputation lever.</summary>
    public sealed class NpcQuest
    {
        public NpcQuest(string questId, string requiredItemId, int requiredQuantity, float reputationReward)
        {
            QuestId = questId;
            RequiredItemId = requiredItemId;
            RequiredQuantity = requiredQuantity;
            ReputationReward = reputationReward;
        }

        public string QuestId { get; private set; }
        public string RequiredItemId { get; private set; }
        public int RequiredQuantity { get; private set; }
        public float ReputationReward { get; private set; }

        /// <summary>Blueprint handed over on completion, if any.</summary>
        public string RewardBlueprintId { get; set; }

        public string RewardItemId { get; set; }
        public int RewardItemQuantity { get; set; }
        public bool IsComplete { get; set; }
    }

    /// <summary>
    /// An islander: quest giver, trader, and recruitment target in one.
    ///
    /// Interaction resolves in priority order — a quest ready to turn in beats a trade, and a
    /// trade beats small talk — so a single button never leaves the player wondering which of
    /// three things just happened.
    /// </summary>
    public sealed class IslanderNpc : IInteractable
    {
        private readonly List<TradeOffer> offers = new List<TradeOffer>();

        public IslanderNpc(string interactableId, string displayName, string factionId)
        {
            InteractableId = interactableId;
            DisplayName = displayName;
            FactionId = factionId;
            InteractionRange = 3f;
            RecruitmentReputation = 60f;
            GreetingReputationGain = 0.5f;
        }

        public string InteractableId { get; private set; }

        public InteractionKind Kind { get { return InteractionKind.Npc; } }

        public string DisplayName { get; set; }

        public string FactionId { get; private set; }

        public Vec3 Position { get; set; }

        public float InteractionRange { get; set; }

        /// <summary>Active task, or null when the NPC has nothing to ask for.</summary>
        public NpcQuest ActiveQuest { get; set; }

        public IReadOnlyList<TradeOffer> Offers { get { return offers; } }

        /// <summary>Faction reputation at which this islander will move to the player's village.</summary>
        public float RecruitmentReputation { get; set; }

        public bool IsRecruited { get; private set; }

        /// <summary>Schedule graph followed once recruited (Work → Socialize → Sleep).</summary>
        public ScheduleGraph Schedule { get; set; }

        /// <summary>Small reputation gain the first time the player says hello each day.</summary>
        public float GreetingReputationGain { get; set; }

        /// <summary>Day number of the last greeting, so the daily bonus cannot be farmed.</summary>
        public int LastGreetedDay { get; private set; }

        public IslanderNpc WithOffer(TradeOffer offer)
        {
            if (offer != null)
            {
                offers.Add(offer);
            }

            return this;
        }

        public bool IsAvailable(InteractionContext context)
        {
            // Recruited villagers keep to their schedule; do not prompt while they are asleep.
            if (IsRecruited && Schedule != null && context.World != null)
            {
                return Schedule.ActivityAt(context.World.TimeOfDay) != ScheduleActivity.Sleep;
            }

            return true;
        }

        public InteractionPrompt GetPrompt(InteractionContext context)
        {
            if (CanTurnInQuest(context))
            {
                return InteractionPrompt.Enabled("Hand over", DisplayName);
            }

            if (FindAffordableTrade(context) != null)
            {
                return InteractionPrompt.Enabled("Trade with", DisplayName);
            }

            return InteractionPrompt.Enabled("Talk to", DisplayName);
        }

        public InteractionResult Interact(InteractionContext context)
        {
            if (CanTurnInQuest(context))
            {
                return CompleteQuest(context);
            }

            TradeOffer trade = FindAffordableTrade(context);
            if (trade != null)
            {
                return ExecuteTrade(context, trade);
            }

            return Greet(context);
        }

        /// <summary>Moves the islander into the player's settlement once trust is high enough.</summary>
        public bool TryRecruit(InteractionContext context)
        {
            if (IsRecruited || context.Factions == null)
            {
                return false;
            }

            if (context.Factions.GetReputation(FactionId) < RecruitmentReputation)
            {
                return false;
            }

            IsRecruited = true;
            return true;
        }

        /// <summary>Restores saved NPC progress.</summary>
        public void Restore(bool isRecruited, int lastGreetedDay, bool questComplete)
        {
            IsRecruited = isRecruited;
            LastGreetedDay = lastGreetedDay;

            if (ActiveQuest != null)
            {
                ActiveQuest.IsComplete = questComplete;
            }
        }

        private bool CanTurnInQuest(InteractionContext context)
        {
            return ActiveQuest != null
                && !ActiveQuest.IsComplete
                && context.Player != null
                && context.Player.Inventory.Has(ActiveQuest.RequiredItemId, ActiveQuest.RequiredQuantity);
        }

        private InteractionResult CompleteQuest(InteractionContext context)
        {
            NpcQuest quest = ActiveQuest;

            if (!context.Player.Inventory.Remove(quest.RequiredItemId, quest.RequiredQuantity))
            {
                return InteractionResult.Failed(
                    InteractionFailure.MissingItem, "You are still short of what was asked for.");
            }

            quest.IsComplete = true;

            List<ItemStack> granted = new List<ItemStack>();
            List<ItemStack> overflowed = new List<ItemStack>();

            if (!string.IsNullOrEmpty(quest.RewardItemId) && quest.RewardItemQuantity > 0)
            {
                int leftover = context.Player.Inventory.Add(quest.RewardItemId, quest.RewardItemQuantity);
                int stored = quest.RewardItemQuantity - leftover;

                if (stored > 0) { granted.Add(new ItemStack(quest.RewardItemId, stored)); }
                if (leftover > 0) { overflowed.Add(new ItemStack(quest.RewardItemId, leftover)); }
            }

            if (!string.IsNullOrEmpty(quest.RewardBlueprintId))
            {
                context.Player.UnlockBlueprint(quest.RewardBlueprintId);
            }

            if (context.Factions != null)
            {
                context.Factions.AddReputation(FactionId, quest.ReputationReward, context.Player);
                TryRecruit(context);
            }

            InteractionResult result = InteractionResult.Ok(DisplayName + " is grateful.");
            result.ItemsGranted = granted;
            result.ItemsOverflowed = overflowed;
            return result;
        }

        private TradeOffer FindAffordableTrade(InteractionContext context)
        {
            if (context.Player == null || context.Factions == null)
            {
                return null;
            }

            FactionState faction = context.Factions.GetState(FactionId);

            for (int i = 0; i < offers.Count; i++)
            {
                TradeOffer offer = offers[i];

                // The trade must be unlocked by the faction's reputation tier and affordable.
                if (faction == null || !faction.HasTrade(offer.TradeId))
                {
                    continue;
                }

                if (context.Player.Inventory.Has(offer.WantedItemId, offer.WantedQuantity))
                {
                    return offer;
                }
            }

            return null;
        }

        private InteractionResult ExecuteTrade(InteractionContext context, TradeOffer offer)
        {
            if (!context.Player.Inventory.Remove(offer.WantedItemId, offer.WantedQuantity))
            {
                return InteractionResult.Failed(
                    InteractionFailure.MissingItem, "You do not have enough to trade.");
            }

            List<ItemStack> granted = new List<ItemStack>();
            List<ItemStack> overflowed = new List<ItemStack>();

            int leftover = context.Player.Inventory.Add(offer.OfferedItemId, offer.OfferedQuantity);
            int stored = offer.OfferedQuantity - leftover;

            if (stored > 0) { granted.Add(new ItemStack(offer.OfferedItemId, stored)); }
            if (leftover > 0) { overflowed.Add(new ItemStack(offer.OfferedItemId, leftover)); }

            if (context.Factions != null)
            {
                context.Factions.AddReputation(FactionId, offer.ReputationReward, context.Player);
                TryRecruit(context);
            }

            InteractionResult result = InteractionResult.Ok("Traded with " + DisplayName + ".");
            result.ItemsGranted = granted;
            result.ItemsOverflowed = overflowed;
            return result;
        }

        private InteractionResult Greet(InteractionContext context)
        {
            int today = context.World == null ? 1 : context.World.Clock.DayNumber;

            // The daily cap is what stops reputation being ground out by mashing the talk button.
            if (today != LastGreetedDay && context.Factions != null)
            {
                LastGreetedDay = today;
                context.Factions.AddReputation(FactionId, GreetingReputationGain, context.Player);
                TryRecruit(context);
                return InteractionResult.Ok(DisplayName + " greets you warmly.");
            }

            return InteractionResult.Ok(DisplayName + " nods at you.");
        }
    }
}
