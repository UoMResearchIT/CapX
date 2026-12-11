// SPDX-FileCopyrightText: 2026 University of Manchester
//
// SPDX-License-Identifier: apache-2.0

using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using PPMTool.Models;
using PPMTool.Services;

namespace PPMTool.Pages
{
    public partial class SkillsGraph : BasePage
    {
        [Inject]
        private SkillTagService SkillTagService { get; set; }

        [Inject]
        private IJSRuntime JSRuntime { get; set; }

        private List<PersonSkills> people = new();
        private bool graphRendered;
        private sealed record GraphNode(string Id, string Label, string Type);
        private sealed record GraphEdge(string Id, string Source, string Target);

        protected override async Task OnInitializedAsync()
        {
            await base.OnInitializedAsync();

            // Get people with their associated skill tags from the service
            people = await SkillTagService.GetAllPeopleWithSkillTagsAsync(Context);

            LogInformation($"Loaded skills graph data for {people.Count} people.");
        }

        protected override async Task OnAfterRenderAsync(bool firstRender)
        {
            await base.OnAfterRenderAsync(firstRender);

            if (!firstRender || graphRendered || people.Count == 0) return;

            var nodes = people
                .Select(p => new GraphNode($"person:{p.Person.PersonId}", p.Person.Name, "person"))
                .Concat(people.SelectMany(p => p.SkillTags)
                    .DistinctBy(s => s.SkillTagId)
                    .Select(s => new GraphNode($"skill:{s.SkillTagId}", s.Name, "skill")))
                .ToList();

            var edges = people
                .SelectMany(p => p.SkillTags.Select(s => new GraphEdge(
                    $"edge:{p.Person.PersonId}:{s.SkillTagId}",
                    $"person:{p.Person.PersonId}",
                    $"skill:{s.SkillTagId}")))
                .ToList();

            await JSRuntime.InvokeVoidAsync("skillsGraph.render", "skills-graph", nodes, edges);
            graphRendered = true;
        }
    }
}