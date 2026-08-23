using System.Collections.Generic;
using Islebound.Core.Maths;
using Islebound.Core.World;

namespace Islebound.Core.Npc
{
    /// <summary>What a recruited villager is doing right now.</summary>
    public enum ScheduleActivity
    {
        Idle = 0,
        Work,
        Socialize,
        Sleep,
        Eat,
        TakeShelter
    }

    /// <summary>Jobs a recruited islander can be assigned in the settlement.</summary>
    public enum VillagerTask
    {
        Unassigned = 0,
        Farming,
        GuardDuty,
        Crafting,
        Fishing,
        Foraging
    }

    /// <summary>One block of the daily routine, running from <see cref="StartHour"/> until the next block.</summary>
    public struct ScheduleBlock
    {
        public float StartHour;
        public ScheduleActivity Activity;

        /// <summary>Named anchor the villager walks to — "field_north", "longhouse", "bunk_03".</summary>
        public string LocationTag;

        public ScheduleBlock(float startHour, ScheduleActivity activity, string locationTag)
        {
            StartHour = MathUtil.Repeat(startHour, DayNightCycle.HoursPerDay);
            Activity = activity;
            LocationTag = locationTag;
        }
    }

    /// <summary>
    /// A villager's daily routine: Work → Socialize → Sleep, as blocks on the 24-hour clock.
    ///
    /// Blocks are resolved by lookup rather than by ticking a state machine, so a villager who
    /// was streamed out for ten minutes snaps straight to the right activity on return instead of
    /// replaying the whole day. Weather can override the routine — nobody tends crops in a storm.
    /// </summary>
    public sealed class ScheduleGraph
    {
        private readonly List<ScheduleBlock> blocks = new List<ScheduleBlock>();

        public ScheduleGraph()
        {
            Task = VillagerTask.Unassigned;
        }

        /// <summary>The assigned settlement job, which colours what "Work" means.</summary>
        public VillagerTask Task { get; set; }

        public IReadOnlyList<ScheduleBlock> Blocks { get { return blocks; } }

        /// <summary>The default routine used by a newly recruited islander.</summary>
        public static ScheduleGraph CreateDefault(VillagerTask task)
        {
            ScheduleGraph graph = new ScheduleGraph();
            graph.Task = task;
            graph.AddBlock(new ScheduleBlock(6f, ScheduleActivity.Work, "worksite"));
            graph.AddBlock(new ScheduleBlock(12f, ScheduleActivity.Eat, "longhouse"));
            graph.AddBlock(new ScheduleBlock(13f, ScheduleActivity.Work, "worksite"));
            graph.AddBlock(new ScheduleBlock(18f, ScheduleActivity.Socialize, "firepit"));
            graph.AddBlock(new ScheduleBlock(22f, ScheduleActivity.Sleep, "bunk"));
            return graph;
        }

        public ScheduleGraph AddBlock(ScheduleBlock block)
        {
            blocks.Add(block);
            blocks.Sort((a, b) => a.StartHour.CompareTo(b.StartHour));
            return this;
        }

        /// <summary>The block covering the given hour, wrapping past midnight.</summary>
        public ScheduleBlock BlockAt(float hour)
        {
            if (blocks.Count == 0)
            {
                return new ScheduleBlock(0f, ScheduleActivity.Idle, null);
            }

            hour = MathUtil.Repeat(hour, DayNightCycle.HoursPerDay);

            // The last block of the day runs through midnight into the first, so anything before
            // the earliest start belongs to it.
            ScheduleBlock current = blocks[blocks.Count - 1];
            for (int i = 0; i < blocks.Count; i++)
            {
                if (blocks[i].StartHour <= hour)
                {
                    current = blocks[i];
                }
                else
                {
                    break;
                }
            }

            return current;
        }

        public ScheduleActivity ActivityAt(float hour)
        {
            return BlockAt(hour).Activity;
        }

        /// <summary>
        /// Activity accounting for weather. Outdoor work stops in a storm or an ashfall and the
        /// villager heads for cover — the settlement should visibly react to the sky.
        /// </summary>
        public ScheduleActivity ActivityAt(float hour, WeatherState weather)
        {
            ScheduleActivity activity = ActivityAt(hour);

            bool severe = weather == WeatherState.Storm || weather == WeatherState.VolcanicAsh;
            if (!severe)
            {
                return activity;
            }

            bool outdoors = activity == ScheduleActivity.Work && IsOutdoorTask(Task);
            if (outdoors || activity == ScheduleActivity.Socialize)
            {
                return ScheduleActivity.TakeShelter;
            }

            return activity;
        }

        private static bool IsOutdoorTask(VillagerTask task)
        {
            return task == VillagerTask.Farming
                || task == VillagerTask.Fishing
                || task == VillagerTask.Foraging
                || task == VillagerTask.GuardDuty;
        }
    }
}
