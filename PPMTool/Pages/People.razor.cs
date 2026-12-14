// SPDX-FileCopyrightText: 2026 University of Manchester
//
// SPDX-License-Identifier: apache-2.0

using System.Diagnostics;
using System.Linq.Dynamic.Core;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using PPMTool.Data;
using PPMTool.Data.Entities;
using PPMTool.Data.Enums;
using PPMTool.Services;
using PPMTool.Services.StatusEvaluators;
using Radzen;

namespace PPMTool.Pages
{
    [Authorize(Roles = "Manager,Superuser,Developer")]
    public partial class People : BasePage
    {
        [Inject]
        private PersonService PersonService { get; set; }

        [Inject]
        private PersonStatusEvaluator PersonStatusEvaluator { get; set; }

        private IEnumerable<Person> people;
        private int count;
        #pragma warning disable IDE0052 // Used in People.razor
        private bool skillsEnabled;
        #pragma warning restore IDE0052

        private bool includeLeavers;

        // Get the status messages for the people in the grid.
        private IReadOnlyList<StatusMessage> GetPersonStatusMessages(Person person)
        {
            return PersonStatusEvaluator.GetLatestStatusMessages(person, ActiveUser?.Person?.PersonId);
        }

        public bool IncludeLeavers
        {
            get => includeLeavers;
            private set
            {
                if (value != includeLeavers)
                {
                    includeLeavers = value;
                    _ = LoadPeopleAsync();
                }
            }
        }

        protected override string GetStorageTag() => "people";

        protected override void OnInitialized()
        {
            base.OnInitialized();
            skillsEnabled = FeatureService.IsFeatureEnabled(FeatureType.Skills);

            LogInformation($"Viewing people grid");
        }

        protected override async Task OnAfterRenderAsync(bool firstRender)
        {
            await base.OnAfterRenderAsync(firstRender);

            if (firstRender)
            {
                await LoadPeopleAsync();
            }
        }

        /// <summary>
        /// Wrapper for loading the data
        /// </summary>
        /// <returns></returns>
        private async Task LoadPeopleAsync()
        {
            Loading = true;
            StateHasChanged();
            await Task.Yield();

            Debug.WriteLine("** [People] Loading Data...");
            LoadData(new LoadDataArgs());

            Loading = false;
            StateHasChanged();
        }

        /// <summary>
        /// Callback for add person clicked
        /// </summary>
        private void AddPerson()
        {
            Navigation.NavigateTo($"people/addperson/-1");
        }

        /// <summary>
        /// Callback for edit person clicked
        /// </summary>
        /// <param name="person"></param>
        private void EditPerson(Person person)
        {
            Navigation.NavigateTo($"people/addperson/{person.PersonId}");
        }

        /// <summary>
        /// Manual load of datagrid data. Necessary to ensure that we can filter the skills tags on the fly.
        /// </summary>
        /// <param name="args"></param>
        private void LoadData(LoadDataArgs args)
        {
            // Order by name by default
            var query = PersonService.GetAll(Context).OrderBy(x => x.Name).AsQueryable();

            // Reduce to just current people
            if (!IncludeLeavers)
            {
                query = query.Where(x => x.EndDate == null || x.EndDate >= DateTime.Now);
            }

            if (!EditAuthorised)
            {
                // Only show the person themselves if in developer view
                query = query.Where(x => ActiveUser.Person != null && x.PersonId == ActiveUser.Person!.PersonId);
            }

            // ---- GRID FILTERING ----
            if (!string.IsNullOrWhiteSpace(args.Filter))
            {
                query = query.Where(args.Filter);
            }

            // ---- SORTING ----
            if (args.Sorts != null && args.Sorts.Count() > 0)
            {
                var sort = args.Sorts.First();

                // Special-case sort
                if (sort.Property == "SkillsCount")
                {
                    query = sort.SortOrder == SortOrder.Ascending
                        ? query.OrderBy(x => x.OwnedSkills.Count())
                        : query.OrderByDescending(x => x.OwnedSkills.Count());
                }
                else
                {
                    query = query.OrderBy(args.OrderBy);
                }
            }
            else if (!string.IsNullOrWhiteSpace(args.OrderBy))
            {
                query = query.OrderBy(args.OrderBy);
            }

            // ---- COUNT BEFORE PAGING ----
            count = query.Count();

            // ---- PAGING ----
            var skip = args.Skip ?? 0;
            var take = args.Top ?? PageCount;

            people = query.Skip(skip).Take(take).ToList();

            Debug.WriteLine($"** {count} people loaded. {people.Count()} displayed.");
        }

    }
}