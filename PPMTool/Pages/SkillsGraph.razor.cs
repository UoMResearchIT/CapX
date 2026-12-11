// SPDX-FileCopyrightText: 2026 University of Manchester
//
// SPDX-License-Identifier: apache-2.0

using Microsoft.EntityFrameworkCore;
using PPMTool.API.DTOs;

namespace PPMTool.Pages
{
    public partial class SkillsGraph : BasePage
    {
        private List<PersonSkillsDTO> people = [];

        protected override async Task OnInitializedAsync()
        {
            await base.OnInitializedAsync();

            var ownedSkills = await Context.OwnedSkills
                .AsNoTracking()
                .Include(x => x.Owner)
                .Include(x => x.SkillTag)
                .ToListAsync();

            people = ownedSkills
                .Where(x => x.Owner.IsCurrentStaff())
                .GroupBy(x => x.Owner.Name)
                .Select(g => new PersonSkillsDTO(
                    g.Key,
                    g.Select(x => new SkillTagDTO(x.SkillTag.SkillTagId, x.SkillTag.Name))))
                .ToList();
        }
    }
}