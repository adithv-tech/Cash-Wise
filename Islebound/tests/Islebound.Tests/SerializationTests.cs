using Islebound.Core;
using Islebound.Core.Building;
using Islebound.Core.Data;
using Islebound.Core.Interaction;
using Islebound.Core.Maths;
using Islebound.Core.Progression;
using Islebound.Core.Serialization;
using Islebound.Core.World;

namespace Islebound.Tests
{
    public static class SerializationTests
    {
        public static void Run(TestRunner runner)
        {
            runner.Suite("Serialization — JSON codec");

            runner.Test("values round-trip through write and parse", () =>
            {
                JsonValue root = JsonValue.NewObject();
                root.Set("name", "Isle of Maru");
                root.Set("count", 42);
                root.Set("ratio", 0.375f);
                root.Set("flag", true);
                root.Set("nothing", JsonValue.Null());

                JsonValue array = JsonValue.NewArray();
                array.Add(JsonValue.From(1f)).Add(JsonValue.From(2.5f));
                root.Set("list", array);

                JsonValue parsed = JsonParser.Parse(JsonWriter.Write(root, true));

                Assert.Equal("Isle of Maru", parsed["name"].AsString(null), "string");
                Assert.Equal(42, parsed["count"].AsInt(0), "int");
                Assert.Near(0.375f, parsed["ratio"].AsFloat(0f), 0.0001f, "float");
                Assert.True(parsed["flag"].AsBool(false), "bool");
                Assert.Equal(JsonType.Null, parsed["nothing"].Type, "null");
                Assert.Near(2.5f, parsed["list"][1].AsFloat(0f), 0.0001f, "array element");
            });

            runner.Test("strings with escapes and unicode survive the trip", () =>
            {
                JsonValue root = JsonValue.NewObject();
                root.Set("text", "line\nbreak \"quoted\" \\slash\\ éè");

                JsonValue parsed = JsonParser.Parse(JsonWriter.Write(root, false));

                Assert.Equal(
                    "line\nbreak \"quoted\" \\slash\\ éè",
                    parsed["text"].AsString(null),
                    "escapes preserved");
            });

            runner.Test("missing keys read as null rather than throwing", () =>
            {
                JsonValue root = JsonParser.Parse("{\"a\":1}");

                Assert.Equal(JsonType.Null, root["missing"].Type, "absent key");
                Assert.Equal(7, root["missing"].AsInt(7), "falls back");
                Assert.Equal(JsonType.Null, root["missing"]["deeper"].Type, "and chains safely");
            });

            runner.Test("malformed documents are rejected, not half-parsed", () =>
            {
                JsonValue ignored;
                Assert.False(JsonParser.TryParse("{\"a\":}", out ignored), "missing value");
                Assert.False(JsonParser.TryParse("[1, 2", out ignored), "unterminated array");
                Assert.False(JsonParser.TryParse("{\"a\":1} trailing", out ignored), "trailing content");
                Assert.False(JsonParser.TryParse("\"unterminated", out ignored), "unterminated string");
            });

            runner.Test("deep nesting is refused instead of blowing the stack", () =>
            {
                string deep = new string('[', 200) + new string(']', 200);

                JsonValue ignored;
                Assert.False(JsonParser.TryParse(deep, out ignored), "depth limit enforced");
            });

            runner.Suite("Serialization — save and load");

            runner.Test("a full session round-trips through a save file", () =>
            {
                GameSession original = BuildSession();
                Advance(original);

                SaveSystem saves = new SaveSystem(new InMemorySaveStorage());
                saves.Save(original, "slot1");

                GameSession loaded = BuildSession();
                Assert.Equal(LoadOutcome.Success, saves.Load(loaded, "slot1"), "loaded");

                Assert.Near(original.Player.Health, loaded.Player.Health, 0.01f, "health");
                Assert.Near(original.Player.Hunger, loaded.Player.Hunger, 0.01f, "hunger");
                Assert.Near(original.Player.Stamina, loaded.Player.Stamina, 0.01f, "stamina");
                Assert.Equal(
                    original.Player.Inventory.CountOf("wood"),
                    loaded.Player.Inventory.CountOf("wood"),
                    "inventory");
                Assert.True(loaded.Player.HasBlueprint("bp_drying_rack"), "blueprints");
                Assert.True(loaded.Player.HasRelic(RelicIds.TideStone), "relics");
                Assert.True(loaded.Abilities.CanFastTravel == original.Abilities.CanFastTravel,
                    "derived abilities were rebuilt");
            });

            runner.Test("world time, weather, and wind are restored", () =>
            {
                GameSession original = BuildSession();
                Advance(original);

                SaveSystem saves = new SaveSystem(new InMemorySaveStorage());
                saves.Save(original, "slot1");

                GameSession loaded = BuildSession();
                saves.Load(loaded, "slot1");

                Assert.Near(original.World.TimeOfDay, loaded.World.TimeOfDay, 0.01f, "time of day");
                Assert.Equal(original.World.Clock.DayNumber, loaded.World.Clock.DayNumber, "day number");
                Assert.Equal(original.World.CurrentWeather, loaded.World.CurrentWeather, "weather");
                Assert.Near(original.World.WindSpeed, loaded.World.WindSpeed, 0.05f, "wind speed");
                Assert.Near(
                    original.World.WindDirection.X, loaded.World.WindDirection.X, 0.01f, "wind direction x");
                Assert.Near(
                    original.World.WindDirection.Z, loaded.World.WindDirection.Z, 0.01f, "wind direction z");
            });

            runner.Test("islander reputation and unlocked trades survive", () =>
            {
                GameSession original = BuildSession();
                original.World.Factions.AddReputation("Islander_Coasts", 45f, original.Player);

                SaveSystem saves = new SaveSystem(new InMemorySaveStorage());
                saves.Save(original, "slot1");

                GameSession loaded = BuildSession();
                saves.Load(loaded, "slot1");

                Assert.Near(45f, loaded.World.Factions.GetReputation("Islander_Coasts"), 0.01f, "reputation");
                Assert.True(
                    loaded.World.Factions.GetState("Islander_Coasts").HasTrade("Tier1_Tools"),
                    "unlocked trade");
            });

            runner.Test("building block transforms and connections survive", () =>
            {
                GameSession original = BuildSession();
                PlaceHut(original);

                int originalCount = original.Building.Count;

                SaveSystem saves = new SaveSystem(new InMemorySaveStorage());
                saves.Save(original, "slot1");

                GameSession loaded = BuildSession();
                saves.Load(loaded, "slot1");

                Assert.Equal(originalCount, loaded.Building.Count, "every piece came back");

                foreach (PlacedStructure structure in original.Building.Structures)
                {
                    PlacedStructure restored = loaded.Building.Get(structure.InstanceId);
                    Assert.NotNull(restored, "piece " + structure.InstanceId + " exists");
                    Assert.Near(structure.Position.X, restored.Position.X, 0.001f, "position x");
                    Assert.Near(structure.Position.Y, restored.Position.Y, 0.001f, "position y");
                    Assert.Near(structure.Rotation.Y, restored.Rotation.Y, 0.001f, "rotation y");
                    Assert.Equal(structure.Connections.Count, restored.Connections.Count, "connections");
                    Assert.Near(structure.Stability, restored.Stability, 0.01f, "stability re-solved to match");
                }
            });

            runner.Test("new pieces placed after a load do not collide with restored ids", () =>
            {
                GameSession original = BuildSession();
                PlaceHut(original);

                SaveSystem saves = new SaveSystem(new InMemorySaveStorage());
                saves.Save(original, "slot1");

                GameSession loaded = BuildSession();
                saves.Load(loaded, "slot1");

                int before = loaded.Building.Count;
                PlacementResult extra = loaded.Building.Place(
                    "foundation", new Vec3(10f, 0f, 0f), Vec3.Zero, null, BuildingTests.Stocked());

                Assert.True(extra.Success, "placed after loading");
                Assert.Equal(before + 1, loaded.Building.Count, "and did not overwrite a restored piece");
            });

            runner.Test("harvest progress and looted chests are remembered", () =>
            {
                GameSession original = BuildSession();

                ResourceNode tree = (ResourceNode)original.Interactables.Get("tree_1");
                tree.Interact(original.Context);
                tree.Interact(original.Context);

                LootChest chest = (LootChest)original.Interactables.Get("chest_1");
                chest.Interact(original.Context);

                SaveSystem saves = new SaveSystem(new InMemorySaveStorage());
                saves.Save(original, "slot1");

                GameSession loaded = BuildSession();
                saves.Load(loaded, "slot1");

                ResourceNode loadedTree = (ResourceNode)loaded.Interactables.Get("tree_1");
                LootChest loadedChest = (LootChest)loaded.Interactables.Get("chest_1");

                Assert.Equal(tree.HitsRemaining, loadedTree.HitsRemaining, "harvest progress");
                Assert.True(loadedChest.HasBeenLooted, "the chest is still empty");
            });

            runner.Test("the weather forecast continues identically after a load", () =>
            {
                GameSession original = BuildSession();
                Advance(original);

                SaveSystem saves = new SaveSystem(new InMemorySaveStorage());
                saves.Save(original, "slot1");

                GameSession loaded = BuildSession();
                saves.Load(loaded, "slot1");

                // Same RNG state means the same future, which is what makes the save honest.
                for (int i = 0; i < 20; i++)
                {
                    original.World.Weather.Advance();
                    loaded.World.Weather.Advance();
                    Assert.Equal(
                        original.World.CurrentWeather,
                        loaded.World.CurrentWeather,
                        "forecast step " + i);
                }
            });

            runner.Test("the file matches the shape in the design document", () =>
            {
                GameSession session = BuildSession();
                session.World.Factions.AddReputation("Islander_Coasts", 45f, session.Player);

                JsonValue root = SaveGameSerializer.Capture(session, "slot1");

                Assert.True(root.Has("PlayerState"), "PlayerState block");
                Assert.True(root["PlayerState"].Has("health"), "health");
                Assert.True(root["PlayerState"].Has("hunger"), "hunger");
                Assert.True(root["PlayerState"].Has("stamina"), "stamina");
                Assert.True(root["PlayerState"].Has("inventory"), "inventory");
                Assert.True(root["PlayerState"].Has("unlockedBlueprints"), "unlockedBlueprints");
                Assert.True(root["PlayerState"].Has("activeBuffs"), "activeBuffs");

                Assert.True(root.Has("IslandWorld"), "IslandWorld block");
                Assert.True(root["IslandWorld"].Has("timeOfDay"), "timeOfDay");
                Assert.True(root["IslandWorld"].Has("currentWeather"), "currentWeather");
                Assert.True(root["IslandWorld"].Has("windDirection"), "windDirection");
                Assert.True(root["IslandWorld"].Has("windSpeed"), "windSpeed");

                JsonValue faction = root["IslandWorld"]["activeFactions"][0];
                Assert.Equal("Islander_Coasts", faction["factionID"].AsString(null), "factionID");
                Assert.Near(45f, faction["reputationScore"].AsFloat(0f), 0.01f, "reputationScore");
                Assert.Equal(JsonType.Array, faction["unlockedTrades"].Type, "unlockedTrades");

                // windDirection is the [x, y, z] array the spec shows, not an object.
                Assert.Equal(JsonType.Array, root["IslandWorld"]["windDirection"].Type, "wind vector shape");
                Assert.Equal(3, root["IslandWorld"]["windDirection"].Count, "three components");
            });

            runner.Test("loading reports missing and corrupt saves distinctly", () =>
            {
                InMemorySaveStorage storage = new InMemorySaveStorage();
                SaveSystem saves = new SaveSystem(storage);
                GameSession session = BuildSession();

                Assert.Equal(LoadOutcome.NotFound, saves.Load(session, "empty"), "no such save");

                storage.Write("broken", "{not json");
                Assert.Equal(LoadOutcome.Corrupt, saves.Load(session, "broken"), "corrupt save");
            });

            runner.Test("a truncated save leaves the session intact", () =>
            {
                GameSession session = BuildSession();
                session.Player.Health = 55f;

                // Only a couple of the expected fields are present.
                JsonValue partial = JsonParser.Parse("{\"version\":1,\"PlayerState\":{\"health\":30}}");
                SaveGameSerializer.Restore(session, partial);

                Assert.Near(30f, session.Player.Health, 0.01f, "what was present is applied");
                Assert.Near(
                    PlayerState.MaxVital, session.Player.Stamina, 0.01f, "what was missing keeps its value");
            });

            runner.Test("an unversioned legacy file is migrated forward", () =>
            {
                JsonValue legacy = JsonParser.Parse("{\"PlayerState\":{\"health\":80}}");
                JsonValue migrated = SaveGameSerializer.Migrate(legacy);

                Assert.Equal(
                    SaveGameSerializer.CurrentVersion, migrated["version"].AsInt(0), "stamped with a version");
            });

            runner.Test("file storage writes atomically and keeps a backup", () =>
            {
                string directory = System.IO.Path.Combine(
                    System.IO.Path.GetTempPath(), "islebound_tests_" + System.Guid.NewGuid().ToString("N"));

                try
                {
                    FileSaveStorage storage = new FileSaveStorage(directory);
                    SaveSystem saves = new SaveSystem(storage);

                    GameSession session = BuildSession();
                    session.Player.Health = 61f;
                    saves.Save(session, "slot1");

                    session.Player.Health = 12f;
                    saves.Save(session, "slot1");

                    Assert.True(storage.Exists("slot1"), "the save exists");
                    Assert.True(
                        System.IO.File.Exists(System.IO.Path.Combine(directory, "slot1.json.bak")),
                        "the previous version was kept");

                    GameSession reloaded = BuildSession();
                    Assert.Equal(LoadOutcome.Success, saves.Load(reloaded, "slot1"), "loads from disk");
                    Assert.Near(12f, reloaded.Player.Health, 0.01f, "the newest write won");
                }
                finally
                {
                    if (System.IO.Directory.Exists(directory))
                    {
                        System.IO.Directory.Delete(directory, true);
                    }
                }
            });

            runner.Test("a slot id cannot escape the save directory", () =>
            {
                string directory = System.IO.Path.Combine(
                    System.IO.Path.GetTempPath(), "islebound_tests_" + System.Guid.NewGuid().ToString("N"));

                try
                {
                    FileSaveStorage storage = new FileSaveStorage(directory);
                    storage.Write("../../escaped", "{}");

                    Assert.Equal(
                        1,
                        System.IO.Directory.GetFiles(directory, "*.json").Length,
                        "the write stayed inside the save directory");
                }
                finally
                {
                    if (System.IO.Directory.Exists(directory))
                    {
                        System.IO.Directory.Delete(directory, true);
                    }
                }
            });
        }

