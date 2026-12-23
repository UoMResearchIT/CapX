// SPDX-FileCopyrightText: 2026 University of Manchester
//
// SPDX-License-Identifier: apache-2.0

using System.ComponentModel.DataAnnotations;
using PPMTool.Data.Interfaces;

namespace PPMTool.Data.Entities
{
    /// <summary>
    /// Represents a task with durations and costs
    /// </summary>
    public abstract class BaseTask : DateRange
    {
        [Required]
        public string Name { get; set; } = null!;

        public override DateTime StartDate { get; set; } = DateTime.Today;

        public override DateTime EndDate { get; set; }

        public double PlannedWorkHours { get; set; }

        public double ActualWorkHours { get; set; }

        public double PlannedCost { get; set; }

        public double ActualCost { get; set; }

        public double PlannedIndirectCost { get; set; }

        public double ActualIndirectCost { get; set; }

        /// <summary>
        /// Computes how many days this task runs in the given week assuming that currentWeekStart is a Monday
        /// </summary>
        /// <param name="currentWeekStart"></param>
        /// <returns></returns>
        public virtual int GetTaskDaysInWeek(DateTime currentWeekStart)
        {
            DateTime weekStart = currentWeekStart.Date;
            DateTime weekEnd = weekStart.AddDays(6);

            // Find the latest start date and the earliest end date
            DateTime overlapStart = StartDate > weekStart ? StartDate : weekStart;
            DateTime overlapEnd = EndDate < weekEnd ? EndDate : weekEnd;

            // If there's no overlap, return 0
            if (overlapEnd < overlapStart)
                return 0;

            // Calculate the number of overlapping days (inclusive)
            return (int)(overlapEnd.Date.Subtract(overlapStart.Date).TotalDays) + 1;
        }
    }
}
