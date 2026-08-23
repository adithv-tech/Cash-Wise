using System;
using Islebound.Core;
using Islebound.Core.Content;
using Islebound.Core.Data;
using Islebound.Core.Interaction;
using Islebound.Core.Locomotion;
using Islebound.Core.Maths;
using Islebound.Core.Progression;
using Islebound.Core.Serialization;
using Islebound.Core.World;

namespace Islebound.Demo
{
    /// <summary>
    /// Runs a scripted session head-less and prints what happened, then dumps the save file.
    /// A quick way to sanity-check tuning changes without opening the editor.
    /// </summary>
    public static class Program
    {
        public static int Main(string[] args)
        {
            // Box-drawing and em dashes in the output are UTF-8; without this they
            // render as '?' under a non-UTF-8 console default.
            Console.OutputEncoding = new System.Text.UTF8Encoding(false);

            DemoProbe probe = new DemoProbe();
            GameSession session = new GameSession(probe, new IslandWorld(20260823u), new PlayerState());
            SampleContent.Populate(session);

            Console.WriteLine("ISLEBOUND — headless session");
            Console.WriteLine(new string('=', 62));

            Wake(session);
            Explore(session, probe);
            Gather(session);
            Build(session);
            Connect(session);
            Discover(session, probe);

            Console.WriteLine();
            Console.WriteLine("── Save file");
            Console.WriteLine(new string('=', 62));

            InMemorySaveStorage storage = new InMemorySaveStorage();
            new SaveSystem(storage).Save(session, "demo");
            Console.WriteLine(storage.Read("demo"));

            return 0;
        }

        private static void Wake(GameSession session)
        {
            Console.WriteLine();
            Console.WriteLine("── Waking on the beach");
            Report(session);
        }

        private static void Explore(GameSession session, DemoProbe probe)
        {
            Console.WriteLine();
            Console.WriteLine("── EXPLORE");

            MovementIntent run = MovementIntent.None;
            run.MoveAxis = new Vec3(0f, 0f, 1f);
            run.SprintHeld = true;

            for (int i = 0; i < 80; i++)
            {
                Step(session, probe, 0.1f, run);
            }

            Console.WriteLine(
                "  sprinted inland — state {0}, stamina {1:0.0}",
                session.Motor.Current, session.Player.Stamina);

            // Grab the cliff face and climb it.
            probe.SetWall(new Vec3(0f, 0f, -1f));
            probe.GroundedValue = false;

            MovementIntent climb = MovementIntent.None;
            climb.MoveAxis = new Vec3(0f, 0f, 1f);
            climb.ClimbHeld = true;

            for (int i = 0; i < 40; i++)
            {
                Step(session, probe, 0.1f, climb);
            }

            Console.WriteLine(
                "  scaled the cliff — state {0}, stamina {1:0.0}",
                session.Motor.Current, session.Player.Stamina);
        }

        private static void Gather(GameSession session)
        {
            Console.WriteLine();
            Console.WriteLine("── GATHER");

            ResourceNode palm = (ResourceNode)session.Interactables.Get("palm_01");

            while (!palm.IsDepleted)
            {
                session.Player.Stamina = 100f;
                InteractionResult result = palm.Interact(session.Context);

                if (result.ItemsGranted.Count > 0)
                {
                    Console.WriteLine(
                        "  chopped — {0} x{1}",
                        result.ItemsGranted[0].ItemId, result.ItemsGranted[0].Quantity);
                }
            }

            LootChest crate = (LootChest)session.Interactables.Get("crate_01");
            crate.Interact(session.Context);
            session.Abilities.Refresh();

            Console.WriteLine(
                "  looted the crate — wood {0}, rope {1}, glider carried: {2}",
                session.Player.Inventory.CountOf("wood"),
                session.Player.Inventory.CountOf("rope"),
                session.Abilities.CanGlide);
        }

        private static void Build(GameSession session)
        {
            Console.WriteLine();
            Console.WriteLine("── BUILD");

            session.Player.Inventory.Add("wood", 30);

            var foundation = session.Building.Place(
                "foundation_palm", new Vec3(4f, 0f, 0f), Vec3.Zero, null, session.Player);
            Console.WriteLine(
                "  foundation — stability {0:0}", foundation.Placed.Stability);

            string previous = foundation.Placed.InstanceId;
            for (int i = 1; i <= 3; i++)
            {
                var wall = session.Building.Place(
                    "wall_palm", new Vec3(4f, i, 0f), Vec3.Zero, new[] { previous }, session.Player);

                if (!wall.Success)
                {
                    Console.WriteLine("  course {0} refused — {1}", i, wall.Failure);
                    break;
                }

                Console.WriteLine("  wall course {0} — stability {1:0}", i, wall.Placed.Stability);
                previous = wall.Placed.InstanceId;
            }
        }

