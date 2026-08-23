using System.Collections.Generic;
using Islebound.Core.Building;
using Islebound.Core.Data;
using Islebound.Core.Factions;
using Islebound.Core.Interaction;
using Islebound.Core.Locomotion;
using Islebound.Core.Maths;
using Islebound.Core.World;

namespace Islebound.Core.Serialization
{
    /// <summary>
    /// Converts a <see cref="GameSession"/> to and from the JSON save format.
    ///
    /// The <c>PlayerState</c> and <c>IslandWorld</c> blocks are written exactly as the GDD data
    /// spec names them (health, hunger, stamina, inventory, unlockedBlueprints, activeBuffs;
    /// timeOfDay, currentWeather, windDirection, windSpeed, activeFactions with factionID,
    /// reputationScore and unlockedTrades), so the file is readable against the design document.
    /// Everything the runtime additionally needs — placed structures, per-node harvest progress,
    /// RNG state — sits alongside them rather than inside them.
    ///
    /// Loading is defensive throughout: a missing or malformed field falls back to the live
    /// value rather than throwing, so a save from an older build still opens.
    /// </summary>
    public static class SaveGameSerializer
    {
        /// <summary>Bumped whenever the schema changes; <see cref="Migrate"/> handles older files.</summary>
        public const int CurrentVersion = 1;

        public static JsonValue Capture(GameSession session, string saveName)
        {
            JsonValue root = JsonValue.NewObject();
            root.Set("version", CurrentVersion);
            root.Set("saveName", saveName ?? "islebound");
            root.Set("savedAtUtc", System.DateTime.UtcNow.ToString("o", System.Globalization.CultureInfo.InvariantCulture));

            root.Set("PlayerState", CapturePlayer(session));
            root.Set("IslandWorld", CaptureWorld(session.World));
            root.Set("structures", CaptureStructures(session.Building));
            root.Set("interactables", CaptureInteractables(session.Interactables));

            return root;
        }

        public static void Restore(GameSession session, JsonValue root)
        {
            if (session == null || root == null || root.Type != JsonType.Object)
            {
                return;
            }

            root = Migrate(root);

            RestorePlayer(session, root["PlayerState"]);
            RestoreWorld(session.World, root["IslandWorld"]);
            RestoreStructures(session.Building, root["structures"]);
            RestoreInteractables(session.Interactables, root["interactables"]);

            // Unlocks are rebuilt from reputation rather than trusted from the file, so a save
            // stays valid when designers retune the reputation ladder between builds.
            session.World.Factions.RevalidateUnlocks(session.Player);
            session.Abilities.Refresh();
        }

        /// <summary>
        /// Upgrades an older document in place. Each step moves the file forward exactly one
        /// version so migrations compose instead of having to know every past shape.
        /// </summary>
        public static JsonValue Migrate(JsonValue root)
        {
            int version = root["version"].AsInt(0);

            // Version 0 was the pre-release layout with no explicit version stamp.
            if (version < 1)
            {
                root.Set("version", 1);
            }

            return root;
        }

        private static JsonValue CapturePlayer(GameSession session)
        {
            PlayerState player = session.Player;
            JsonValue node = JsonValue.NewObject();

            node.Set("health", player.Health);
            node.Set("hunger", player.Hunger);
            node.Set("stamina", player.Stamina);
            node.Set("inventory", CaptureInventory(player.Inventory));
            node.Set("unlockedBlueprints", CaptureStrings(player.UnlockedBlueprints));
            node.Set("activeBuffs", CaptureBuffs(player.ActiveBuffs));

            JsonValue relics = JsonValue.NewArray();
            foreach (string relicId in player.UnlockedRelics)
            {
                relics.Add(JsonValue.From(relicId));
            }

            node.Set("unlockedRelics", relics);
            node.Set("position", CaptureVec3(player.Position));
            node.Set("facingYaw", player.FacingYawDegrees);
            node.Set("locomotionState", session.Motor.Current.ToString());
            node.Set("breath", session.Motor.Breath);

            return node;
        }

