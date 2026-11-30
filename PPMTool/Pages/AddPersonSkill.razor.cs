// SPDX-FileCopyrightText: 2026 University of Manchester
//
// SPDX-License-Identifier: apache-2.0

using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using PPMTool.Data.Entities;
using PPMTool.Services;

namespace PPMTool.Pages
{
    [Authorize(Roles = "Manager,Superuser,Developer")]
    public partial class AddPersonSkill : BasePage
    {
        [Inject]
        public PersonService PersonService { get; set; }

        [Inject]
        private SkillTagService SkillTagService { get; set; }

        [Parameter]
        public int PersonId { get; set; }

        private Person personModel;
        private IEnumerable<SkillTag> availableTags;
        private IList<OwnedSkill> ownedTags = new List<OwnedSkill>();
        private IList<SkillTag> suggestedTags = new List<SkillTag>();
        private IList<OwnedSkill> filteredOwnedTags = new List<OwnedSkill>();
        private string autoCompleteText;
        private string searchText;

        protected override void OnParametersSet()
        {
            base.OnParametersSet();

            Debug.WriteLine($"** Loading owned skills for person {PersonId}");

            // Map entities to checkbox list items
            availableTags = SkillTagService.GetAll(Context).OrderBy(x => x.Name).ToList();

            // Assign active user if the parameter is zero
            if (PersonId == 0)
            {
                PersonId = ActiveUser?.Person?.PersonId ?? 0;
                Debug.WriteLine($"** Setting person ID to {PersonId}");
            }

            // If a valid person then load if not the same person to avoid an infinite loop
            if (PersonId > 0 && personModel?.PersonId != PersonId)
            {
                personModel = PersonService.GetById(Context, PersonId);

                // Update the chosen tags and permissions
                if (personModel != null)
                {
                    // Update chosen tags
                    ownedTags = personModel.OwnedSkills.OrderBy(x => x.SkillTag.Name).ToList();

                    // Edit should only be authorised for the line manager or superusers
                    EditAuthorised = IsSuperuserOrLineManagerOrPerson(personModel);

                    // Update action bar button state
                    SetDefaultActionBar(HandleValidSubmit, DiscardChanges);
                }
            }

            UpdateTagLists();

            LogInformation($"Viewing skills for {personModel?.Name}");
        }

        /// <summary>
        /// Leave the page without saving the state of the skills
        /// </summary>
        private void DiscardChanges()
        {
            LogInformation($"Discarding skills changes!");

            // Just navigate away as nothing will have been written to the database
            Navigation.NavigateTo($"people/addperson/{PersonId}");
        }

        /// <summary>
        /// Simply clear the search box
        /// </summary>
        private void ClearSearch()
        {
            autoCompleteText = string.Empty;
            searchText = string.Empty;
            UpdateTagLists();
        }

        /// <summary>
        /// When text is typed into the search box
        /// </summary>
        /// <param name="args"></param>
        private void OnSearch(Radzen.LoadDataArgs args)
        {
            searchText = args.Filter;
            UpdateTagLists();
        }

        /// <summary>
        /// Updates the owned skills matching the search text and the matching tags suggested for adding (those not already owned)
        /// </summary>
        private void UpdateTagLists()
        {
            var filter = searchText?.Trim() ?? string.Empty;

            filteredOwnedTags = ownedTags
                .Where(x => x.SkillTag.Name.Contains(filter, StringComparison.OrdinalIgnoreCase))
                .ToList();

            suggestedTags = availableTags
                .Where(x => x.Name.Contains(filter, StringComparison.OrdinalIgnoreCase))
                .Where(x => !ownedTags.Any(o => o.SkillTag.SkillTagId == x.SkillTagId))
                .ToList();
        }

        /// <summary>
        /// When the search box is changed
        /// </summary>
        /// <param name="args"></param>
        void OnChange(dynamic args)
        {
            var match = availableTags.FirstOrDefault(x => x.Name.Trim() == autoCompleteText.Trim());
            if (match != null && !ownedTags.Any(x => x.SkillTag.SkillTagId == match.SkillTagId))
            {
                ownedTags.Add(new OwnedSkill
                {
                    SkillTag = match,
                    Owner = personModel
                });
                ownedTags = ownedTags.OrderBy(x => x.SkillTag.Name).ToList();
                ClearSearch();
                ShowNotification(new CapXNotificationMessage
                {
                    Severity = Radzen.NotificationSeverity.Success,
                    Summary = "Skill Added",
                    Detail = $"Added \"{match.Name}\" to the skills list -- remember to save your changes to update the person record."
                });
            }
        }

        /// <summary>
        /// When a skills tag is removed from the data list
        /// </summary>
        /// <param name="ownedTag"></param>
        void OnDelete(OwnedSkill ownedTag)
        {
            var match = ownedTags.FirstOrDefault(x => x.SkillTag.SkillTagId == ownedTag.SkillTag.SkillTagId);
            if (match != null)
            {
                LogInformation($"Removing skill tag {ownedTag.SkillTag.Name}");
                ownedTags.Remove(match);
                ownedTags = ownedTags.OrderBy(x => x.SkillTag.Name).ToList();
                UpdateTagLists();
            }
        }

        private void HandleValidSubmit()
        {
            if (personModel != null)
            {
                // Reset error
                ClearErrorMessage();

                // Add tags to person model
                personModel.OwnedSkills = ownedTags.ToList();

                // Write to the database
                LogInformation($"Saving skills for {personModel.Name}.");
                PersonService.Update(Context, personModel);

                // Update the skills tag rareness based on these changes
                foreach (var ownedSkill in personModel.OwnedSkills)
                {
                    var tag = ownedSkill.SkillTag;
                    SkillTagService.UpdateSkillTagRareness(Context, tag);
                }

                // Navigate back
                Navigation.NavigateTo($"people/addperson/{PersonId}");
            }
        }

        /// <summary>
        /// Toggles the favourite setting in the model
        /// </summary>
        /// <param name="skill"></param>
        private void ToggleFavourite(OwnedSkill skill)
        {
            skill.FavouriteSkill = !skill.FavouriteSkill;
        }
    }
}
