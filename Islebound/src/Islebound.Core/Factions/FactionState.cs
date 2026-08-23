using System;
using System.Collections.Generic;
using Islebound.Core.Maths;

namespace Islebound.Core.Factions
{
    /// <summary>
    /// One reputation tier. Reaching <see cref="MinimumReputation"/> permanently grants the
    /// listed trade goods, blueprints, and recruitable NPC skills.
    /// </summary>
    public sealed class FactionTier
    {
        public FactionTier(
            string tierId,
            int minimumReputation,
            IEnumerable<string> trades,
            IEnumerable<string> blueprints,
            IEnumerable<string> npcSkills)
        {
            TierId = tierId;
            MinimumReputation = minimumReputation;
            Trades = ToArray(trades);
            Blueprints = ToArray(blueprints);
            NpcSkills = ToArray(npcSkills);
        }

        public string TierId { get; private set; }

        public int MinimumReputation { get; private set; }

        public string[] Trades { get; private set; }

        public string[] Blueprints { get; private set; }

        public string[] NpcSkills { get; private set; }

        private static string[] ToArray(IEnumerable<string> source)
        {
            if (source == null)
            {
                return new string[0];
            }

            return new List<string>(source).ToArray();
        }
    }

    /// <summary>Static authored description of a faction and its reputation ladder.</summary>
    public sealed class FactionDefinition
    {
        private readonly List<FactionTier> tiers = new List<FactionTier>();

        public FactionDefinition(string factionId, string displayName)
        {
            FactionId = factionId;
            DisplayName = displayName;
        }

        public string FactionId { get; private set; }

        public string DisplayName { get; private set; }

        /// <summary>Tiers sorted ascending by threshold.</summary>
        public IReadOnlyList<FactionTier> Tiers { get { return tiers; } }

        public FactionDefinition AddTier(FactionTier tier)
        {
            if (tier == null)
            {
                return this;
            }

            tiers.Add(tier);
            tiers.Sort((a, b) => a.MinimumReputation.CompareTo(b.MinimumReputation));
            return this;
        }

        /// <summary>Highest tier whose threshold the score has reached, or null below the first.</summary>
        public FactionTier TierFor(float reputation)
        {
            FactionTier best = null;
            for (int i = 0; i < tiers.Count; i++)
            {
                if (reputation >= tiers[i].MinimumReputation)
                {
                    best = tiers[i];
                }
            }

            return best;
        }
    }

    /// <summary>
    /// Live per-faction standing. Mirrors an entry of <c>IslandWorld.activeFactions</c>
    /// (factionID / reputationScore / unlockedTrades).
    /// </summary>
    public sealed class FactionState
    {
        public const float MinReputation = 0f;
        public const float MaxReputation = 100f;

        private readonly List<string> unlockedTrades = new List<string>();
        private readonly List<string> unlockedBlueprints = new List<string>();
        private readonly List<string> unlockedNpcSkills = new List<string>();
        private float reputation;

        public FactionState(string factionId) : this(factionId, 0f) { }

        public FactionState(string factionId, float reputation)
        {
            FactionId = factionId;
            this.reputation = MathUtil.Clamp(reputation, MinReputation, MaxReputation);
        }

        public string FactionId { get; private set; }

        public float Reputation
        {
            get { return reputation; }
            set { reputation = MathUtil.Clamp(value, MinReputation, MaxReputation); }
        }

        public IReadOnlyList<string> UnlockedTrades { get { return unlockedTrades; } }

        public IReadOnlyList<string> UnlockedBlueprints { get { return unlockedBlueprints; } }

        public IReadOnlyList<string> UnlockedNpcSkills { get { return unlockedNpcSkills; } }

        /// <summary>Id of the highest tier reached so far; null until the first is earned.</summary>
        public string CurrentTierId { get; internal set; }

        public bool HasTrade(string tradeId) { return unlockedTrades.Contains(tradeId); }

        internal bool GrantTrade(string tradeId) { return Grant(unlockedTrades, tradeId); }

        internal bool GrantBlueprint(string blueprintId) { return Grant(unlockedBlueprints, blueprintId); }

        internal bool GrantNpcSkill(string skillId) { return Grant(unlockedNpcSkills, skillId); }

        private static bool Grant(List<string> list, string id)
        {
            if (string.IsNullOrEmpty(id) || list.Contains(id))
            {
                return false;
            }

            list.Add(id);
            return true;
        }
    }

    /// <summary>Describes what a reputation change produced, for UI toasts and quest logic.</summary>
    public struct ReputationChange
    {
        public string FactionId;
        public float PreviousReputation;
        public float NewReputation;
        public bool TierAdvanced;
        public string NewTierId;
        public IReadOnlyList<string> NewlyUnlockedTrades;
        public IReadOnlyList<string> NewlyUnlockedBlueprints;

        public float Delta { get { return NewReputation - PreviousReputation; } }
    }
}
