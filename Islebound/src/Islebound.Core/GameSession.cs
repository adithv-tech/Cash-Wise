using System;
using Islebound.Core.Building;
using Islebound.Core.Data;
using Islebound.Core.Interaction;
using Islebound.Core.Locomotion;
using Islebound.Core.Progression;
using Islebound.Core.Survival;
using Islebound.Core.World;

namespace Islebound.Core
{
    /// <summary>
    /// Wires the systems together and drives them in the right order every frame. One object
    /// owns the whole simulation, which is what lets the Unity layer stay a thin adapter and lets
    /// tests run the real game loop head-less.
    ///
    /// Update order matters and is deliberate:
    /// world → locomotion → survival → interaction. The world sets the wind the pawn sails on;
    /// the pawn's chosen state determines the frame's stamina bill and activity level; survival
    /// applies that bill once; interaction focus is resolved last, against final positions.
    /// </summary>
    public sealed class GameSession
    {
        public GameSession(IEnvironmentProbe probe) : this(probe, new IslandWorld(), new PlayerState()) { }

        public GameSession(IEnvironmentProbe probe, IslandWorld world, PlayerState player)
        {
            if (probe == null) { throw new ArgumentNullException("probe"); }
            if (world == null) { throw new ArgumentNullException("world"); }
            if (player == null) { throw new ArgumentNullException("player"); }

            Probe = probe;
            World = world;
            Player = player;

            Vitals = new Vitals(player);
            Abilities = new AbilityLoadout(player);
            Motor = new CharacterMotor(player, Vitals, probe, world, Abilities);
            Interactables = new InteractionResolver();
            Building = new BuildingSystem();
            Context = new InteractionContext(player, Vitals, world, world.Factions);
        }

        public IEnvironmentProbe Probe { get; private set; }

        public PlayerState Player { get; private set; }

        public IslandWorld World { get; private set; }

        public Vitals Vitals { get; private set; }

        public AbilityLoadout Abilities { get; private set; }

        public CharacterMotor Motor { get; private set; }

        public InteractionResolver Interactables { get; private set; }

        public BuildingSystem Building { get; private set; }

        /// <summary>Reused every frame; the resolver only reads it.</summary>
        public InteractionContext Context { get; private set; }

        /// <summary>Advances one frame of simulation.</summary>
        public void Tick(float deltaSeconds, MovementIntent intent)
        {
            if (deltaSeconds <= 0f)
            {
                return;
            }

            World.Tick(deltaSeconds);
            Motor.Tick(deltaSeconds, intent);
            Vitals.Tick(deltaSeconds, Motor.BuildVitalsInput());

            TickInteractables(deltaSeconds);

            Context.DeltaSeconds = deltaSeconds;
            Context.PlayerPosition = Probe.Position;
            Context.PlayerForward = GroundForward(intent);
            Interactables.UpdateFocus(Context);
        }

        /// <summary>Interacts with whatever the player is currently focused on.</summary>
        public InteractionResult Interact()
        {
            return Interactables.InteractWithFocus(Context);
        }

        /// <summary>
        /// Claims a relic: unlocks it and rebuilds the derived ability numbers so the very next
        /// frame of locomotion already reflects it.
        /// </summary>
        public bool GrantRelic(string relicId)
        {
            if (!Player.UnlockRelic(relicId))
            {
                return false;
            }

            Abilities.Refresh();
            return true;
        }

        private void TickInteractables(float deltaSeconds)
        {
            foreach (IInteractable interactable in Interactables.All)
            {
                ResourceNode node = interactable as ResourceNode;
                if (node != null)
                {
                    node.Tick(deltaSeconds);
                }
            }
        }

        private static Islebound.Core.Maths.Vec3 GroundForward(MovementIntent intent)
        {
            float yaw = intent.CameraYawDegrees * Islebound.Core.Maths.MathUtil.Deg2Rad;
            return new Islebound.Core.Maths.Vec3(
                (float)System.Math.Sin(yaw), 0f, (float)System.Math.Cos(yaw));
        }
    }
}
