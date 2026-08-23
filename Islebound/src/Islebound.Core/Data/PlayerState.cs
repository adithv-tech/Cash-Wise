using System;
using System.Collections.Generic;
using Islebound.Core.Maths;

namespace Islebound.Core.Data
{
    /// <summary>
    /// Authoritative player record. Field names mirror the <c>PlayerState</c> block of the GDD
    /// data spec (health, hunger, stamina, inventory, unlockedBlueprints, activeBuffs); the
    /// remaining fields are the transform and progression data the save system also has to carry.
    /// </summary>
    public sealed class PlayerState
    {
        public const float MaxVital = 100f;

        private readonly List<string> unlockedBlueprints = new List<string>();
        private readonly List<Buff> activeBuffs = new List<Buff>();
        private readonly HashSet<string> unlockedRelics = new HashSet<string>(StringComparer.Ordinal);

        public PlayerState() : this(new Inventory()) { }

        /// <summary>Overload for a non-default pack size — a starting satchel, a testing stub.</summary>
        public PlayerState(Inventory inventory)
        {
            Health = MaxVital;
            Hunger = MaxVital;
            Stamina = MaxVital;
            Inventory = inventory ?? new Inventory();
            Position = Vec3.Zero;
            FacingYawDegrees = 0f;
        }

        public float Health { get; set; }

        public float Hunger { get; set; }

        public float Stamina { get; set; }

        public Inventory Inventory { get; private set; }

        public Vec3 Position { get; set; }

        /// <summary>Yaw only — pitch is camera-side and never persisted.</summary>
        public float FacingYawDegrees { get; set; }

        public bool IsAlive { get { return Health > 0f; } }

        public IReadOnlyList<string> UnlockedBlueprints { get { return unlockedBlueprints; } }

        public IReadOnlyList<Buff> ActiveBuffs { get { return activeBuffs; } }

        public IEnumerable<string> UnlockedRelics { get { return unlockedRelics; } }

        public bool UnlockBlueprint(string blueprintId)
        {
            if (string.IsNullOrEmpty(blueprintId) || unlockedBlueprints.Contains(blueprintId))
            {
                return false;
            }

            unlockedBlueprints.Add(blueprintId);
            return true;
        }

        public bool HasBlueprint(string blueprintId)
        {
            return !string.IsNullOrEmpty(blueprintId) && unlockedBlueprints.Contains(blueprintId);
        }

        public bool UnlockRelic(string relicId)
        {
            return !string.IsNullOrEmpty(relicId) && unlockedRelics.Add(relicId);
        }

        public bool HasRelic(string relicId)
        {
            return !string.IsNullOrEmpty(relicId) && unlockedRelics.Contains(relicId);
        }

        /// <summary>Applies a buff, refreshing the duration when one of the same id is already running.</summary>
        public void ApplyBuff(Buff buff)
        {
            if (buff == null || string.IsNullOrEmpty(buff.BuffId))
            {
                return;
            }

            for (int i = 0; i < activeBuffs.Count; i++)
            {
                if (string.Equals(activeBuffs[i].BuffId, buff.BuffId, StringComparison.Ordinal))
                {
                    activeBuffs[i] = buff;
                    return;
                }
            }

            activeBuffs.Add(buff);
        }

        public bool RemoveBuff(string buffId)
        {
            for (int i = 0; i < activeBuffs.Count; i++)
            {
                if (string.Equals(activeBuffs[i].BuffId, buffId, StringComparison.Ordinal))
                {
                    activeBuffs.RemoveAt(i);
                    return true;
                }
            }

            return false;
        }

        /// <summary>Ticks buff timers and drops the expired ones. Called once per frame by the vitals system.</summary>
        public void TickBuffs(float deltaSeconds)
        {
            for (int i = activeBuffs.Count - 1; i >= 0; i--)
            {
                Buff buff = activeBuffs[i];
                if (buff.IsPermanent)
                {
                    continue;
                }

                // Compare the new value directly rather than going through IsExpired: a timer
                // that steps past zero lands on a negative, which is the encoding for
                // "permanent" — reading it back would make expiring buffs immortal.
                float remaining = buff.RemainingSeconds - deltaSeconds;
                if (remaining <= 0f)
                {
                    activeBuffs.RemoveAt(i);
                }
                else
                {
                    buff.RemainingSeconds = remaining;
                }
            }
        }

        /// <summary>Save-system entry point; skips the duration refresh so state loads verbatim.</summary>
        public void RestoreBuff(Buff buff)
        {
            if (buff != null && !string.IsNullOrEmpty(buff.BuffId))
            {
                activeBuffs.Add(buff);
            }
        }

        public void ClearTransientState()
        {
            activeBuffs.Clear();
            unlockedBlueprints.Clear();
            unlockedRelics.Clear();
            Inventory.Clear();
        }
    }
}
