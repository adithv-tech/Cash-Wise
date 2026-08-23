using Islebound.Core.Building;
using Islebound.Core.Data;
using Islebound.Core.Maths;

namespace Islebound.Tests
{
    public static class BuildingTests
    {
        public static void Run(TestRunner runner)
        {
            runner.Suite("Building — placement and structural stability");

            runner.Test("a foundation on the ground is fully stable", () =>
            {
                BuildingSystem building = NewSystem();
                PlayerState player = Stocked();

                PlacementResult result = building.Place(
                    "foundation", Vec3.Zero, Vec3.Zero, null, player);

                Assert.True(result.Success, "placed");
                Assert.Near(100f, result.Placed.Stability, 0.01f, "foundations carry their own weight");
            });

            runner.Test("a blueprint gate refuses an unlearned piece and costs nothing", () =>
            {
                BuildingSystem building = NewSystem();
                PlayerState player = Stocked();

                PlacementResult result = building.Place(
                    "roof_tiled", Vec3.Zero, Vec3.Zero, null, player);

                Assert.False(result.Success, "refused");
                Assert.Equal(PlacementFailure.BlueprintLocked, result.Failure, "for want of a blueprint");
                Assert.Equal(40, player.Inventory.CountOf("wood"), "and no wood was spent");

                player.UnlockBlueprint("bp_tiled_roof");
                PlacementResult foundation = building.Place("foundation", Vec3.Zero, Vec3.Zero, null, player);
                Assert.True(
                    building.Place(
                        "roof_tiled", Vec3.Up, Vec3.Zero, new[] { foundation.Placed.InstanceId }, player).Success,
                    "and succeeds once learned");
            });

            runner.Test("missing materials block placement", () =>
            {
                BuildingSystem building = NewSystem();
                PlayerState pauper = new PlayerState();

                PlacementResult result = building.Place("foundation", Vec3.Zero, Vec3.Zero, null, pauper);

                Assert.False(result.Success, "refused");
                Assert.Equal(PlacementFailure.MissingMaterials, result.Failure, "for want of wood");
                Assert.Equal(0, building.Count, "nothing was placed");
            });

            runner.Test("stability falls with distance from the ground", () =>
            {
                BuildingSystem building = NewSystem();
                PlayerState player = Stocked();

                string previous = building.Place("foundation", Vec3.Zero, Vec3.Zero, null, player).Placed.InstanceId;
                float previousStability = 100f;

                for (int i = 1; i <= 3; i++)
                {
                    PlacementResult wall = building.Place(
                        "wall", new Vec3(0f, i, 0f), Vec3.Zero, new[] { previous }, player);

                    Assert.True(wall.Success, "wall " + i + " placed");
                    Assert.Less(wall.Placed.Stability, previousStability, "each course is weaker than the last");

                    previous = wall.Placed.InstanceId;
                    previousStability = wall.Placed.Stability;
                }
            });

            runner.Test("an unsupported span is rejected and a pillar rescues it", () =>
            {
                BuildingSystem building = NewSystem();
                PlayerState player = Stocked();

                string anchor = building.Place("foundation", Vec3.Zero, Vec3.Zero, null, player)
                    .Placed.InstanceId;

                // Chain floors outward until the cantilever gives out.
                string tip = anchor;
                int placedFloors = 0;
                PlacementResult failure = new PlacementResult();

                for (int i = 1; i <= 8; i++)
                {
                    PlacementResult floor = building.Place(
                        "floor", new Vec3(i * 2f, 0f, 0f), Vec3.Zero, new[] { tip }, player);

                    if (!floor.Success)
                    {
                        failure = floor;
                        break;
                    }

                    tip = floor.Placed.InstanceId;
                    placedFloors++;
                }

                Assert.Equal(PlacementFailure.Unstable, failure.Failure, "the span eventually fails");
                Assert.Greater(placedFloors, 0f, "but some of it stood");

                int countBefore = building.Count;

                // A pillar under the tip restores load-bearing capacity downstream of it.
                PlacementResult pillar = building.Place(
                    "pillar", new Vec3(placedFloors * 2f, -1f, 0f), Vec3.Zero, new[] { tip }, player);
                Assert.True(pillar.Success, "the pillar goes in");

                PlacementResult extended = building.Place(
                    "floor",
                    new Vec3((placedFloors + 1) * 2f, 0f, 0f),
                    Vec3.Zero,
                    new[] { pillar.Placed.InstanceId },
                    player);

                Assert.True(extended.Success, "and the span can continue");
                Assert.Equal(countBefore + 2, building.Count, "both new pieces are standing");
            });

            runner.Test("removing a support collapses what it held up", () =>
            {
                BuildingSystem building = NewSystem();
                PlayerState player = Stocked();

                string foundation = building.Place("foundation", Vec3.Zero, Vec3.Zero, null, player)
                    .Placed.InstanceId;
                string wall = building.Place("wall", Vec3.Up, Vec3.Zero, new[] { foundation }, player)
                    .Placed.InstanceId;
                building.Place("wall", new Vec3(0f, 2f, 0f), Vec3.Zero, new[] { wall }, player);

                Assert.Equal(3, building.Count, "three pieces standing");

                var collapsed = building.Remove(foundation);

                Assert.Equal(3, collapsed.Count, "the whole stack came down");
                Assert.Equal(0, building.Count, "nothing is left");
            });

            runner.Test("a floating structure has no load path and reads zero", () =>
            {
                BuildingSystem building = NewSystem();
                PlacedStructure orphan = new PlacedStructure("ghost", "wall");
                orphan.Position = new Vec3(0f, 40f, 0f);

                building.Restore(orphan);
                building.ResolveStability();

                Assert.Near(0f, orphan.Stability, 0.01f, "nothing holds it up");
                Assert.False(building.Solver.IsStable(orphan), "so it cannot stand");
            });
        }

        internal static BuildingSystem NewSystem()
        {
            BuildingSystem building = new BuildingSystem();

            building.RegisterDefinition(
                new StructurePieceDefinition("foundation", StructurePieceType.Foundation)
                    .WithMaterial("wood", 4));

            building.RegisterDefinition(
                new StructurePieceDefinition("wall", StructurePieceType.Wall)
                    .WithMaterial("wood", 2));

            building.RegisterDefinition(
                new StructurePieceDefinition("floor", StructurePieceType.Floor)
                    .WithMaterial("wood", 3));

            building.RegisterDefinition(
                new StructurePieceDefinition("pillar", StructurePieceType.Pillar)
                    .WithMaterial("wood", 2));

            StructurePieceDefinition roof =
                new StructurePieceDefinition("roof_tiled", StructurePieceType.Roof)
                    .WithMaterial("stone", 4);
            roof.RequiredBlueprintId = "bp_tiled_roof";
            building.RegisterDefinition(roof);

            return building;
        }

        internal static PlayerState Stocked()
        {
            PlayerState player = new PlayerState();
            player.Inventory.Add("wood", 40);
            player.Inventory.Add("stone", 40);
            return player;
        }
    }
}
