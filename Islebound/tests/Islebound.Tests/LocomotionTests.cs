using Islebound.Core;
using Islebound.Core.Data;
using Islebound.Core.Locomotion;
using Islebound.Core.Maths;
using Islebound.Core.Progression;
using Islebound.Core.World;

namespace Islebound.Tests
{
    public static class LocomotionTests
    {
        public static void Run(TestRunner runner)
        {
            runner.Suite("Locomotion — the pawn state machine");

            runner.Test("the pawn starts walking and accelerates on input", () =>
            {
                Rig rig = new Rig();
                Assert.Equal(LocomotionState.Walking, rig.Motor.Current, "default state");

                rig.Step(0.1f, Forward());
                Assert.Greater(rig.Motor.Velocity.Flat.Magnitude, 0f, "the pawn is moving");
            });

            runner.Test("sprinting engages on demand and costs stamina", () =>
            {
                Rig rig = new Rig();
                MovementIntent intent = Forward();
                intent.SprintHeld = true;

                rig.Step(0.1f, intent);
                Assert.Equal(LocomotionState.Sprinting, rig.Motor.Current, "sprinting");

                float before = rig.Player.Stamina;
                for (int i = 0; i < 10; i++)
                {
                    rig.Step(0.1f, intent);
                }

                Assert.Less(rig.Player.Stamina, before, "sprinting drains stamina");
                Assert.Greater(
                    rig.Motor.Velocity.Flat.Magnitude,
                    rig.Motor.Config.WalkSpeed,
                    "sprinting is faster than walking");
            });

            runner.Test("an exhausted pawn cannot sprint", () =>
            {
                Rig rig = new Rig();
                rig.Player.Stamina = 0f;
                rig.Vitals.SpendStaminaPartial(1f);

                MovementIntent intent = Forward();
                intent.SprintHeld = true;
                rig.Step(0.1f, intent);

                Assert.Equal(LocomotionState.Walking, rig.Motor.Current, "sprint refused while exhausted");
            });

            runner.Test("sprinting drops back to walking when the bar empties", () =>
            {
                Rig rig = new Rig();
                rig.Player.Stamina = 3f;

                MovementIntent intent = Forward();
                intent.SprintHeld = true;

                bool sprinted = false;
                for (int i = 0; i < 100; i++)
                {
                    rig.Step(0.1f, intent);
                    sprinted |= rig.Motor.Current == LocomotionState.Sprinting;

                    if (sprinted && rig.Motor.Current == LocomotionState.Walking)
                    {
                        break;
                    }
                }

                Assert.True(sprinted, "the pawn sprinted at least briefly");
                Assert.Equal(LocomotionState.Walking, rig.Motor.Current, "and fell back to walking");
            });

            runner.Test("climbing grabs a wall and drains more on an overhang", () =>
            {
                float verticalDrain = MeasureClimbDrain(new Vec3(0f, 0f, -1f));
                float overhangDrain = MeasureClimbDrain(new Vec3(0f, -0.85f, -0.5f));

                Assert.Greater(verticalDrain, 0f, "a vertical wall costs stamina");
                Assert.Greater(overhangDrain, verticalDrain, "an overhang costs more");
            });

            runner.Test("releasing the climb button pushes off the wall", () =>
            {
                Rig rig = new Rig();
                rig.Probe.SetWall(new Vec3(0f, 0f, -1f));

                MovementIntent grab = Forward();
                grab.ClimbHeld = true;
                rig.Step(0.1f, grab);
                Assert.Equal(LocomotionState.Climbing, rig.Motor.Current, "climbing");

                MovementIntent release = Forward();
                release.ClimbHeld = false;
                rig.Step(0.1f, release);

                Assert.Equal(LocomotionState.Walking, rig.Motor.Current, "back to walking");
                Assert.Greater(rig.Motor.ReentryLockoutSeconds, 0f, "a lockout prevents an instant re-grab");
            });

            runner.Test("grip fails when stamina runs out mid-climb", () =>
            {
                Rig rig = new Rig();
                rig.Probe.SetWall(new Vec3(0f, 0f, -1f));
                rig.Probe.GroundedValue = false;

                MovementIntent intent = Forward();
                intent.ClimbHeld = true;
                rig.Step(0.1f, intent);
                Assert.Equal(LocomotionState.Climbing, rig.Motor.Current, "climbing");

                rig.Player.Stamina = 0f;
                rig.Step(0.1f, intent);

                Assert.Equal(LocomotionState.Walking, rig.Motor.Current, "the pawn peels off the wall");
            });

            runner.Test("the glider needs to be carried and needs clearance", () =>
            {
                Rig rig = new Rig();
                rig.Probe.SetAirborne(20f);
                rig.Motor.Velocity = new Vec3(0f, -5f, 0f);

                MovementIntent intent = Forward();
                intent.GlideHeld = true;

                rig.Step(0.1f, intent);
                Assert.Equal(LocomotionState.Walking, rig.Motor.Current, "no glider, no gliding");

                rig.GiveGlider();
                rig.Motor.Velocity = new Vec3(0f, -5f, 0f);
                rig.Step(0.1f, intent);
                Assert.Equal(LocomotionState.Gliding, rig.Motor.Current, "gliding once equipped");
            });

            runner.Test("pitching down trades altitude for speed", () =>
            {
                Rig diving = GlidingRig(35f);
                Rig flaring = GlidingRig(-35f);

                Assert.Greater(
                    diving.Motor.Velocity.Flat.Magnitude,
                    flaring.Motor.Velocity.Flat.Magnitude,
                    "a dive is faster");
                Assert.Less(
                    diving.Motor.Velocity.Y,
                    flaring.Motor.Velocity.Y,
                    "and sinks harder");
            });

            runner.Test("the Wind Harness flattens the glide", () =>
            {
                Rig plain = GlidingRig(0f);
                Rig relic = GlidingRig(0f, RelicIds.WindHarness);

                Assert.Greater(
                    relic.Motor.Velocity.Y,
                    plain.Motor.Velocity.Y,
                    "the relic reduces the sink rate");
            });

            runner.Test("deep water starts a swim and shallows end it", () =>
            {
                Rig rig = new Rig();
                rig.Probe.SetSwimming(2f);
                rig.Step(0.1f, Forward());
                Assert.Equal(LocomotionState.Swimming, rig.Motor.Current, "swimming");

                // Between the exit and entry depths — hysteresis must hold the swim.
                rig.Probe.SubmersionDepthValue = 1.1f;
                rig.Probe.WadingValue = true;
                rig.Probe.GroundedValue = true;
                rig.Step(0.1f, Forward());
                Assert.Equal(LocomotionState.Swimming, rig.Motor.Current, "still swimming in the hysteresis band");

                rig.Probe.SubmersionDepthValue = 0.5f;
                rig.Step(0.1f, Forward());
                Assert.Equal(LocomotionState.Walking, rig.Motor.Current, "wades out in the shallows");
            });

            runner.Test("breath runs down underwater and the Tide Stone extends it", () =>
            {
                Rig rig = new Rig();
                rig.Probe.SetSwimming(3f);

                MovementIntent dive = Forward();
                dive.DiveHeld = true;

                float startingBreath = rig.Motor.Breath;
                for (int i = 0; i < 30; i++)
                {
                    rig.Step(0.1f, dive);
                }

                Assert.Less(rig.Motor.Breath, startingBreath, "breath depletes");

                Rig withRelic = new Rig();
                withRelic.Session.GrantRelic(RelicIds.TideStone);
                Assert.Greater(
                    withRelic.Motor.MaxBreath, rig.Motor.MaxBreath, "the Tide Stone extends breath");
            });

            runner.Test("drowning damages health", () =>
            {
                Rig rig = new Rig();
                rig.Probe.SetSwimming(4f);
                rig.Motor.Breath = 0f;

                MovementIntent dive = Forward();
                dive.DiveHeld = true;

                rig.Step(0.5f, dive);
                Assert.True(rig.Motor.IsDrowning, "the pawn is drowning");
                Assert.Less(rig.Player.Health, PlayerState.MaxVital, "and taking damage");
            });

            runner.Test("boarding a helm switches to sailing and dismounting leaves it", () =>
            {
                Rig rig = new Rig();
                Boat boat = new Boat("sloop");
                rig.Probe.BoatValue = boat;

                rig.Step(0.1f, Forward());
                Assert.Equal(LocomotionState.Sailing, rig.Motor.Current, "at the helm");

                MovementIntent leave = MovementIntent.None;
                leave.DismountPressed = true;
                rig.Step(0.1f, leave);

                Assert.Equal(LocomotionState.Walking, rig.Motor.Current, "back on foot");
                Assert.Null(rig.Motor.ActiveBoat, "the boat is released");
            });

            runner.Test("a boat sails faster downwind than upwind", () =>
            {
                float downwind = SailFor(0f);
                float upwind = SailFor(180f);

                Assert.Greater(downwind, upwind, "running beats beating");
            });

            runner.Test("a boat turns more slowly the faster it goes", () =>
            {
                Boat boat = new Boat("sloop");
                WindField wind = new WindField(new DeterministicRandom(5u), new Vec3(0f, 0f, 1f), 12f);

                float topSpeed = boat.TopSpeedIn(wind, 0f);

                boat.Speed = 0f;
                float standingTurn = boat.TurnRateAt(topSpeed);

                boat.Speed = topSpeed;
                float runningTurn = boat.TurnRateAt(topSpeed);

                Assert.Greater(standingTurn, runningTurn, "the turning radius opens up with speed");
            });

            runner.Test("state changes are announced exactly once", () =>
            {
                Rig rig = new Rig();
                int changes = 0;
                rig.Motor.StateChanged += (from, to) => changes++;

                MovementIntent intent = Forward();
                intent.SprintHeld = true;

                rig.Step(0.1f, intent);
                rig.Step(0.1f, intent);
                rig.Step(0.1f, intent);

                Assert.Equal(1, changes, "one transition into sprinting, and no churn afterwards");
            });
        }

