using System.Collections.Generic;

namespace Islebound.Core.World
{
    /// <summary>The five hand-authored biome families from the GDD.</summary>
    public enum Biome
    {
        CoastalBeach = 0,
        DenseJungle,
        VolcanicRidge,
        CliffsideCavern,
        AncientRuins,
        OpenOcean
    }

    /// <summary>
    /// Per-biome hazard multipliers ("Dynamic Biome Hazard Multipliers" in the GDD).
    ///
    /// Design note: the GDD prose mentions heat and thirst decay, but the authoritative data
    /// spec carries only health/hunger/stamina. Heat and thirst are therefore folded into the
    /// three shipped vitals — a hot biome burns food reserves faster (<see cref="HungerDecayMultiplier"/>),
    /// taxes recovery (<see cref="StaminaRegenMultiplier"/>) and chips health when the player is
    /// unprotected (<see cref="UnprotectedHealthDrainPerSecond"/>). Adding a fourth vital later is
    /// a matter of extending this table plus <c>Vitals</c>.
    /// </summary>
    public sealed class BiomeProfile
    {
        public BiomeProfile(
            Biome biome,
            float hungerDecayMultiplier,
            float staminaDrainMultiplier,
            float staminaRegenMultiplier,
            float unprotectedHealthDrainPerSecond,
            bool requiresLight)
        {
            Biome = biome;
            HungerDecayMultiplier = hungerDecayMultiplier;
            StaminaDrainMultiplier = staminaDrainMultiplier;
            StaminaRegenMultiplier = staminaRegenMultiplier;
            UnprotectedHealthDrainPerSecond = unprotectedHealthDrainPerSecond;
            RequiresLight = requiresLight;
        }

        public Biome Biome { get; private set; }

        public float HungerDecayMultiplier { get; private set; }

        public float StaminaDrainMultiplier { get; private set; }

        public float StaminaRegenMultiplier { get; private set; }

        /// <summary>Health lost per second while the biome hazard is unmitigated by gear or buffs.</summary>
        public float UnprotectedHealthDrainPerSecond { get; private set; }

        /// <summary>Caverns need a light source; without one the hazard drain applies.</summary>
        public bool RequiresLight { get; private set; }
    }

    /// <summary>Lookup table for <see cref="BiomeProfile"/>. Swap the instance to retune from data.</summary>
    public static class BiomeTable
    {
        private static readonly Dictionary<Biome, BiomeProfile> Profiles =
            new Dictionary<Biome, BiomeProfile>
            {
                { Biome.CoastalBeach,    new BiomeProfile(Biome.CoastalBeach,    1.00f, 1.00f, 1.00f, 0f,    false) },
                { Biome.DenseJungle,     new BiomeProfile(Biome.DenseJungle,     1.15f, 1.10f, 0.95f, 0f,    false) },
                { Biome.VolcanicRidge,   new BiomeProfile(Biome.VolcanicRidge,   1.60f, 1.35f, 0.60f, 0.80f, false) },
                { Biome.CliffsideCavern, new BiomeProfile(Biome.CliffsideCavern, 1.20f, 1.05f, 0.80f, 0.45f, true)  },
                { Biome.AncientRuins,    new BiomeProfile(Biome.AncientRuins,    1.05f, 1.00f, 1.00f, 0f,    false) },
                { Biome.OpenOcean,       new BiomeProfile(Biome.OpenOcean,       1.10f, 1.00f, 1.00f, 0f,    false) }
            };

        public static BiomeProfile Get(Biome biome)
        {
            BiomeProfile profile;
            return Profiles.TryGetValue(biome, out profile) ? profile : Profiles[Biome.CoastalBeach];
        }
    }
}
