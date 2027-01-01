// SPDX-FileCopyrightText: 2026 - 2027 University of Manchester
//
// SPDX-License-Identifier: apache-2.0

using System.ComponentModel;

namespace PPMTool.Data.Enums
{
    public enum SkillProficiency
    {
        [Description("Not Yet Rated")]
        NotRated,
        None,
        Beginner,
        Intermediate,
        Advanced,
        Guru
    }
}