        /// <summary>A session with a little of everything, so a round-trip exercises each block.</summary>
        private static GameSession BuildSession()
        {
            GameSession session = new GameSession(
                new FakeEnvironmentProbe(), new IslandWorld(2024u), new PlayerState());

            InteractionTests.RegisterCoastFaction(session);

            session.Player.Inventory.Add("wood", 12);
            session.Player.Inventory.Add("stone", 5);
            session.Player.UnlockBlueprint("bp_drying_rack");
            session.GrantRelic(RelicIds.TideStone);
            session.Player.ApplyBuff(new Buff("cooked_fish", BuffEffect.HungerDecayMultiplier, 0.8f, 120f));

            session.Building.RegisterDefinition(
                new StructurePieceDefinition("foundation", StructurePieceType.Foundation)
                    .WithMaterial("wood", 4));
            session.Building.RegisterDefinition(
                new StructurePieceDefinition("wall", StructurePieceType.Wall).WithMaterial("wood", 2));

            ResourceNode tree = new ResourceNode("tree_1", "Palm", 5);
            tree.WithYield(ResourceYield.Always("wood", 2, 3));
            session.Interactables.Register(tree);

            LootChest chest = new LootChest("chest_1", "Driftwood Crate");
            chest.IsOneShot = true;
            chest.Contents.Add("rope", 2);
            session.Interactables.Register(chest);

            return session;
        }

        private static void PlaceHut(GameSession session)
        {
            PlayerState builder = BuildingTests.Stocked();

            PlacementResult foundation = session.Building.Place(
                "foundation", new Vec3(1.5f, 0f, -2.25f), new Vec3(0f, 90f, 0f), null, builder);

            session.Building.Place(
                "wall",
                new Vec3(1.5f, 1f, -2.25f),
                new Vec3(0f, 45f, 0f),
                new[] { foundation.Placed.InstanceId },
                builder);
        }

        private static void Advance(GameSession session)
        {
            for (int i = 0; i < 200; i++)
            {
                session.Tick(0.5f, Islebound.Core.Locomotion.MovementIntent.None);
            }
        }
    }
}