        private static MovementIntent Forward()
        {
            MovementIntent intent = MovementIntent.None;
            intent.MoveAxis = new Vec3(0f, 0f, 1f);
            return intent;
        }

        private static float MeasureClimbDrain(Vec3 wallNormal)
        {
            Rig rig = new Rig();
            rig.Probe.SetWall(wallNormal);
            rig.Probe.GroundedValue = false;

            MovementIntent intent = Forward();
            intent.ClimbHeld = true;

            rig.Step(0.1f, intent);
            Assert.Equal(LocomotionState.Climbing, rig.Motor.Current, "climbing the wall");

            float before = rig.Player.Stamina;
            for (int i = 0; i < 5; i++)
            {
                rig.Step(0.1f, intent);
            }

            return before - rig.Player.Stamina;
        }

        private static Rig GlidingRig(float pitchDegrees, string relicId = null)
        {
            Rig rig = new Rig();
            rig.GiveGlider();

            if (relicId != null)
            {
                rig.Session.GrantRelic(relicId);
            }

            // Becalm the wind so the comparison isolates the pitch and relic effects.
            rig.Session.World.Wind.BaseSpeed = 0f;
            rig.Session.World.Wind.MaxGust = 0f;

            rig.Probe.SetAirborne(40f);
            rig.Motor.Velocity = new Vec3(0f, -5f, 0f);

            MovementIntent intent = Forward();
            intent.GlideHeld = true;
            intent.CameraPitchDegrees = pitchDegrees;

            rig.Step(0.1f, intent);
            Assert.Equal(LocomotionState.Gliding, rig.Motor.Current, "gliding");

            rig.Step(0.1f, intent);
            return rig;
        }

