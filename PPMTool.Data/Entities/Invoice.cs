// SPDX-FileCopyrightText: 2026 - 2027 University of Manchester
//
// SPDX-License-Identifier: apache-2.0

using System.ComponentModel.DataAnnotations;
using PPMTool.Data.Enums;
using PPMTool.Data.Interfaces;

namespace PPMTool.Data.Entities
{
    /// <summary>
    /// Represents an invoice or a payment request for a project. May be paid by one or more payments.
    /// </summary>
    public class Invoice : FinanceItem, ILoggableObject
    {
        /// <summary>
        /// Primary key
        /// </summary>
        [Required]
        public int InvoiceId { get; set; }

        /// <summary>
        /// Reference to either an actual invoice or a payment request of sorts
        /// </summary>
        public string? InvoiceReference { get; set; }

        /// <summary>
        /// Status of the invoice
        /// </summary>
        [Required]
        public InvoiceStatus Status { get; set; }

        /// <summary>
        /// The URL of the invoice document on SharePoint if it exists
        /// </summary>
        [Required]
        [DataType(DataType.Url)]
        public string InvoiceUrl { get; set; } = null!;

        /// <summary>
        /// An optional list of payments that pay all or part of this invoice
        /// </summary>
        [Required]
        public virtual ICollection<Payment> Payments { get; set; } = new List<Payment>();

        /// <summary>
        /// To identify the Invoice in the logs and on exports
        /// </summary>
        /// <returns></returns>
        public string GetSensibleObjectName()
        {
            return $"Invoice {InvoiceId} - Ref: {InvoiceReference}";
        }
    }
}
