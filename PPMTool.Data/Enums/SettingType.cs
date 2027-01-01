// SPDX-FileCopyrightText: 2026 - 2027 University of Manchester
//
// SPDX-License-Identifier: apache-2.0

using System.ComponentModel;
using PPMTool.Data.Enums.Attributes;

namespace PPMTool.Data.Enums
{
    /// <summary>
    /// Compile-time reference to a setting in the system.
    /// </summary>
    public enum SettingType
    {
        [Description("Name of the organisation to be used in the UI and communications.")]
        [DefaultSettingValue("The University of Manchester - Research IT")]
        OrganisationName = 0,

        [Description("How any external links to more granular project management tools should be referenced.")]
        [DefaultSettingValue("GitHub Project Board")]
        ProjectBoardName = 1,

        [Description("Default amount of time the project management tasks take up in FTE per project.")]
        [DefaultSettingValue("0.05")]
        ProjectManagementDefaultFTE = 2,

        [Description("Default amount of time the staff management tasks take up in FTE per person")]
        [DefaultSettingValue("0.05")]
        StaffManagementDefaultFTE = 3,

        [Description("Default amount of technical leadership required in FTE per project")]
        [DefaultSettingValue("0.05")]
        TechnicalLeadershipDefaultFTE = 4,

        [Description("Default staff in the team assumed to be line managed by the head of the team and hence not factored into the staff management FTE demand")]
        [DefaultSettingValue("5")]
        NumberOfStaffManagedByHeadDefault = 5,

        [Description("Default day rate for day rate based projects in £")]
        [DefaultSettingValue("300")]
        DayRateDefault = 6,

        [Description("Default \"indirect\" rate for assignments where cost model allows it. This represents a \"tax\" that applies to the computed cost of an assignment to provide core funding for activities linked to team BAU such as training or maintenance.")]
        [DefaultSettingValue("0.125")]
        BAUTopSliceFractionDefault = 7,

        [Description("The abbreviation using to refer to projects.")]
        [DefaultSettingValue("RTP")]
        ProjectAbbreviation = 8,

        [Description("The term used for the upper level organisational unit e.g. Faculty or Institute.")]
        [DefaultSettingValue("Faculty")]
        OrgUnitUpper = 9,

        [Description("The term used for the lower level organisational unit e.g. School or Department.")]
        [DefaultSettingValue("School")]
        OrgUnitLower = 10,

        [Description("The hex code used as the primary colour in the app in light mode e.g. #660099 or #609.")]
        [DefaultSettingValue("#609")]
        AppPrimaryColourLight = 11,

        [Description("The hex code used as the primary colour in the app in dark mode e.g. #660099 or #609.")]
        [DefaultSettingValue("#bb86fc")]
        AppPrimaryColourDark = 12,

        [Description("Whether the header and footer of the app should be coloured as danger for development deployments of the system. Accepts \"true\" and \"false\".")]
        [DefaultSettingValue("true")]
        UseDevelopmentBannerColours = 13,

        [Description("Optional logo that is displayed in the header in light mode.")]
        [DefaultSettingValue("")]
        OrganisationLogoLight = 14,

        [Description("Optional logo that is displayed in the header in dark mode.")]
        [DefaultSettingValue("")]
        OrganisationLogoDark = 15,

        [Description("URL to documentation that provides help for the timesheet functionality.")]
        [DefaultSettingValue("")]
        TimesheetHelpUrl = 16,

        [Description("The percentage overspend planned vs budget on a project permitted before overbudget warning becomes an error.")]
        [DefaultSettingValue("10")]
        OverbudgetThreshold = 17,

        [Description("The name of the application as it appears in the application header.")]
        [DefaultSettingValue("CapX - Operational Management Tool")]
        ApplicationName = 18,

        [Description("The length of time in calendar days that a request is expected to be open at the start of the demand process. Affects the timers on the MyProjects page.")]
        [DefaultSettingValue("14")]
        RequestDurationLimit = 19,

        [Description("The percentage of the planned cost that can be underclaimed (requested) for a given financial year.")]
        [DefaultSettingValue("10")]
        UnderclaimedFundsThreshold = 20,

        [Description("Default cost value from financial references to be used as the default cost key for resources in the cost estimator when using non-day-rate costing.")]
        [DefaultSettingValue("")]
        EstimateCostDefaultCostValueName = 21,

        [Description("Financial reference value to be used to represent recovery target in dashboard  and recovery calculations.")]
        [DefaultSettingValue("RecoveryTarget")]
        RecoveryTargetCostValueName = 22,

        [Description("The endpoint for the LLM API driving the AI chat functionality.")]
        [DefaultSettingValue("")]
        LLMEndPoint = 23,

        [Description("The model for the LLM API driving the AI chat functionality.")]
        [DefaultSettingValue("")]
        LLMModel = 24,

        [Description("Whether the write endpoints (POST and PUT methods) are enabled on the API, along with the notes read beside them. Default: false: Superuser API key required.")]
        [DefaultSettingValue("false")]
        WriteApiEndpointsEnabled = 25,

        [Description("Rich-text message displayed in the first-login privacy notice.")]
        [DefaultSettingValue("<p>Please review the privacy notice for information about how your organisation processes personal data when you use CapX.</p>")]
        PrivacyNoticeContent = 26,

        [Description("URL of the institution's full privacy notice.")]
        [DefaultSettingValue("")]
        PrivacyNoticeUrl = 27,

        [Description("Date of the current privacy notice, in yyyy-MM-dd format. Update this when the notice changes materially.")]
        [DefaultSettingValue("")]
        PrivacyNoticeDate = 28
    }
}
