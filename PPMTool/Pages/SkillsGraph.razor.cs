// SPDX-FileCopyrightText: 2026 University of Manchester
//
// SPDX-License-Identifier: apache-2.0

using Microsoft.AspNetCore.Components;
using PPMTool.Models;
using PPMTool.Services;

namespace PPMTool.Pages
{
    public partial class SkillsGraph : BasePage
    {
        [Inject]
        private SkillTagService SkillTagService { get; set; }

        private List<PersonSkills> people = new();

        protected override async Task OnInitializedAsync()
        {
            await base.OnInitializedAsync();

            // Get people with their associated skill tags from the service
            people = await SkillTagService.GetAllPeopleWithSkillTagsAsync(Context);

            LogInformation($"Loaded skills graph data for {people.Count} people.");
        }
    }
}