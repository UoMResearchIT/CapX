// SPDX-FileCopyrightText: 2026 University of Manchester
//
// SPDX-License-Identifier: apache-2.0

using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using PPMTool.Models;
using PPMTool.Services;

namespace PPMTool.Pages
{
    public partial class SkillsGraph : BasePage, IDisposable
    {
        [Inject]
        private SkillTagService SkillTagService { get; set; }

        [Inject]
        private IJSRuntime JSRuntime { get; set; }

        private List<PersonSkills> people = new();
        private bool graphRendered;
        private sealed record GraphNode(string Id, string Label, string Type);
        private sealed record GraphEdge(string Id, string Source, string Target);
        private List<GraphSearchItem> availableNodes = new();
        private string selectedNodeId;
        private DotNetObjectReference<SkillsGraph> dotNetReference;

        /// <summary>
        /// Represents a searchable graph node.
        /// </summary>
        private sealed record GraphSearchItem(string Id, string Name, string Type);

        protected override async Task OnInitializedAsync()
        {
            await base.OnInitializedAsync();

            // Get people with their associated skill tags from the service
            people = await SkillTagService.GetAllPeopleWithSkillTagsAsync(Context);

            // Build a searchable list of people and skills
            availableNodes = people
                .Select(p => new GraphSearchItem($"person:{p.Person.PersonId}", p.Person.Name, "Person"))
                .Concat(people.SelectMany(p => p.SkillTags)
                    .DistinctBy(s => s.SkillTagId)
                    .Select(s => new GraphSearchItem($"skill:{s.SkillTagId}", s.Name, "Skill")))
                .OrderBy(x => x.Name)
                .ToList();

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

            // Register this component for JavaScript callbacks
            dotNetReference ??= DotNetObjectReference.Create(this);
            await JSRuntime.InvokeVoidAsync("skillsGraph.setDotNetReference", dotNetReference);

            graphRendered = true;
        }

        /// <summary>
        /// Focus the graph on the selected person or skill.
        /// </summary>
        private async Task OnNodeSelected(object value)
        {
            string newNodeId = value as string;
            if (selectedNodeId == newNodeId) return;

            selectedNodeId = newNodeId;
            await JSRuntime.InvokeVoidAsync("skillsGraph.selectNode", selectedNodeId);
        }

        /// <summary>
        /// Synchronise the dropdown when the graph selection changes.
        /// </summary>
        /// <param name="nodeId">The selected graph node ID, or null if deselected</param>
        /// <returns></returns>
        [JSInvokable]
        public async Task OnGraphSelectionChanged(string nodeId)
        {
            await InvokeAsync(() =>
            {
                selectedNodeId = nodeId;
                StateHasChanged();
            });
        }

        public void Dispose()
        {
            dotNetReference?.Dispose();
        }
    }
}