// SPDX-FileCopyrightText: 2026 - 2027 University of Manchester
//
// SPDX-License-Identifier: apache-2.0

using PPMTool.Data.Entities;
using PPMTool.Data.Enums;
using PPMTool.Models;

namespace PPMTool.Helpers
{
    /// <summary>
    /// Helper class for generating workload model chart data
    /// </summary>
    public abstract class WorkloadModelChartHelper
    {
        /// <summary>
        /// Generates workload model chart item for a person on a given date based on their workload model and timesheets
        /// </summary>
        /// <param name="person"></param>
        /// <param name="startDate"></param>
        /// <param name="timesheets"></param>
        /// <returns></returns>
        public static WLMWeeklyDataChartItem GetWorkloadModelChartData(Person person, DateTime startDate, IEnumerable<Timesheet> timesheets)
        {
            // Get WLM of the person on that date
            WorkloadModelChange wlm = person.GetWorkloadModelOnDate(startDate) ?? new WorkloadModelChange();

            // Initialise a chart item with the WLM values by duty
            WLMWeeklyDataChartItem item = new WLMWeeklyDataChartItem()
            {
                WeekStart = startDate,
                WLMWeeklyTargetsByDuty = wlm.GetDutyMapping()
            };

            // Loop over each task in the current timesheet
            var currentTimesheet = timesheets.FirstOrDefault(x => x.StartDate.Date == startDate);

            // Populate the weekly hours by duty from the timesheet entries
            if (currentTimesheet != null)
            {
                foreach (var entry in currentTimesheet.TimesheetEntries)
                {
                    // Update values in the entry as this aggregate is not in DB so needs to be calculated
                    entry.UpdateTotalHours();

                    // Add the hours for the task to the relevant item in the dictionary
                    item.WeeklyHoursByDuty[entry.InnateCodeTask.Duty] += (float)entry.TotalHours;
                }
            }

            // Find total hours booked from timesheet and update the values in the model
            item.TotalHoursBookedForWeek = item.WeeklyHoursByDuty.Sum(x => x.Value);
            item.TotalHoursBookedForWeekExcludingOther =
                item.WeeklyHoursByDuty
                    .Where(x => x.Key != Duty.Other)
                    .Sum(x => x.Value);

            // How many hours expected from WLM
            var wlmTargetTotalHours = item.WLMWeeklyTargetsByDuty.Sum(x => x.Value) * 35f;

            // If underbooked due to other bookings such as (leave, closure, sickness) then scale WLM targets for the week
            if (wlmTargetTotalHours > 0 && item.TotalHoursBookedForWeekExcludingOther < wlmTargetTotalHours)
            {
                var fractionWorking = item.TotalHoursBookedForWeekExcludingOther / wlmTargetTotalHours;
                foreach (var duty in item.WLMWeeklyTargetsByDuty.Keys)
                {
                    item.WLMWeeklyTargetsByDuty[duty] *= fractionWorking;
                }
            }

            // Initialise the derived values in their default FTE form
            item.UpdateWeeklyValues(false);
            item.UpdateWLMNetValues(false);

            return item;
        }

        /// <summary>
        /// Generates a descriptive string for chart units based on query parameters.
        /// </summary>
        /// <param name="compare">Whether the data is a comparison against the WLM.</param>
        /// <param name="normalise">Whether the data is normalised by total hours.</param>
        /// <returns>A string describing the data units for a chart's Y-axis.</returns>
        public static string GetChartYAxisTitle(bool compare, bool normalise)
        {
            var title = compare ? "Difference between Time Booked and WLM" : "Time Booked";
            title += normalise ? " (Fraction of Total Hours)" : " (FTE)";
            return title;
        }
    }
}
