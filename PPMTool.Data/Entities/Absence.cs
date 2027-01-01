// SPDX-FileCopyrightText: 2026 - 2027 University of Manchester
//
// SPDX-License-Identifier: apache-2.0

using System;
using System.ComponentModel.DataAnnotations;

namespace PPMTool.Data.Entities
{
    /// <summary>
    /// Represents an absence.
    /// </summary>
    public class Absence : PersonProperty
    {
        public int AbsenceId { get; set; }

        [Required]
        public DateTime StartDate { get; set; }

        public DateTime? EndDate { get; set; }

        public override string GetSensibleObjectName()
        {
            return $"Absence entry for {Person?.Name} from {StartDate.ToShortDateString()} to {EndDate?.ToShortDateString()}";
        }

        /// <summary>
        /// Checks whether this absence indicates that someone is absent right now based on the current date
        /// </summary>
        /// <returns></returns>
        public bool IsCurrentAbsence()
        {
            return StartDate <= DateTime.Today && (EndDate == null || EndDate >= DateTime.Today);
        }

        /// <summary>
        /// Checks whether this absence lasts for the whole of the period given, with both dates inclusive.
        /// An absence with no end date is treated as still ongoing.
        /// </summary>
        /// <param name="periodStart">First day of the period</param>
        /// <param name="periodEnd">Last day of the period</param>
        /// <returns></returns>
        public bool CoversPeriod(DateTime periodStart, DateTime periodEnd)
        {
            return StartDate.Date <= periodStart.Date && (EndDate == null || EndDate.Value.Date >= periodEnd.Date);
        }
    }
}
