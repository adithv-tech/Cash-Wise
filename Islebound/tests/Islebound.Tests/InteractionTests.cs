using Islebound.Core;
using Islebound.Core.Building;
using Islebound.Core.Data;
using Islebound.Core.Factions;
using Islebound.Core.Interaction;
using Islebound.Core.Maths;
using Islebound.Core.Progression;
using Islebound.Core.World;

namespace Islebound.Tests
{
    public static class InteractionTests
    {
        public static void Run(TestRunner runner)
        {
            runner.Suite("Interaction — the IInteractable contract");

            runner.Test("harvesting yields items and spends stamina", () =>
            {
                GameSession session = NewSession();
                ResourceNode tree = Tree();
                session.Interactables.Register(tree);

                float staminaBefore = session.Player.Stamina;
                InteractionResult result = tree.Interact(session.Context);

                Assert.True(result.Success, "the swing landed");
                Assert.Greater(session.Player.Inventory.CountOf("wood"), 0f, "wood was collected");
                Assert.Less(session.Player.Stamina, staminaBefore, "the swing cost stamina");
                Assert.Equal(4, tree.HitsRemaining, "the node took a hit");
            });

            runner.Test("a node depletes and respawns on its timer", () =>
            {
                GameSession session = NewSession();
                ResourceNode tree = Tree();
                tree.RespawnSeconds = 10f;

                for (int i = 0; i < 5; i++)
                {
                    session.Player.Stamina = 100f;
                    tree.Interact(session.Context);
                }

                Assert.True(tree.IsDepleted, "the node is spent");
                Assert.False(tree.IsAvailable(session.Context), "and no longer prompts");

                tree.Tick(11f);
                Assert.False(tree.IsDepleted, "it regrew");
                Assert.Equal(5, tree.HitsRemaining, "at full health");
            });

            runner.Test("a node refuses a tool that is too weak", () =>
            {
                GameSession session = NewSession();
                ResourceNode vein = new ResourceNode("ore_1", "Iron Vein", 3);
                vein.RequiredToolTier = 2;
                vein.WithYield(ResourceYield.Always("iron", 1, 1));

                session.Context.EquippedToolTier = 1;
                InteractionResult refused = vein.Interact(session.Context);
                Assert.False(refused.Success, "the pick bounces off");
                Assert.Equal(InteractionFailure.MissingTool, refused.Failure, "reported as a tool gate");

                session.Context.EquippedToolTier = 2;
                Assert.True(vein.Interact(session.Context).Success, "a better pick works");
            });

            runner.Test("a swing that cannot be paid for does not land", () =>
            {
                GameSession session = NewSession();
                ResourceNode tree = Tree();
                session.Player.Stamina = 1f;

                InteractionResult result = tree.Interact(session.Context);

                Assert.False(result.Success, "refused");
                Assert.Equal(InteractionFailure.InsufficientStamina, result.Failure, "for want of stamina");
                Assert.Equal(5, tree.HitsRemaining, "and the node is untouched");
            });

            runner.Test("overflow is reported rather than deleted", () =>
            {
                // One slot, and it is already full of something else.
                PlayerState cramped = new PlayerState(new Inventory(1, 1));
                cramped.Inventory.Add("stone", 1);

                GameSession tight = new GameSession(
                    new FakeEnvironmentProbe(), new IslandWorld(3u), cramped);

                ResourceNode tree = Tree();
                InteractionResult result = tree.Interact(tight.Context);

                Assert.Equal(InteractionFailure.InventoryFull, result.Failure, "the pack is full");
                Assert.Greater(result.ItemsOverflowed.Count, 0, "the yield is handed back to be dropped");
            });

            runner.Test("a chest empties into the pack and stays empty", () =>
            {
                GameSession session = NewSession();
                LootChest chest = new LootChest("chest_1", "Driftwood Crate");
                chest.IsOneShot = true;
                chest.Contents.Add("rope", 3);

                InteractionResult result = chest.Interact(session.Context);

                Assert.True(result.Success, "opened");
                Assert.Equal(3, session.Player.Inventory.CountOf("rope"), "contents transferred");
                Assert.True(chest.HasBeenLooted, "marked looted");
                Assert.False(chest.IsAvailable(session.Context), "and stops prompting");
            });

            runner.Test("a relic-sealed chest stays shut until the relic is claimed", () =>
            {
                GameSession session = NewSession();
                LootChest reliquary = new LootChest("chest_2", "Sealed Reliquary");
                reliquary.RequiredRelicId = RelicIds.TideStone;
                reliquary.Contents.Add("pearl", 1);

                Assert.False(reliquary.Interact(session.Context).Success, "sealed");
                Assert.False(reliquary.GetPrompt(session.Context).IsEnabled, "and says so in the prompt");

                session.GrantRelic(RelicIds.TideStone);
                Assert.True(reliquary.Interact(session.Context).Success, "opens with the relic");
            });

            runner.Test("focus follows what the player is looking at, not just proximity", () =>
            {
                GameSession session = NewSession();

                ResourceNode near = Tree();
                near.Position = new Vec3(0f, 0f, -1.5f);

                LootChest ahead = new LootChest("chest_ahead", "Crate");
                ahead.Position = new Vec3(0f, 0f, 2f);
                ahead.Contents.Add("rope", 1);

                session.Interactables.Register(near);
                session.Interactables.Register(ahead);

                session.Context.PlayerPosition = Vec3.Zero;
                session.Context.PlayerForward = new Vec3(0f, 0f, 1f);

                IInteractable focus = session.Interactables.UpdateFocus(session.Context);
                Assert.NotNull(focus, "something is focused");
                Assert.Equal("chest_ahead", focus.InteractableId, "the one being looked at wins");
            });

            runner.Test("nothing out of range is focused", () =>
            {
                GameSession session = NewSession();
                ResourceNode distant = Tree();
                distant.Position = new Vec3(0f, 0f, 40f);
                session.Interactables.Register(distant);

                session.Context.PlayerPosition = Vec3.Zero;
                session.Context.PlayerForward = new Vec3(0f, 0f, 1f);

                Assert.Null(session.Interactables.UpdateFocus(session.Context), "out of reach");
                Assert.Equal(
                    InteractionFailure.Unavailable,
                    session.Interactables.InteractWithFocus(session.Context).Failure,
                    "and interacting reports nothing there");
            });

            runner.Test("an islander turns in a quest for reputation and a blueprint", () =>
            {
                GameSession session = NewSession();
                RegisterCoastFaction(session);

                IslanderNpc elder = new IslanderNpc("npc_elder", "Elder Maru", "Islander_Coasts");
                NpcQuest quest = new NpcQuest("q_driftwood", "driftwood", 5, 20f);
                quest.RewardBlueprintId = "bp_fishing_hut";
                elder.ActiveQuest = quest;

                session.Player.Inventory.Add("driftwood", 5);
                InteractionResult result = elder.Interact(session.Context);

                Assert.True(result.Success, "the elder accepts");
                Assert.Equal(0, session.Player.Inventory.CountOf("driftwood"), "the driftwood was handed over");
                Assert.Near(20f, session.World.Factions.GetReputation("Islander_Coasts"), 0.01f, "reputation rose");
                Assert.True(session.Player.HasBlueprint("bp_fishing_hut"), "the blueprint was granted");
            });

            runner.Test("greeting pays once per day", () =>
            {
                GameSession session = NewSession();
                RegisterCoastFaction(session);

                IslanderNpc fisher = new IslanderNpc("npc_fisher", "Nera", "Islander_Coasts");
                fisher.GreetingReputationGain = 1f;

                fisher.Interact(session.Context);
                fisher.Interact(session.Context);
                fisher.Interact(session.Context);

                Assert.Near(
                    1f,
                    session.World.Factions.GetReputation("Islander_Coasts"),
                    0.01f,
                    "small talk cannot be farmed");
            });

            runner.Test("trading requires the faction tier that unlocks it", () =>
            {
                GameSession session = NewSession();
                RegisterCoastFaction(session);

                IslanderNpc trader = new IslanderNpc("npc_trader", "Bo", "Islander_Coasts");
                trader.WithOffer(new TradeOffer("Tier1_Tools", "wood", 5, "item_axe", 1));

                session.Player.Inventory.Add("wood", 5);

                // Below the tier threshold the offer is invisible, so this falls through to talk.
                trader.Interact(session.Context);
                Assert.Equal(5, session.Player.Inventory.CountOf("wood"), "no trade happened");

                session.World.Factions.AddReputation("Islander_Coasts", 25f, session.Player);
                trader.Interact(session.Context);

                Assert.Equal(0, session.Player.Inventory.CountOf("wood"), "the wood changed hands");
                Assert.Equal(1, session.Player.Inventory.CountOf("item_axe"), "and an axe came back");
            });

            runner.Test("a villager is recruited once trust is high enough", () =>
            {
                GameSession session = NewSession();
                RegisterCoastFaction(session);

                IslanderNpc mason = new IslanderNpc("npc_mason", "Tavi", "Islander_Coasts");
                mason.RecruitmentReputation = 60f;

                Assert.False(mason.TryRecruit(session.Context), "not yet");

                session.World.Factions.AddReputation("Islander_Coasts", 75f, session.Player);
                Assert.True(mason.TryRecruit(session.Context), "recruited");
                Assert.True(mason.IsRecruited, "and living in the village");
            });

            runner.Test("a waystone is inert until the Waystone Core is found", () =>
            {
                GameSession session = NewSession();
                WaystoneMonolith monolith = new WaystoneMonolith("way_1", "Coastal Monolith");

                Assert.False(monolith.Interact(session.Context).Success, "dormant");
                Assert.False(monolith.IsAttuned, "and unattuned");

                session.GrantRelic(RelicIds.WaystoneCore);

                bool attunedFired = false;
                monolith.Attuned += stone => attunedFired = true;

                Assert.True(monolith.Interact(session.Context).Success, "attunes with the core");
                Assert.True(monolith.IsAttuned, "the stone is live");
                Assert.True(attunedFired, "and the map was notified");
                Assert.True(session.Abilities.CanFastTravel, "fast travel is unlocked");
            });

            runner.Test("a build socket places a piece and then reports itself occupied", () =>
            {
                GameSession session = NewSession();
                session.Building.RegisterDefinition(
                    new StructurePieceDefinition("foundation_wood", StructurePieceType.Foundation)
                        .WithMaterial("wood", 4));

                session.Player.Inventory.Add("wood", 4);

                BuildSocket socket = new BuildSocket("socket_1", session.Building);
                socket.Accepting(StructurePieceType.Foundation);
                socket.SelectedPieceId = "foundation_wood";

                Assert.True(socket.Interact(session.Context).Success, "built");
                Assert.Equal(1, session.Building.Count, "the piece exists");
                Assert.Equal(0, session.Player.Inventory.CountOf("wood"), "materials were consumed");
                Assert.True(socket.IsOccupied, "the socket is taken");
                Assert.False(socket.IsAvailable(session.Context), "and stops prompting");
            });
        }

        internal static GameSession NewSession()
        {
            GameSession session = new GameSession(
                new FakeEnvironmentProbe(), new IslandWorld(77u), new PlayerState());
            session.Context.PlayerPosition = Vec3.Zero;
            session.Context.PlayerForward = new Vec3(0f, 0f, 1f);
            return session;
        }

        internal static void RegisterCoastFaction(GameSession session)
        {
            FactionDefinition coasts = new FactionDefinition("Islander_Coasts", "Coastal Islanders");
            coasts.AddTier(new FactionTier(
                "tier_1", 25, new[] { "Tier1_Tools", "Tropical_Seeds" }, new[] { "bp_drying_rack" }, null));
            coasts.AddTier(new FactionTier(
                "tier_2", 60, new[] { "Tier2_Sails" }, new[] { "bp_outrigger" }, new[] { "skill_fishing" }));

            session.World.Factions.Register(coasts);
        }

        private static ResourceNode Tree()
        {
            ResourceNode tree = new ResourceNode("tree_1", "Palm", 5);
            tree.HarvestVerb = "Chop";
            tree.StaminaPerHit = 8f;
            tree.WithYield(ResourceYield.Always("wood", 2, 3));
            return tree;
        }
    }
}