        private static void RestorePlayer(GameSession session, JsonValue node)
        {
            if (node.Type != JsonType.Object)
            {
                return;
            }

            PlayerState player = session.Player;
            player.ClearTransientState();

            player.Health = node["health"].AsFloat(player.Health);
            player.Hunger = node["hunger"].AsFloat(player.Hunger);
            player.Stamina = node["stamina"].AsFloat(player.Stamina);
            player.Position = RestoreVec3(node["position"], player.Position);
            player.FacingYawDegrees = node["facingYaw"].AsFloat(player.FacingYawDegrees);

            foreach (JsonValue stack in node["inventory"].Items)
            {
                player.Inventory.RestoreStack(new ItemStack(
                    stack["itemId"].AsString(string.Empty),
                    stack["quantity"].AsInt(0),
                    stack["durability"].AsFloat(1f)));
            }

            foreach (JsonValue blueprint in node["unlockedBlueprints"].Items)
            {
                player.UnlockBlueprint(blueprint.AsString(null));
            }

            foreach (JsonValue relic in node["unlockedRelics"].Items)
            {
                player.UnlockRelic(relic.AsString(null));
            }

            foreach (JsonValue buff in node["activeBuffs"].Items)
            {
                player.RestoreBuff(new Buff(
                    buff["buffId"].AsString(string.Empty),
                    ParseBuffEffect(buff["effect"].AsString(null)),
                    buff["magnitude"].AsFloat(1f),
                    buff["remainingSeconds"].AsFloat(0f)));
            }

            session.Motor.ForceState(ParseLocomotionState(
                node["locomotionState"].AsString(null), session.Motor.Current));
            session.Motor.Breath = node["breath"].AsFloat(session.Motor.MaxBreath);
        }

        private static JsonValue CaptureWorld(IslandWorld world)
        {
            JsonValue node = JsonValue.NewObject();

            node.Set("timeOfDay", world.TimeOfDay);
            node.Set("dayNumber", world.Clock.DayNumber);
            node.Set("currentWeather", world.CurrentWeather.ToString());
            node.Set("weatherSecondsRemaining", world.Weather.SecondsRemaining);
            node.Set("windDirection", CaptureVec3Array(world.WindDirection));
            node.Set("windSpeed", world.WindSpeed);
            node.Set("seed", world.Seed);
            node.Set("randomState", world.Random.State);
            node.Set("activeFactions", CaptureFactions(world.Factions));

            return node;
        }

        private static void RestoreWorld(IslandWorld world, JsonValue node)
        {
            if (node.Type != JsonType.Object)
            {
                return;
            }

            world.RestoreSeed(node["seed"].AsUInt(world.Seed), node["randomState"].AsUInt(world.Random.State));
            world.Clock.Restore(node["timeOfDay"].AsFloat(world.TimeOfDay), node["dayNumber"].AsInt(1));

            world.Weather.Force(
                ParseWeather(node["currentWeather"].AsString(null), world.CurrentWeather),
                node["weatherSecondsRemaining"].AsFloat(0f));

            // Wind must be restored after weather: its speed is stored post-multiplier, so the
            // weather scaling has to be in place before it is divided back out.
            world.Wind.WeatherMultiplier = world.Weather.Profile.WindSpeedMultiplier;
            world.Wind.Restore(
                RestoreVec3Array(node["windDirection"], world.WindDirection),
                node["windSpeed"].AsFloat(world.WindSpeed));

            RestoreFactions(world.Factions, node["activeFactions"]);
        }

        private static JsonValue CaptureFactions(FactionRegistry registry)
        {
            JsonValue array = JsonValue.NewArray();

            foreach (FactionState state in registry.States)
            {
                JsonValue node = JsonValue.NewObject();
                node.Set("factionID", state.FactionId);
                node.Set("reputationScore", state.Reputation);
                node.Set("unlockedTrades", CaptureStrings(state.UnlockedTrades));
                node.Set("unlockedBlueprints", CaptureStrings(state.UnlockedBlueprints));
                node.Set("currentTierId", state.CurrentTierId);
                array.Add(node);
            }

            return array;
        }

        private static void RestoreFactions(FactionRegistry registry, JsonValue array)
        {
            foreach (JsonValue node in array.Items)
            {
                string factionId = node["factionID"].AsString(null);
                if (string.IsNullOrEmpty(factionId))
                {
                    continue;
                }

                FactionState state = registry.GetOrCreateState(factionId);
                state.Reputation = node["reputationScore"].AsFloat(0f);
                state.CurrentTierId = node["currentTierId"].AsString(null);

                foreach (JsonValue trade in node["unlockedTrades"].Items)
                {
                    state.GrantTrade(trade.AsString(null));
                }

                foreach (JsonValue blueprint in node["unlockedBlueprints"].Items)
                {
                    state.GrantBlueprint(blueprint.AsString(null));
                }
            }
        }

