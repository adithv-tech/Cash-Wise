using Islebound.Core.Data;
using Islebound.Core.Survival;
using Islebound.Core.World;

namespace Islebound.Tests
{
    public static class VitalsTests
    {
        public static void Run(TestRunner runner)
        {
            runner.Suite("Survival — health, hunger, stamina");

            runner.Test("hunger decays and scales with activity", () =>
            {
                PlayerState walker = new PlayerState();
                PlayerState climber = new PlayerState();

                Vitals walkerVitals = new Vitals(walker);
                Vitals climberVitals = new Vitals(climber);

                VitalsTickInput walking = VitalsTickInput.Default;
                walking.ActivityHungerMultiplier = 1f;

                VitalsTickInput climbing = VitalsTickInput.Default;
                climbing.ActivityHungerMultiplier = 2.2f;

                for (int i = 0; i < 600; i++)
                {
                    walkerVitals.Tick(0.1f, walking);
                    climberVitals.Tick(0.1f, climbing);
                }

                Assert.Less(walker.Hunger, PlayerState.MaxVital, "walking burns food");
                Assert.Less(climber.Hunger, walker.Hunger, "climbing burns more than walking");
            });

            runner.Test("starving costs health", () =>
            {
                PlayerState player = new PlayerState();
                player.Hunger = 0f;

                Vitals vitals = new Vitals(player);
                DamageSource lastSource = DamageSource.Unknown;
                vitals.Damaged += (amount, source) => lastSource = source;

                vitals.Tick(1f, VitalsTickInput.Default);

                Assert.Less(player.Health, PlayerState.MaxVital, "health drops while starving");
                Assert.Equal(DamageSource.Starvation, lastSource, "damage is attributed to starvation");
            });

            runner.Test("stamina regenerates faster when idle", () =>
            {
                float movingGain = MeasureRegen(false);
                float idleGain = MeasureRegen(true);

                Assert.Greater(idleGain, movingGain, "idle regeneration outpaces moving regeneration");
            });

            runner.Test("regeneration waits out the grace period after a spend", () =>
            {
                PlayerState player = new PlayerState();
                player.Stamina = 50f;

                Vitals vitals = new Vitals(player);
                vitals.TrySpendStamina(10f);
                float afterSpend = player.Stamina;

                // Shorter than the 0.6s delay: nothing should come back yet.
                vitals.Tick(0.2f, VitalsTickInput.Default);
                Assert.Near(afterSpend, player.Stamina, 0.001f, "no regeneration during the grace period");

                vitals.Tick(1f, VitalsTickInput.Default);
                Assert.Greater(player.Stamina, afterSpend, "regeneration resumes afterwards");
            });

            runner.Test("exhaustion latches at zero and clears at the recovery threshold", () =>
            {
                PlayerState player = new PlayerState();
                player.Stamina = 5f;

                Vitals vitals = new Vitals(player);
                bool observedExhausted = false;
                vitals.ExhaustionChanged += exhausted => observedExhausted |= exhausted;

                vitals.SpendStaminaPartial(20f);

                Assert.True(vitals.IsExhausted, "exhausted at zero stamina");
                Assert.True(observedExhausted, "the exhaustion event fired");

                // Still exhausted just below the threshold — this hysteresis is what stops
                // sprint from stuttering on and off at an empty bar.
                player.Stamina = vitals.Config.ExhaustionRecoveryThreshold - 1f;
                vitals.RestoreStamina(0.5f);
                Assert.True(vitals.IsExhausted, "still exhausted below the recovery threshold");

                vitals.RestoreStamina(10f);
                Assert.False(vitals.IsExhausted, "recovered above the threshold");
            });

            runner.Test("a spend that cannot be afforded is refused outright", () =>
            {
                PlayerState player = new PlayerState();
                player.Stamina = 5f;

                Vitals vitals = new Vitals(player);

                Assert.False(vitals.TrySpendStamina(20f), "the request is refused");
                Assert.Near(5f, player.Stamina, 0.001f, "and costs nothing");
            });

            runner.Test("the volcanic ridge burns food faster and sears the unprotected", () =>
            {
                PlayerState beach = new PlayerState();
                PlayerState ridge = new PlayerState();

                Vitals beachVitals = new Vitals(beach);
                Vitals ridgeVitals = new Vitals(ridge);

                VitalsTickInput onBeach = VitalsTickInput.Default;
                VitalsTickInput onRidge = VitalsTickInput.Default;
                onRidge.Biome = Biome.VolcanicRidge;

                for (int i = 0; i < 100; i++)
                {
                    beachVitals.Tick(0.1f, onBeach);
                    ridgeVitals.Tick(0.1f, onRidge);
                }

                Assert.Less(ridge.Hunger, beach.Hunger, "the heat burns reserves faster");
                Assert.Less(ridge.Health, beach.Health, "and cooks an unprotected player");
            });

            runner.Test("a cavern is only dangerous in the dark", () =>
            {
                PlayerState dark = new PlayerState();
                PlayerState lit = new PlayerState();

                Vitals darkVitals = new Vitals(dark);
                Vitals litVitals = new Vitals(lit);

                VitalsTickInput unlit = VitalsTickInput.Default;
                unlit.Biome = Biome.CliffsideCavern;

                VitalsTickInput torchlit = unlit;
                torchlit.HasLightSource = true;

                for (int i = 0; i < 50; i++)
                {
                    darkVitals.Tick(0.1f, unlit);
                    litVitals.Tick(0.1f, torchlit);
                }

                Assert.Less(dark.Health, PlayerState.MaxVital, "the dark hurts");
                Assert.Near(PlayerState.MaxVital, lit.Health, 0.001f, "a torch keeps it at bay");
            });

            runner.Test("buffs scale stamina cost and expire on time", () =>
            {
                PlayerState player = new PlayerState();
                Vitals vitals = new Vitals(player);

                player.ApplyBuff(new Buff("tonic", BuffEffect.StaminaCostMultiplier, 0.5f, 2f));
                vitals.TrySpendStamina(20f);

                Assert.Near(90f, player.Stamina, 0.001f, "the tonic halves the cost");

                for (int i = 0; i < 30; i++)
                {
                    vitals.Tick(0.1f, VitalsTickInput.Default);
                }

                Assert.Equal(0, player.ActiveBuffs.Count, "the buff expired");
            });

            runner.Test("hazard resistance blunts the environment but not a spear", () =>
            {
                PlayerState player = new PlayerState();
                Vitals vitals = new Vitals(player);
                player.ApplyBuff(new Buff("fireproof", BuffEffect.HazardResistance, 1f, -1f));

                vitals.ApplyDamage(10f, DamageSource.EnvironmentalHazard);
                Assert.Near(PlayerState.MaxVital, player.Health, 0.001f, "hazard damage negated");

                vitals.ApplyDamage(10f, DamageSource.Combat);
                Assert.Near(PlayerState.MaxVital - 10f, player.Health, 0.001f, "combat damage still lands");
            });

            runner.Test("death fires once and stops the simulation", () =>
            {
                PlayerState player = new PlayerState();
                Vitals vitals = new Vitals(player);

                int deaths = 0;
                vitals.Died += () => deaths++;

                vitals.ApplyDamage(500f, DamageSource.Fall);
                vitals.ApplyDamage(500f, DamageSource.Fall);

                Assert.Equal(1, deaths, "Died raised exactly once");
                Assert.False(player.IsAlive, "the player is dead");
                Assert.Near(0f, player.Health, 0.001f, "health floors at zero");
            });
        }

        private static float MeasureRegen(bool idle)
        {
            PlayerState player = new PlayerState();
            player.Stamina = 40f;

            Vitals vitals = new Vitals(player);
            VitalsTickInput input = VitalsTickInput.Default;
            input.IsIdle = idle;

            // Clear the grace period first so both cases measure regeneration only.
            vitals.Tick(1f, input);
            float start = player.Stamina;

            vitals.Tick(1f, input);
            return player.Stamina - start;
        }
    }
}