        private static void Connect(GameSession session)
        {
            Console.WriteLine();
            Console.WriteLine("── CONNECT");

            IslanderNpc maru = (IslanderNpc)session.Interactables.Get("npc_maru");
            session.Player.Inventory.Add("driftwood", 5);

            InteractionResult turnIn = maru.Interact(session.Context);
            Console.WriteLine("  {0}", turnIn.Message);
            Console.WriteLine(
                "  {0} reputation — {1:0}",
                SampleContent.CoastalFactionId,
                session.World.Factions.GetReputation(SampleContent.CoastalFactionId));

            session.World.Factions.AddReputation(SampleContent.CoastalFactionId, 40f, session.Player);

            var coasts = session.World.Factions.GetState(SampleContent.CoastalFactionId);
            Console.WriteLine("  tier {0}, trades open: {1}", coasts.CurrentTierId, coasts.UnlockedTrades.Count);
            Console.WriteLine("  recruited Maru: {0}", maru.TryRecruit(session.Context));
        }

        private static void Discover(GameSession session, DemoProbe probe)
        {
            Console.WriteLine();
            Console.WriteLine("── DISCOVER");

            session.GrantRelic(RelicIds.WindHarness);
            session.GrantRelic(RelicIds.WaystoneCore);

            WaystoneMonolith monolith = (WaystoneMonolith)session.Interactables.Get("waystone_01");
            Console.WriteLine("  {0}", monolith.Interact(session.Context).Message);
            Console.WriteLine("  fast travel unlocked: {0}", session.Abilities.CanFastTravel);

            // Step off the cliff and open the glider.
            probe.HasClimbSurface = false;
            probe.SetAirborne(60f);
            session.Motor.Velocity = new Vec3(0f, -4f, 0f);

            MovementIntent glide = MovementIntent.None;
            glide.MoveAxis = new Vec3(0f, 0f, 1f);
            glide.GlideHeld = true;

            for (int i = 0; i < 30; i++)
            {
                Step(session, probe, 0.1f, glide);
            }

            Console.WriteLine(
                "  gliding — state {0}, forward {1:0.0} m/s, sink {2:0.00} m/s",
                session.Motor.Current,
                session.Motor.Velocity.Flat.Magnitude,
                -session.Motor.Velocity.Y);

            Console.WriteLine();
            Report(session);
        }

        /// <summary>
        /// One frame: tick the simulation, then move the pawn by the velocity it produced. This is
        /// exactly what the Unity adapter does via CharacterController.Move.
        /// </summary>
        private static void Step(
            GameSession session, DemoProbe probe, float deltaSeconds, MovementIntent intent)
        {
            session.Tick(deltaSeconds, intent);

            probe.PositionValue += session.Motor.Velocity * deltaSeconds;
            session.Player.Position = probe.PositionValue;
        }

        private static void Report(GameSession session)
        {
            Console.WriteLine(
                "  day {0}, {1:00.00} hours, {2}, wind {3:0.0} m/s",
                session.World.Clock.DayNumber,
                session.World.TimeOfDay,
                session.World.CurrentWeather,
                session.World.WindSpeed);

            Console.WriteLine(
                "  health {0:0.0}  hunger {1:0.0}  stamina {2:0.0}",
                session.Player.Health, session.Player.Hunger, session.Player.Stamina);
        }

        /// <summary>Scripted stand-in for the engine's physics queries.</summary>
        private sealed class DemoProbe : IEnvironmentProbe
        {
            public bool GroundedValue = true;
            public bool HasClimbSurface;
            public ClimbSurface Surface;
            public float HeightValue;
            public Vec3 PositionValue;

            public Vec3 Position { get { return PositionValue; } }

            public bool IsGrounded { get { return GroundedValue; } }

            public Vec3 GroundNormal { get { return Vec3.Up; } }

            public float HeightAboveGround { get { return HeightValue; } }

            public Biome CurrentBiome { get { return Biome.CoastalBeach; } }

            public bool HasLightSource { get { return false; } }

            public float SubmersionDepth { get { return -1f; } }

            public bool IsInWadingDepth { get { return false; } }

            public Boat BoardedBoat { get { return null; } }

            public bool TryGetClimbSurface(Vec3 origin, Vec3 forward, out ClimbSurface surface)
            {
                surface = Surface;
                return HasClimbSurface;
            }

            public void SetWall(Vec3 normal)
            {
                HasClimbSurface = true;
                ClimbSurface surface = new ClimbSurface();
                surface.Normal = normal.Normalized;
                surface.IsClimbable = true;
                Surface = surface;
            }

            public void SetAirborne(float height)
            {
                GroundedValue = false;
                HeightValue = height;
            }
        }
    }
}
