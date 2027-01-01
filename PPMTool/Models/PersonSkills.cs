// SPDX-FileCopyrightText: 2026 - 2027 University of Manchester
//
// SPDX-License-Identifier: apache-2.0

using PPMTool.Data.Entities;

namespace PPMTool.Models
{
    /// <summary>
    /// A model that aggregates a person and their skills
    /// </summary>
    public class PersonSkills
    {
        /// <summary>
        /// Represents a person.
        /// </summary>
        public Person Person { get; set; }

        /// <summary>
        /// Skill tags associated with person.
        /// </summary>
        public IReadOnlyList<SkillTag> SkillTags { get; set; }
    }
}