        private static JsonValue CaptureStructures(BuildingSystem building)
        {
            JsonValue array = JsonValue.NewArray();

            foreach (PlacedStructure structure in building.Structures)
            {
                JsonValue node = JsonValue.NewObject();
                node.Set("instanceId", structure.InstanceId);
                node.Set("pieceId", structure.PieceId);
                node.Set("position", CaptureVec3(structure.Position));
                node.Set("rotation", CaptureVec3(structure.Rotation));
                node.Set("scale", CaptureVec3(structure.Scale));
                node.Set("health", structure.Health);
                node.Set("connections", CaptureStrings(structure.Connections));
                array.Add(node);
            }

            return array;
        }

        private static void RestoreStructures(BuildingSystem building, JsonValue array)
        {
            if (array.Type != JsonType.Array)
            {
                return;
            }

            building.Clear();

            foreach (JsonValue node in array.Items)
            {
                string instanceId = node["instanceId"].AsString(null);
                string pieceId = node["pieceId"].AsString(null);

                if (string.IsNullOrEmpty(instanceId) || string.IsNullOrEmpty(pieceId))
                {
                    continue;
                }

                PlacedStructure structure = new PlacedStructure(instanceId, pieceId);
                structure.Position = RestoreVec3(node["position"], Vec3.Zero);
                structure.Rotation = RestoreVec3(node["rotation"], Vec3.Zero);
                structure.Scale = RestoreVec3(node["scale"], Vec3.One);
                structure.Health = node["health"].AsFloat(100f);

                foreach (JsonValue connection in node["connections"].Items)
                {
                    structure.Connect(connection.AsString(null));
                }

                building.Restore(structure);
            }

            // Stability is recomputed rather than stored: it is derived data, and recomputing
            // keeps a loaded base consistent with any retuning of the solver.
            building.ResolveStability();
        }

        private static JsonValue CaptureInteractables(InteractionResolver resolver)
        {
            JsonValue array = JsonValue.NewArray();

            foreach (IInteractable interactable in resolver.All)
            {
                JsonValue node = JsonValue.NewObject();
                node.Set("id", interactable.InteractableId);

                ResourceNode resourceNode = interactable as ResourceNode;
                if (resourceNode != null)
                {
                    node.Set("kind", "resourceNode");
                    node.Set("hitsRemaining", resourceNode.HitsRemaining);
                    node.Set("respawnTimer", resourceNode.RespawnTimer);
                    array.Add(node);
                    continue;
                }

                LootChest chest = interactable as LootChest;
                if (chest != null)
                {
                    node.Set("kind", "chest");
                    node.Set("looted", chest.HasBeenLooted);
                    node.Set("contents", CaptureInventory(chest.Contents));
                    array.Add(node);
                    continue;
                }

                IslanderNpc npc = interactable as IslanderNpc;
                if (npc != null)
                {
                    node.Set("kind", "npc");
                    node.Set("recruited", npc.IsRecruited);
                    node.Set("lastGreetedDay", npc.LastGreetedDay);
                    node.Set("questComplete", npc.ActiveQuest != null && npc.ActiveQuest.IsComplete);
                    array.Add(node);
                    continue;
                }

                WaystoneMonolith waystone = interactable as WaystoneMonolith;
                if (waystone != null)
                {
                    node.Set("kind", "waystone");
                    node.Set("attuned", waystone.IsAttuned);
                    array.Add(node);
                    continue;
                }

                BuildSocket socket = interactable as BuildSocket;
                if (socket != null)
                {
                    node.Set("kind", "buildSocket");
                    node.Set("occupied", socket.IsOccupied);
                    array.Add(node);
                }
            }

            return array;
        }

        private static void RestoreInteractables(InteractionResolver resolver, JsonValue array)
        {
            foreach (JsonValue node in array.Items)
            {
                IInteractable interactable = resolver.Get(node["id"].AsString(null));
                if (interactable == null)
                {
                    // The object is not streamed in yet; the streaming layer will re-apply this
                    // entry when the island loads.
                    continue;
                }

                ResourceNode resourceNode = interactable as ResourceNode;
                if (resourceNode != null)
                {
                    resourceNode.Restore(
                        node["hitsRemaining"].AsInt(resourceNode.MaxHits),
                        node["respawnTimer"].AsFloat(0f));
                    continue;
                }

                LootChest chest = interactable as LootChest;
                if (chest != null)
                {
                    chest.Contents.Clear();
                    foreach (JsonValue stack in node["contents"].Items)
                    {
                        chest.Contents.RestoreStack(new ItemStack(
                            stack["itemId"].AsString(string.Empty),
                            stack["quantity"].AsInt(0),
                            stack["durability"].AsFloat(1f)));
                    }

                    chest.Restore(node["looted"].AsBool(false));
                    continue;
                }

                IslanderNpc npc = interactable as IslanderNpc;
                if (npc != null)
                {
                    npc.Restore(
                        node["recruited"].AsBool(false),
                        node["lastGreetedDay"].AsInt(0),
                        node["questComplete"].AsBool(false));
                    continue;
                }

                WaystoneMonolith waystone = interactable as WaystoneMonolith;
                if (waystone != null)
                {
                    waystone.Restore(node["attuned"].AsBool(false));
                    continue;
                }

                BuildSocket socket = interactable as BuildSocket;
                if (socket != null)
                {
                    socket.Restore(node["occupied"].AsBool(false));
                }
            }
        }

