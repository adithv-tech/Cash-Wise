using System;
using System.Collections.Generic;
using Islebound.Core.Data;

namespace Islebound.Core.Factions
{
    /// <summary>
    /// Owns every faction's definition and live standing, and is the single place reputation
    /// changes. Tier unlocks are applied here rather than at the call site so a quest reward,
    /// a trade, and a gift all funnel through the same rules.
    /// </summary>
    public sealed class FactionRegistry
    {
        private readonly Dictionary<string, FactionDefinition> definitions =
            new Dictionary<string, FactionDefinition>(StringComparer.Ordinal);

        private readonly Dictionary<string, FactionState> states =
            new Dictionary<string, FactionState>(StringComparer.Ordinal);

        /// <summary>Raised on every reputation change, including ones that do not advance a tier.</summary>
        public event Action<ReputationChange> ReputationChanged;

        public IEnumerable<FactionState> States { get { return states.Values; } }

        public void Register(FactionDefinition definition)
        {
            if (definition == null || string.IsNullOrEmpty(definition.FactionId))
            {
                return;
            }

            definitions[definition.FactionId] = definition;

            if (!states.ContainsKey(definition.FactionId))
            {
                states[definition.FactionId] = new FactionState(definition.FactionId);
            }
        }

        public FactionDefinition GetDefinition(string factionId)
        {
            FactionDefinition definition;
            return definitions.TryGetValue(factionId, out definition) ? definition : null;
        }

        public FactionState GetState(string factionId)
        {
            FactionState state;
            return states.TryGetValue(factionId, out state) ? state : null;
        }

        /// <summary>Fetches the standing, creating a zero-reputation entry if the faction is new.</summary>
        public FactionState GetOrCreateState(string factionId)
        {
            if (string.IsNullOrEmpty(factionId))
            {
                return null;
            }

            FactionState state;
            if (!states.TryGetValue(factionId, out state))
            {
                state = new FactionState(factionId);
                states[factionId] = state;
            }

            return state;
        }

        public float GetReputation(string factionId)
        {
            FactionState state = GetState(factionId);
            return state == null ? 0f : state.Reputation;
        }

        /// <summary>
        /// Applies a reputation delta and grants anything the new score unlocks.
        /// When <paramref name="player"/> is supplied, tier blueprints are copied onto the player
        /// so the build menu and the faction ledger cannot drift apart.
        /// </summary>
        public ReputationChange AddReputation(string factionId, float delta, PlayerState player)
        {
            FactionState state = GetOrCreateState(factionId);

            ReputationChange change = new ReputationChange();
            change.FactionId = factionId;
            change.NewlyUnlockedTrades = new string[0];
            change.NewlyUnlockedBlueprints = new string[0];

            if (state == null)
            {
                return change;
            }

            change.PreviousReputation = state.Reputation;
            state.Reputation += delta;
            change.NewReputation = state.Reputation;
            change.NewTierId = state.CurrentTierId;

            ApplyUnlocks(state, player, ref change);

            if (ReputationChanged != null)
            {
                ReputationChanged(change);
            }

            return change;
        }

        public ReputationChange AddReputation(string factionId, float delta)
        {
            return AddReputation(factionId, delta, null);
        }

        /// <summary>
        /// Re-applies every tier the current score qualifies for. Called after loading a save so
        /// unlocks are rebuilt from reputation rather than trusted blindly from the file, which
        /// keeps old saves valid when designers retune the ladder.
        /// </summary>
        public void RevalidateUnlocks(PlayerState player)
        {
            foreach (FactionState state in states.Values)
            {
                ReputationChange ignored = new ReputationChange();
                ignored.FactionId = state.FactionId;
                ignored.NewlyUnlockedTrades = new string[0];
                ignored.NewlyUnlockedBlueprints = new string[0];
                ApplyUnlocks(state, player, ref ignored);
            }
        }

        private void ApplyUnlocks(FactionState state, PlayerState player, ref ReputationChange change)
        {
            FactionDefinition definition = GetDefinition(state.FactionId);
            if (definition == null)
            {
                return;
            }

            List<string> newTrades = new List<string>();
            List<string> newBlueprints = new List<string>();
            string highestTierId = state.CurrentTierId;

            // Grant every tier at or below the current score, not just the newest one, so a large
            // one-shot reward (a main-quest turn-in) cannot skip past intermediate unlocks.
            IReadOnlyList<FactionTier> tiers = definition.Tiers;
            for (int i = 0; i < tiers.Count; i++)
            {
                FactionTier tier = tiers[i];
                if (state.Reputation < tier.MinimumReputation)
                {
                    continue;
                }

                highestTierId = tier.TierId;

                for (int t = 0; t < tier.Trades.Length; t++)
                {
                    if (state.GrantTrade(tier.Trades[t]))
                    {
                        newTrades.Add(tier.Trades[t]);
                    }
                }

                for (int b = 0; b < tier.Blueprints.Length; b++)
                {
                    if (state.GrantBlueprint(tier.Blueprints[b]))
                    {
                        newBlueprints.Add(tier.Blueprints[b]);
                    }

                    if (player != null)
                    {
                        player.UnlockBlueprint(tier.Blueprints[b]);
                    }
                }

                for (int s = 0; s < tier.NpcSkills.Length; s++)
                {
                    state.GrantNpcSkill(tier.NpcSkills[s]);
                }
            }

            change.TierAdvanced = !string.Equals(highestTierId, state.CurrentTierId, StringComparison.Ordinal);
            state.CurrentTierId = highestTierId;
            change.NewTierId = highestTierId;
            change.NewlyUnlockedTrades = newTrades;
            change.NewlyUnlockedBlueprints = newBlueprints;
        }
    }
}
