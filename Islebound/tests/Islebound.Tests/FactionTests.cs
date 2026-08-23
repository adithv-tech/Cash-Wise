using Islebound.Core;
using Islebound.Core.Data;
using Islebound.Core.Factions;

namespace Islebound.Tests
{
    public static class FactionTests
    {
        public static void Run(TestRunner runner)
        {
            runner.Suite("Factions — reputation and unlocks");

            runner.Test("reputation is clamped to 0-100", () =>
            {
                FactionRegistry registry = Registry();

                registry.AddReputation("Islander_Coasts", 500f);
                Assert.Near(100f, registry.GetReputation("Islander_Coasts"), 0.01f, "capped at 100");

                registry.AddReputation("Islander_Coasts", -500f);
                Assert.Near(0f, registry.GetReputation("Islander_Coasts"), 0.01f, "floored at 0");
            });

            runner.Test("crossing a threshold unlocks that tier's trades", () =>
            {
                FactionRegistry registry = Registry();
                PlayerState player = new PlayerState();

                ReputationChange change = registry.AddReputation("Islander_Coasts", 30f, player);

                Assert.True(change.TierAdvanced, "a tier was reached");
                Assert.Equal("tier_1", change.NewTierId, "the first tier");
                Assert.True(
                    registry.GetState("Islander_Coasts").HasTrade("Tier1_Tools"), "the trade is open");
                Assert.True(player.HasBlueprint("bp_drying_rack"), "and the blueprint reached the player");
            });

            runner.Test("a large single reward grants every tier it passes", () =>
            {
                FactionRegistry registry = Registry();
                PlayerState player = new PlayerState();

                // Straight past tier 1 to tier 2 — the intermediate unlocks must not be skipped.
                registry.AddReputation("Islander_Coasts", 80f, player);

                FactionState state = registry.GetState("Islander_Coasts");
                Assert.True(state.HasTrade("Tier1_Tools"), "tier 1 trade granted");
                Assert.True(state.HasTrade("Tier2_Sails"), "tier 2 trade granted");
                Assert.Equal("tier_2", state.CurrentTierId, "sitting at tier 2");
            });

            runner.Test("unlocks are not revoked when reputation later falls", () =>
            {
                FactionRegistry registry = Registry();
                PlayerState player = new PlayerState();

                registry.AddReputation("Islander_Coasts", 70f, player);
                registry.AddReputation("Islander_Coasts", -70f, player);

                Assert.Near(0f, registry.GetReputation("Islander_Coasts"), 0.01f, "back to zero");
                Assert.True(
                    registry.GetState("Islander_Coasts").HasTrade("Tier1_Tools"),
                    "a learned trade stays learned");
            });

            runner.Test("every change raises the event, tier or not", () =>
            {
                FactionRegistry registry = Registry();
                int events = 0;
                registry.ReputationChanged += change => events++;

                registry.AddReputation("Islander_Coasts", 1f);
                registry.AddReputation("Islander_Coasts", 1f);

                Assert.Equal(2, events, "both changes announced");
            });

            runner.Test("revalidation rebuilds unlocks from the score alone", () =>
            {
                FactionRegistry registry = Registry();
                PlayerState player = new PlayerState();

                // Simulates a load where only the raw score survived.
                registry.GetOrCreateState("Islander_Coasts").Reputation = 90f;
                registry.RevalidateUnlocks(player);

                Assert.True(
                    registry.GetState("Islander_Coasts").HasTrade("Tier2_Sails"),
                    "tier 2 was rebuilt from reputation");
                Assert.True(player.HasBlueprint("bp_outrigger"), "and its blueprint reissued");
            });
        }

        private static FactionRegistry Registry()
        {
            GameSession session = InteractionTests.NewSession();
            InteractionTests.RegisterCoastFaction(session);
            return session.World.Factions;
        }
    }
}
