// SPDX-FileCopyrightText: 2026 University of Manchester
//
// SPDX-License-Identifier: apache-2.0

using PPMTool.Data.Entities;
using PPMTool.Data.Enums;
using PPMTool.Models.Interfaces;

namespace PPMTool.Models
{
    /// <summary>
    /// Represents a block on the schedule chart
    /// </summary>
    public class GanttBlock : IChartItem
    {
        public GanttBlock(
            SubTask t,
            string groupName,
            bool isFake = false,
            Duty duty = Duty.ProjectWork,
            IEnumerable<Absence> absences = null,
            DateTime? startDate = null,
            DateTime? endDate = null)
        {
            Task = t;
            PredecessorGroupName = groupName;
            this.isFake = isFake;
            BlockDuty = duty;
            Absences = absences?.ToList() ?? [];
            StartDate = startDate ?? t.StartDate;
            EndDate = endDate ?? t.EndDate;
        }

        /// <summary>
        /// The subtask which is associated with the Gantt Block
        /// </summary>
        public SubTask Task { get; private set; }

        /// <summary>
        /// When grouping tasks that are linked, this is the name of the group
        /// </summary>
        public string PredecessorGroupName { get; private set; }

        /// <summary>
        /// Whether this task is a fake task which exists in either the provisional or confirmed series so they both match in length.
        /// This is to workaround a bug in Apex Charts where the sorting doesn't work if the series aren't all the same length.
        /// </summary>
        private readonly bool isFake;

        /// <summary>
        /// What duty this task this block aligns to based on the subtask that it relates to.
        /// </summary>
        public Duty BlockDuty { get; private set; }

        /// <summary>
        /// The start of the range represented by this block
        /// </summary>
        public DateTime StartDate { get; private set; }

        /// <summary>
        /// The end of the range represented by this block
        /// </summary>
        public DateTime EndDate { get; private set; }

        /// <summary>
        /// The absences represented by this block. Empty for task blocks.
        /// </summary>
        public IReadOnlyList<Absence> Absences { get; private set; }

        /// <summary>
        /// Whether this block shows absences rather than a task
        /// </summary>
        /// <returns></returns>
        public bool IsAbsence()
        {
            return Absences.Count > 0;
        }

        public bool IsFake()
        {
            return isFake;
        }

        /// <summary>
        /// Whether any of the assigned resources are marked as provisional
        /// </summary>
        /// <returns></returns>
        public bool IsHatched()
        {
            return Task.AssignedResources.Any(x => x.IsProvisional);
        }
    }
}
