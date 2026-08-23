using Islebound.Core.Building;
using Islebound.Core.Factions;
using Islebound.Core.Interaction;
using Islebound.Core.Maths;
using Islebound.Core.Npc;

namespace Islebound.Core.Content
{
    /// <summary>
    /// A small slice of authored content: the coastal faction from the design document's data
    /// example, a starter build kit, and a handful of interactables.
    ///
    /// This is example data, not a content pipeline — shipping content belongs in ScriptableObjects
    /// or data tables. It exists so a fresh session has something in it, and so the demo and the
    /// tests exercise realistic values rather than empty registries.
    /// </summary>
    public static class SampleContent
    {
        public const string CoastalFactionId = "Islander_Coasts";
        public const string RuinkeeperFactionId = "Ruinkeepers_Highland";

        public static void Populate(GameSession session)
        {
            RegisterFactions(session);
            RegisterBuildKit(session);
            RegisterIsland(session);
        }

        public static void RegisterFactions(GameSession session)
        {
            FactionDefinition coasts = new FactionDefinition(CoastalFactionId, "Coastal Islanders");
            coasts.AddTier(new FactionTier(
                "coasts_welcomed", 25,
                new[] { "Tier1_Tools", "Tropical_Seeds" },
                new[] { "bp_drying_rack" },
                null));
            coasts.AddTier(new FactionTier(
                "coasts_trusted", 55,
                new[] { "Tier2_Sailcloth" },
                new[] { "bp_outrigger", "bp_stilt_house" },
                new[] { "skill_fishing" }));
            coasts.AddTier(new FactionTier(
                "coasts_kin", 85,
                new[] { "Tier3_Deepwater" },
                new[] { "bp_longhouse" },
                new[] { "skill_shipwright" }));
            session.World.Factions.Register(coasts);

            FactionDefinition ruinkeepers =
                new FactionDefinition(RuinkeeperFactionId, "Highland Ruinkeepers");
            ruinkeepers.AddTier(new FactionTier(
                "ruin_tolerated", 30,
                new[] { "Tier1_Glyphs" },
                new[] { "bp_stone_hearth" },
                null));
            ruinkeepers.AddTier(new FactionTier(
                "ruin_initiate", 70,
                new[] { "Tier2_Resonators" },
                new[] { "bp_waystone_shrine" },
                new[] { "skill_glyphwright" }));
            session.World.Factions.Register(ruinkeepers);
        }

        public static void RegisterBuildKit(GameSession session)
        {
            BuildingSystem building = session.Building;

            building.RegisterDefinition(
                new StructurePieceDefinition("foundation_palm", StructurePieceType.Foundation)
                    .WithMaterial("wood", 4));

            building.RegisterDefinition(
                new StructurePieceDefinition("wall_palm", StructurePieceType.Wall)
                    .WithMaterial("wood", 2));

            building.RegisterDefinition(
                new StructurePieceDefinition("floor_palm", StructurePieceType.Floor)
                    .WithMaterial("wood", 3));

            building.RegisterDefinition(
                new StructurePieceDefinition("pillar_palm", StructurePieceType.Pillar)
                    .WithMaterial("wood", 2));

            StructurePieceDefinition roof =
                new StructurePieceDefinition("roof_thatch", StructurePieceType.Roof)
                    .WithMaterial("fibre", 6);
            roof.RequiredBlueprintId = "bp_drying_rack";
            building.RegisterDefinition(roof);

            building.RegisterDefinition(
                new StructurePieceDefinition("farmplot", StructurePieceType.Farmplot)
                    .WithMaterial("wood", 2));
        }

        public static void RegisterIsland(GameSession session)
        {
            ResourceNode palm = new ResourceNode("palm_01", "Palm Tree", 5);
            palm.Position = new Vec3(6f, 0f, 3f);
            palm.HarvestVerb = "Chop";
            palm.WithYield(ResourceYield.Always("wood", 2, 3));
            palm.WithYield(new ResourceYield("coconut", 1, 1, 0.35f));
            session.Interactables.Register(palm);

            ResourceNode outcrop = new ResourceNode("stone_01", "Basalt Outcrop", 6);
            outcrop.Position = new Vec3(-4f, 0f, 9f);
            outcrop.HarvestVerb = "Mine";
            outcrop.RequiredToolTier = 1;
            outcrop.StaminaPerHit = 11f;
            outcrop.WithYield(ResourceYield.Always("stone", 2, 4));
            outcrop.WithYield(new ResourceYield("iron_ore", 1, 2, 0.2f));
            session.Interactables.Register(outcrop);

            LootChest crate = new LootChest("crate_01", "Washed-Up Crate");
            crate.Position = new Vec3(2f, 0f, -5f);
            crate.IsOneShot = true;
            crate.Contents.Add("rope", 3);
            crate.Contents.Add("item_glider", 1);
            session.Interactables.Register(crate);

            LootChest reliquary = new LootChest("reliquary_01", "Sealed Reliquary");
            reliquary.Position = new Vec3(-18f, 4f, 22f);
            reliquary.IsOneShot = true;
            reliquary.RequiredRelicId = Progression.RelicIds.WindHarness;
            reliquary.Contents.Add("ancient_alloy", 2);
            session.Interactables.Register(reliquary);

            IslanderNpc maru = new IslanderNpc("npc_maru", "Elder Maru", CoastalFactionId);
            maru.Position = new Vec3(8f, 0f, -2f);
            maru.Schedule = ScheduleGraph.CreateDefault(VillagerTask.Crafting);

            NpcQuest firstQuest = new NpcQuest("q_driftwood", "driftwood", 5, 20f);
            firstQuest.RewardBlueprintId = "bp_drying_rack";
            firstQuest.RewardItemId = "item_axe";
            firstQuest.RewardItemQuantity = 1;
            maru.ActiveQuest = firstQuest;

            maru.WithOffer(new TradeOffer("Tier1_Tools", "stone", 8, "item_pick", 1));
            maru.WithOffer(new TradeOffer("Tropical_Seeds", "coconut", 2, "seed_taro", 4));
            session.Interactables.Register(maru);

            WaystoneMonolith monolith = new WaystoneMonolith("waystone_01", "Coastal Monolith");
            monolith.Position = new Vec3(-12f, 1f, 14f);
            monolith.ArrivalPoint = new Vec3(-12f, 1f, 16f);
            session.Interactables.Register(monolith);
        }
    }
}
