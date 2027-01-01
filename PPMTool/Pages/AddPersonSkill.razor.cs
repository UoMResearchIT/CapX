// SPDX-FileCopyrightText: 2026 - 2027 University of Manchester
//
// SPDX-License-Identifier: apache-2.0

using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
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

        [Inject]
        private IJSRuntime JSRuntime { get; set; }

        [Parameter]
        public int PersonId { get; set; }

        private Person personModel;
        private IEnumerable<SkillTag> availableTags;
        private IList<OwnedSkill> ownedTags = new List<OwnedSkill>();
        private IEnumerable<int> selectedSkillTagIds = Enumerable.Empty<int>();

        protected override void OnParametersSet()
        {
            base.OnParametersSet();

            Debug.WriteLine($"** Loading owned skills for person {PersonId}");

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

            UpdateSelectedSkillTagIds();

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
        /// Updates the person's owned skills to match the checked dropdown items
        /// </summary>
        /// <param name="values">The selected skill tag IDs</param>
        private void OnSelectedSkillTagsChanged(IEnumerable<int> values)
        {
            var selectedIds = values?.ToList() ?? new List<int>();
            var ownedSkillsToRemove = ownedTags
                .Where(x => !selectedIds.Contains(x.SkillTag.SkillTagId))
                .ToList();

            foreach (var ownedSkill in ownedSkillsToRemove)
            {
                ownedTags.Remove(ownedSkill);
            }

            var skillsToAdd = availableTags
                .Where(x => selectedIds.Contains(x.SkillTagId) && !IsOwned(x.SkillTagId))
                .ToList();

            foreach (var skillTag in skillsToAdd)
            {
                ownedTags.Add(new OwnedSkill
                {
                    SkillTag = skillTag,
                    Owner = personModel
                });
            }

            ownedTags = ownedTags
                .OrderBy(x => x.SkillTag.Name)
                .ToList();
            UpdateSelectedSkillTagIds();
        }

        private void UpdateSelectedSkillTagIds()
            => selectedSkillTagIds = ownedTags.Select(x => x.SkillTag.SkillTagId).ToList();

        private bool IsOwned(int skillTagId)
            => ownedTags.Any(x => x.SkillTag.SkillTagId == skillTagId);

        private static string GetSkillElementId(int skillTagId)
            => $"skill-{skillTagId}";

        private async Task GoToSkillAsync(SkillTag skillTag)
        {
            if (IsOwned(skillTag.SkillTagId))
            {
                await JSRuntime.InvokeVoidAsync("scrollToElement", GetSkillElementId(skillTag.SkillTagId));
            }
        }

        /// <summary>
        /// When a skills tag is removed from the data list
        /// </summary>
        /// <param name="ownedTag">The skill to remove</param>
        private void OnDelete(OwnedSkill ownedTag)
        {
            var match = ownedTags.FirstOrDefault(x => x.SkillTag.SkillTagId == ownedTag.SkillTag.SkillTagId);
            if (match != null)
            {
                LogInformation($"Removing skill tag {ownedTag.SkillTag.Name}");
                ownedTags.Remove(match);
                ownedTags = ownedTags.OrderBy(x => x.SkillTag.Name).ToList();
                UpdateSelectedSkillTagIds();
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
