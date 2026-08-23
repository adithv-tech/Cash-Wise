using System;
using System.Collections.Generic;
using Islebound.Core.Data;

namespace Islebound.Core.Progression
{
    /// <summary>Canonical relic ids. Strings, not an enum, so DLC relics need no core change.</summary>
    public static class RelicIds
    {
        /// <summary>Relic 1 — upgrades glide distance and summons localized wind bursts.</summary>
        public const string WindHarness = "relic_wind_harness";

        /// <summary>Relic 2 — limited underwater breathing and faster swimming.</summary>
        public const string TideStone = "relic_tide_stone";

        /// <summary>Relic 3 — activates ruin monoliths for archipelago-wide fast travel.</summary>
        public const string WaystoneCore = "relic_waystone_core";
    }

    /// <summary>Authored description of a relic and the numbers it changes.</summary>
    public sealed class RelicDefinition
    {
        public RelicDefinition(string relicId, string displayName, string description)
        {
            RelicId = relicId;
            DisplayName = displayName;
            Description = description;
            GlideDescentMultiplier = 1f;
            GlideSpeedMultiplier = 1f;
            SwimSpeedMultiplier = 1f;
            BonusBreathSeconds = 0f;
        }

        public string RelicId { get; private set; }

        public string DisplayName { get; private set; }

        public string Description { get; private set; }

        /// <summary>Below 1 means a flatter glide, i.e. more distance per metre of altitude.</summary>
        public float GlideDescentMultiplier { get; set; }

        public float GlideSpeedMultiplier { get; set; }

        public float SwimSpeedMultiplier { get; set; }

        /// <summary>Extra seconds of underwater breathing.</summary>
        public float BonusBreathSeconds { get; set; }

        /// <summary>Grants the localized wind-burst ability.</summary>
        public bool GrantsWindBurst { get; set; }

        /// <summary>Allows waystone monoliths to be attuned and used for fast travel.</summary>
        public bool GrantsFastTravel { get; set; }
    }

    /// <summary>The three shipped relics, matching the GDD progression table.</summary>
    public static class RelicTable
    {
        private static readonly Dictionary<string, RelicDefinition> Definitions = Build();

        public static IEnumerable<RelicDefinition> All { get { return Definitions.Values; } }

        public static RelicDefinition Get(string relicId)
        {
            RelicDefinition definition;
            return relicId != null && Definitions.TryGetValue(relicId, out definition) ? definition : null;
        }

        private static Dictionary<string, RelicDefinition> Build()
        {
            Dictionary<string, RelicDefinition> map =
                new Dictionary<string, RelicDefinition>(StringComparer.Ordinal);

            RelicDefinition wind = new RelicDefinition(
                RelicIds.WindHarness,
                "Wind Harness",
                "The updraft remembers the shape of old wings.");
            wind.GlideDescentMultiplier = 0.55f;
            wind.GlideSpeedMultiplier = 1.2f;
            wind.GrantsWindBurst = true;
            map[wind.RelicId] = wind;

            RelicDefinition tide = new RelicDefinition(
                RelicIds.TideStone,
                "Tide Stone",
                "Salt water fills the lungs and does not drown them.");
            tide.BonusBreathSeconds = 45f;
            tide.SwimSpeedMultiplier = 1.6f;
            map[tide.RelicId] = tide;

            RelicDefinition waystone = new RelicDefinition(
                RelicIds.WaystoneCore,
                "Waystone Core",
                "Every monolith is a door once the core is seated.");
            waystone.GrantsFastTravel = true;
            map[waystone.RelicId] = waystone;

            return map;
        }
    }

    /// <summary>
    /// Collapses the player's unlocked relics and equipped gear into the handful of numbers the
    /// locomotion states read. Rebuilt whenever a relic is claimed or gear changes, so the states
    /// never walk a list mid-frame.
    /// </summary>
    public sealed class AbilityLoadout
    {
        /// <summary>Item that must be carried for the glider to deploy.</summary>
        public const string GliderItemId = "item_glider";

        private readonly PlayerState player;

        public AbilityLoadout(PlayerState player)
        {
            if (player == null)
            {
                throw new ArgumentNullException("player");
            }

            this.player = player;
            Refresh();
        }

        public bool CanGlide { get; private set; }

        public bool CanFastTravel { get; private set; }

        public bool CanWindBurst { get; private set; }

        public float GlideDescentMultiplier { get; private set; }

        public float GlideSpeedMultiplier { get; private set; }

        public float SwimSpeedMultiplier { get; private set; }

        public float BonusBreathSeconds { get; private set; }

        /// <summary>Recomputes every derived value. Cheap; call it on any relic or inventory change.</summary>
        public void Refresh()
        {
            GlideDescentMultiplier = 1f;
            GlideSpeedMultiplier = 1f;
            SwimSpeedMultiplier = 1f;
            BonusBreathSeconds = 0f;
            CanFastTravel = false;
            CanWindBurst = false;

            foreach (string relicId in player.UnlockedRelics)
            {
                RelicDefinition definition = RelicTable.Get(relicId);
                if (definition == null)
                {
                    continue;
                }

                GlideDescentMultiplier *= definition.GlideDescentMultiplier;
                GlideSpeedMultiplier *= definition.GlideSpeedMultiplier;
                SwimSpeedMultiplier *= definition.SwimSpeedMultiplier;
                BonusBreathSeconds += definition.BonusBreathSeconds;
                CanFastTravel |= definition.GrantsFastTravel;
                CanWindBurst |= definition.GrantsWindBurst;
            }

            // The glider is a crafted item; relics only improve one the player already carries.
            CanGlide = player.Inventory.Has(GliderItemId, 1);
        }
    }
}
