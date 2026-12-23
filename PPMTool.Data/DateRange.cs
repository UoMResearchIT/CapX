// SPDX-FileCopyrightText: 2026 University of Manchester
//
// SPDX-License-Identifier: apache-2.0

using PPMTool.Data.Interfaces;

namespace PPMTool.Data
{
    /// <summary>
    /// Represents a closed date range with inclusive start and end dates.
    /// </summary>
    public class DateRange : IWithin
    {
        public virtual DateTime StartDate { get; set; }
        public virtual DateTime EndDate { get; set; }

        /// <summary>
        /// Method to determine whether a testdate is in the date range [startDate endDate].
        /// If end date and start date are the same evaluates against start date.
        /// </summary>
        /// <param name="testDate">Date to test</param>
        /// <param name="startDate"></param>
        /// <param name="endDate"></param>
        /// <returns></returns>
        public static bool IsWithin(DateTime testDate, DateTime startDate, DateTime endDate)
        {
            return startDate.Date == endDate.Date ? testDate.Date == startDate.Date : testDate.Date >= startDate.Date && testDate.Date <= endDate.Date;
        }

        /// <summary>
        /// Method to determine whether any part of the test range [testStart testEnd] intersects with a date range [startDate endDate].
        /// </summary>
        /// <param name="startDate"></param>
        /// <param name="endDate"></param>
        /// <param name="testStart"></param>
        /// <param name="testEnd"></param>
        /// <returns></returns>
        public static bool IsWithin(DateTime testStart, DateTime testEnd, DateTime startDate, DateTime endDate)
        {
            return startDate.Date <= testEnd.Date && endDate.Date >= testStart.Date;
        }

        /// <inheritdoc />
        public bool IsWithin(DateTime testDate)
        {
            return IsWithin(testDate, StartDate, EndDate);
        }

        /// <inheritdoc />
        public bool IsWithin(DateTime startDate, DateTime endDate)
        {
            return IsWithin(StartDate, EndDate, startDate, endDate);
        }
    }
}