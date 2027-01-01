// SPDX-FileCopyrightText: 2026 - 2027 University of Manchester
//
// SPDX-License-Identifier: apache-2.0

using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using PPMTool.Enums.Attributes;

namespace PPMTool.Data.Enums
{
    public enum CostModel
    {
        [Display(Name = "Day Rate")]
        [Description("Uses a specific day rate")]
        [DisplayOrder(4)]
        DayRate,
        [Display(Name = "Technical Only")]
        [Description("Planned costs computed from workload-model-linked financial reference values; no leadership charge")]
        [DisplayOrder(3)]
        TechOnly,
        [Display(Name = "Technical and Leadership")]
        [Description("Planned costs computed from workload-model-linked financial reference values; leadership charge added over duration")]
        [DisplayOrder(1)]
        TechAndLeadership,
        [Display(Name = "Technical Only with Indirects")]
        [Description("Planned costs computed from workload-model-linked financial reference values; no leadership charge; indirects computed based on global rate")]
        [DisplayOrder(2)]
        TechOnlyWithIndirects,
        [Display(Name = "Technical and Leadership with Indirects")]
        [Description("Planned costs computed from workload-model-linked financial reference values; leadership charge added over duration; indirects computed based on global rate")]
        [DisplayOrder(0)]
        TechAndLeadershipWithIndirects
    }
}