        private static JsonValue CaptureInventory(Inventory inventory)
        {
            JsonValue array = JsonValue.NewArray();

            for (int i = 0; i < inventory.Stacks.Count; i++)
            {
                ItemStack stack = inventory.Stacks[i];
                JsonValue node = JsonValue.NewObject();
                node.Set("itemId", stack.ItemId);
                node.Set("quantity", stack.Quantity);
                node.Set("durability", stack.Durability);
                array.Add(node);
            }

            return array;
        }

        private static JsonValue CaptureBuffs(IReadOnlyList<Buff> buffs)
        {
            JsonValue array = JsonValue.NewArray();

            for (int i = 0; i < buffs.Count; i++)
            {
                JsonValue node = JsonValue.NewObject();
                node.Set("buffId", buffs[i].BuffId);
                node.Set("effect", buffs[i].Effect.ToString());
                node.Set("magnitude", buffs[i].Magnitude);
                node.Set("remainingSeconds", buffs[i].RemainingSeconds);
                array.Add(node);
            }

            return array;
        }

        private static JsonValue CaptureStrings(IReadOnlyList<string> values)
        {
            JsonValue array = JsonValue.NewArray();

            for (int i = 0; i < values.Count; i++)
            {
                array.Add(JsonValue.From(values[i]));
            }

            return array;
        }

        private static JsonValue CaptureVec3(Vec3 value)
        {
            JsonValue node = JsonValue.NewObject();
            node.Set("x", value.X);
            node.Set("y", value.Y);
            node.Set("z", value.Z);
            return node;
        }

        private static Vec3 RestoreVec3(JsonValue node, Vec3 fallback)
        {
            if (node.Type != JsonType.Object)
            {
                return fallback;
            }

            return new Vec3(
                node["x"].AsFloat(fallback.X),
                node["y"].AsFloat(fallback.Y),
                node["z"].AsFloat(fallback.Z));
        }

        /// <summary>Wind is written as the [x, y, z] array the data spec shows.</summary>
        private static JsonValue CaptureVec3Array(Vec3 value)
        {
            JsonValue array = JsonValue.NewArray();
            array.Add(JsonValue.From(value.X));
            array.Add(JsonValue.From(value.Y));
            array.Add(JsonValue.From(value.Z));
            return array;
        }

        private static Vec3 RestoreVec3Array(JsonValue node, Vec3 fallback)
        {
            if (node.Type != JsonType.Array || node.Count < 3)
            {
                return fallback;
            }

            return new Vec3(
                node[0].AsFloat(fallback.X),
                node[1].AsFloat(fallback.Y),
                node[2].AsFloat(fallback.Z));
        }

        private static WeatherState ParseWeather(string value, WeatherState fallback)
        {
            if (string.IsNullOrEmpty(value))
            {
                return fallback;
            }

            try
            {
                return (WeatherState)System.Enum.Parse(typeof(WeatherState), value, true);
            }
            catch (System.ArgumentException)
            {
                return fallback;
            }
        }

        private static LocomotionState ParseLocomotionState(string value, LocomotionState fallback)
        {
            if (string.IsNullOrEmpty(value))
            {
                return fallback;
            }

            try
            {
                return (LocomotionState)System.Enum.Parse(typeof(LocomotionState), value, true);
            }
            catch (System.ArgumentException)
            {
                return fallback;
            }
        }

        private static BuffEffect ParseBuffEffect(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return BuffEffect.None;
            }

            try
            {
                return (BuffEffect)System.Enum.Parse(typeof(BuffEffect), value, true);
            }
            catch (System.ArgumentException)
            {
                return BuffEffect.None;
            }
        }
    }
}