        private static float SailFor(float headingDegrees)
        {
            Boat boat = new Boat("sloop");
            boat.HeadingDegrees = headingDegrees;

            WindField wind = new WindField(new DeterministicRandom(11u), new Vec3(0f, 0f, 1f), 14f);
            wind.MaxGust = 0f;

            for (int i = 0; i < 300; i++)
            {
                boat.Tick(0.1f, 1f, 0f, wind, 0f);
            }

            return boat.Speed;
        }

        /// <summary>A full session wired to a scriptable probe, so tests read like play sessions.</summary>
        private sealed class Rig
        {
            public Rig()
            {
                Probe = new FakeEnvironmentProbe();
                Session = new GameSession(Probe, new IslandWorld(99u), new PlayerState());
            }

            public FakeEnvironmentProbe Probe { get; private set; }

            public GameSession Session { get; private set; }

            public CharacterMotor Motor { get { return Session.Motor; } }

            public PlayerState Player { get { return Session.Player; } }

            public Islebound.Core.Survival.Vitals Vitals { get { return Session.Vitals; } }

            public void GiveGlider()
            {
                Player.Inventory.Add(AbilityLoadout.GliderItemId, 1);
                Session.Abilities.Refresh();
            }

            public void Step(float deltaSeconds, MovementIntent intent)
            {
                Session.Tick(deltaSeconds, intent);
            }
        }
    }
}
