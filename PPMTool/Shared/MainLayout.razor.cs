// SPDX-FileCopyrightText: 2026 - 2027 University of Manchester
//
// SPDX-License-Identifier: apache-2.0

using System.Data;
using System.Diagnostics;
using Blazored.LocalStorage;
using Microsoft.AspNetCore.Components;
using Microsoft.EntityFrameworkCore;
using Microsoft.JSInterop;
using PPMTool.Data;
using PPMTool.Data.Context;
using PPMTool.Data.Entities;
using PPMTool.Data.Enums;
using PPMTool.Pages.Components;
using PPMTool.Services;
using Radzen;

namespace PPMTool.Shared
{
    public partial class MainLayout : LayoutComponentBase
    {
        [Inject]
        private PersonService PersonService { get; set; }

        [Inject]
        private ProjectService ProjectService { get; set; }

        [Inject]
        protected IDbContextFactory<PPMToolContext> ContextFactory { get; set; }

        [Inject]
        private IJSRuntime JSRuntime { get; set; }

        [Inject]
        private ILogger<MainLayout> Logger { get; set; }

        [Inject]
        private NavigationManager Navigation { get; set; }

        [Inject]
        private TimesheetService TimesheetService { get; set; }

        [Inject]
        private InnateCodeService InnateCodeService { get; set; }

        [Inject]
        private SkillTagService SkillTagService { get; set; }

        [Inject]
        private CompetencyService CompetencyService { get; set; }

        [Inject]
        private ILocalStorageService LocalStorage { get; set; }

        [Inject]
        private ThemeService ThemeService { get; set; }

        [Inject]
        private CssVariableService CssVariableService { get; set; }

        [Inject]
        private DialogService DialogService { get; set; }

        [Inject]
        private PrivacyNoticeService PrivacyNoticeService { get; set; }

        /// <summary>
        /// Whether there are any buttons or error messages to show in the action bar.
        /// </summary>
        public bool ShowActionBar => Buttons.Any() || ErrorMessage != null;

        /// <summary>
        /// Error message to show
        /// </summary>
        public StatusMessage ErrorMessage { get; private set; }

        // Action buttons to show in the action bar
        public List<ActionButton> Buttons { get; } = new();

        private bool sidebarExpanded = true;
        private string versionString;
        private string commitString;
        private string searchTerm;
        private readonly List<MagicBarItem> sourceData = new();
        private DotNetObjectReference<MainLayout> razorComponentReference;
        private LoginView loginView;
        private int totalTimesheetIssues;
        private int totalTimesheetCodesToDeactivate;
        private int totalIncompleteSkills;
        private int totalUnassessedCompetencies;
        private bool adminMenuItemExpanded = false;
        private int? activeUserPersonId;
        private RoleType activeUserRoleType;
        private int activeUserId;
        private AIChatComponent chatComponent;
        private bool privacyNoticeDialogOpen;

        /// <summary>
        /// Method to toggle the AI chat component.
        /// This method opens a side dialog containing the AI chat interface, allowing users to interact with the AI chat feature.
        /// </summary>
        /// <returns></returns>
        private async Task ToggleAiChatAsync()
        {
            if (chatComponent is null)
            {
                chatComponent = await DialogService.OpenSideAsync<AIChatComponent>(
                    $"{SettingsService.GetSetting(SettingType.ApplicationName)} Data Agent",
                    new Dictionary<string, object>()
                    {
                        [nameof(AIChatComponent.ActiveUserId)] = activeUserId
                    },
                    new SideDialogOptions
                    {
                        Width = "600px",
                        Resizable = true,
                        CssClass = "capx-ai-dialog"
                    }
                );
            }
            else
            {
                await DialogService.CloseSideAsync(chatComponent);
                chatComponent = null;
            }
        }

        /// <summary>
        /// Determines the CSS color variable to use for the banner based on the current environment and settings.
        /// </summary>
        /// <remarks>This method selects a different banner color in development environments when the
        /// corresponding setting is enabled, which can help visually distinguish development from production
        /// environments.</remarks>
        /// <returns>A string containing the CSS variable name for the banner color. Returns "var(--rz-danger)" if development
        /// banner colors are enabled and the environment is development; otherwise, returns "var(--rz-primary)".</returns>
        private string GetBannerColour()
        {
            if (SettingsService.GetSetting<bool>(SettingType.UseDevelopmentBannerColours, true))
            {
                if (Environment.IsDevelopment())
                {
                    return "var(--rz-danger)";
                }
            }
            return "var(--rz-primary)";
        }

        /// <summary>
        /// Specific object for populating the magic bar popup
        /// </summary>
        private class MagicBarItem
        {
            public int EntityId { get; }

            public string Name { get; }

            public string DisplayName { get; set; }

            public Type ItemType { get; }

            public MagicBarItem(Person person)
            {
                EntityId = person.PersonId;
                Name = person.Name;
                DisplayName = $"{person.Name} ({person.ShortName})";
                ItemType = typeof(Person);
            }

            public MagicBarItem(Project project)
            {
                EntityId = project.ProjectId;
                Name = project.Name;
                ItemType = typeof(Project);
            }
        }

        /// <summary>
        /// Model of an action button
        /// </summary>
        public class ActionButton
        {
            /// <summary>
            /// Text on the button
            /// </summary>
            public string Text { get; set; } = "Save";

            /// <summary>
            /// Icon on the button
            /// </summary>
            public string Icon { get; set; } = "check";

            /// <summary>
            /// Action to invoke when clicked
            /// </summary>
            public Action OnClick { get; set; }

            /// <summary>
            /// Whether the button should be disabled or not
            /// </summary>
            public bool Disabled { get; set; }

            /// <summary>
            /// Style of the button
            /// </summary>
            public ButtonStyle ButtonStyle { get; set; } = ButtonStyle.Primary;
        }

        protected override void OnInitialized()
        {
            base.OnInitialized();
            versionString = $"v{Configuration["VersionNumber"]}";
            commitString = $"#{ThisAssembly.Git.Commit}";
            razorComponentReference = DotNetObjectReference.Create(this);
        }

        protected override async Task OnAfterRenderAsync(bool firstRender)
        {
            await base.OnAfterRenderAsync(firstRender);

            // Apply the theme
            if (firstRender)
            {
                // Set the theme
                var useDarkMode = await LocalStorage.GetItemAsync<bool>("useDarkMode");
                Debug.WriteLine($"** Stored local value for darkmode = {useDarkMode}");
                await ThemeService.SetDarkLightAsync(useDarkMode, SettingsService, CssVariableService);
            }

            await ShowPrivacyNoticeIfRequiredAsync();

            // Set the person ID to show the skills tab
            if (activeUserPersonId == null)
            {
                // Store the active user person ID if they are associate with a person
                activeUserPersonId = loginView.ActiveUser?.Person?.PersonId;
                activeUserRoleType = loginView.ActiveUser?.RoleType ?? RoleType.None;

                if (activeUserPersonId != null)
                {
                    StateHasChanged();
                }
            }

            // Set the user ID
            activeUserId = loginView.ActiveUser?.UserId ?? 0;

            // Update the badges in the sidebar if necessary
            if (loginView != null && loginView.ActiveUser != null &&
                (FeatureService.IsFeatureEnabled(FeatureType.Timesheets) ||
                FeatureService.IsFeatureEnabled(FeatureType.Skills) ||
                FeatureService.IsFeatureEnabled(FeatureType.DevelopmentJourney)))
            {
                using (var context = ContextFactory.CreateDbContext())
                {
                    // Only query for the badges of features that are enabled
                    var oldTimesheetIssuesValue = totalTimesheetIssues;
                    var oldTimesheetCodeIssuesValue = totalTimesheetCodesToDeactivate;
                    var oldIncompleteSkillsValue = totalIncompleteSkills;
                    var oldUnassessedCompetenciesValue = totalUnassessedCompetencies;
                    totalTimesheetIssues = 0;
                    totalTimesheetCodesToDeactivate = 0;
                    totalIncompleteSkills = 0;
                    totalUnassessedCompetencies = 0;

                    if (FeatureService.IsFeatureEnabled(FeatureType.Timesheets))
                    {
                        // Update timesheet badge
                        totalTimesheetIssues = await TimesheetService.GetIssueCountAsync(context, activeUserPersonId ?? 0);

                        // Update timesheet code badge
                        totalTimesheetCodesToDeactivate = (await InnateCodeService.GetCodesToDeactivateAsync(context)).Count();
                    }

                    if (FeatureService.IsFeatureEnabled(FeatureType.Skills))
                    {
                        // Update skills badge
                        totalIncompleteSkills = await SkillTagService.GetIncompleteRecordCountAsync(context, activeUserPersonId ?? 0);
                    }

                    if (FeatureService.IsFeatureEnabled(FeatureType.DevelopmentJourney) && activeUserPersonId != null)
                    {
                        // Update competencies badge (only for users associated with a person)
                        totalUnassessedCompetencies = await CompetencyService.GetUnassessedCountAsync(context, activeUserPersonId.Value);
                    }

                    // Only call state has changed when something has changed
                    if (oldTimesheetCodeIssuesValue != totalTimesheetCodesToDeactivate ||
                        oldTimesheetIssuesValue != totalTimesheetIssues ||
                        oldIncompleteSkillsValue != totalIncompleteSkills ||
                        oldUnassessedCompetenciesValue != totalUnassessedCompetencies)
                    {
                        // Only expand the Admin menu item if SuperUser accessing the page and there are codes to be deactivated
                        adminMenuItemExpanded = totalTimesheetCodesToDeactivate > 0 && loginView.ActiveUser.RoleType == RoleType.Superuser;

                        // Now force a re-draw
                        StateHasChanged();
                    }
                }
            }
        }

        /// <summary>
        /// Displays the configured privacy notice when the active user has not acknowledged its current date.
        /// </summary>
        private async Task ShowPrivacyNoticeIfRequiredAsync()
        {
            var activeUser = loginView?.ActiveUser;
            var notice = PrivacyNoticeService.GetConfiguredNotice();

            if (activeUser == null ||
                notice == null ||
                !PPMTool.Services.PrivacyNoticeService.RequiresAcknowledgement(activeUser, notice) ||
                privacyNoticeDialogOpen)
            {
                return;
            }

            privacyNoticeDialogOpen = true;
            try
            {
                await DialogService.OpenAsync<PrivacyNoticeDialog>(
                    "Privacy notice",
                    new Dictionary<string, object>
                    {
                        [nameof(PrivacyNoticeDialog.NoticeContent)] = notice.Content,
                        [nameof(PrivacyNoticeDialog.NoticeUrl)] = notice.Url,
                        [nameof(PrivacyNoticeDialog.OnAcknowledge)] = async () =>
                        {
                            var acknowledgedAt = await PrivacyNoticeService.AcknowledgeAsync(activeUser.UserId, notice.Date);
                            activeUser.PrivacyNoticeAcknowledgedAt = acknowledgedAt;
                            activeUser.PrivacyNoticeAcknowledgedDate = notice.Date;
                        }
                    },
                    new DialogOptions
                    {
                        ShowTitle = false,
                        ShowClose = false,
                        CloseDialogOnEsc = false,
                        CloseDialogOnOverlayClick = false,
                        Width = "min(95vw, 48rem)",
                        CssClass = "privacy-notice-dialog",
                        WrapperCssClass = "privacy-notice-dialog-wrapper",
                        AriaLabel = "Privacy notice"
                    });
            }
            finally
            {
                privacyNoticeDialogOpen = false;
            }
        }

        /// <summary>
        /// Clear the magic bar
        /// </summary>
        private void ClearMagicBar()
        {
            searchTerm = string.Empty;
            OnSearchTermEntered();
            StateHasChanged();
        }

        /// <summary>
        /// Kicked off when a search term is entered into the magic bar
        /// </summary>
        private async void OnSearchTermEntered()
        {
            using (var context = ContextFactory.CreateDbContext())
            {
                // If nothing being typed
                if (string.IsNullOrWhiteSpace(searchTerm.Trim()))
                {
                    // Hide the popup if it is visible
                    Logger?.LogInformation("Hiding magic bar popup...");
                    await JSRuntime.InvokeVoidAsync("toggleAutocompletePopup", false, null, razorComponentReference);
                    return;
                }

                // Pull the sources from the DB
                var matchingPeople = (await PersonService.GetAllShallowAsync(context))
                .Where(x =>
                    x.Name.ToLower().Contains(searchTerm.Clean()) ||
                    x.ShortName.ToLower().Contains(searchTerm.Clean())
                );
                var matchingProjects = ProjectService.GetAllShallow(context)
                .Where(x =>
                    ProjectService.GetFullName(x).ToLower().Contains(searchTerm.Clean()) ||
                    x.PI.ToLower().Contains(searchTerm.Clean())
                );

                // Add to source
                sourceData.Clear();
                foreach (var person in matchingPeople)
                {
                    sourceData.Add(new MagicBarItem(person));
                }
                foreach (var project in matchingProjects)
                {
                    sourceData.Add(new MagicBarItem(project)
                    {
                        DisplayName = $"{ProjectService.GetFullName(project)} ({project.PI})"
                    });
                }
                sourceData.OrderBy(x => x.DisplayName);

                Debug.WriteLine($"** Source data contains {sourceData.Count} items!");

                // Send the source data to JS to have it display it in a popup
                Logger?.LogInformation("Updating magic bar popup...");
                await JSRuntime.InvokeVoidAsync("toggleAutocompletePopup", sourceData.Count > 0, sourceData.Select(x => x.DisplayName), razorComponentReference);
            }
        }

        /// <summary>
        /// Can be invoked from JS when an item in the popup is clicked.
        /// Navigates to the apporpriate page
        /// </summary>
        /// <param name="selectedItem"></param>
        [JSInvokable]
        public void OnItemSelected(string selectedItem)
        {
            Debug.WriteLine($"** Selected item: {selectedItem}");
            var match = sourceData.FirstOrDefault(x => x.DisplayName == selectedItem);
            if (match != null)
            {
                if (match.ItemType == typeof(Project))
                {
                    Navigation.NavigateTo($"projects/projectdetails/{match.EntityId}");
                }
                else
                {
                    Navigation.NavigateTo($"people/addperson/{match.EntityId}");
                }
            }
            ClearMagicBar();
        }

        /// <summary>
        /// Called when dispose is called on the layout itself
        /// </summary>
        public void Dispose()
        {
            razorComponentReference?.Dispose();
        }

        /// <summary>
        /// Helper to set buttons
        /// </summary>
        /// <param name="buttons"></param>
        public void SetButtons(IEnumerable<ActionButton> buttons)
        {
            Buttons.Clear();
            Buttons.AddRange(buttons);
            StateHasChanged();
        }

        /// <summary>
        /// Set the error message
        /// </summary>
        /// <param name="message"></param>
        public void SetErrorMessage(StatusMessage message)
        {
            ErrorMessage = message;
            StateHasChanged();
        }

        /// <summary>
        /// Reset the action bar completely to initial state
        /// </summary>
        public void Reset()
        {
            Buttons.Clear();
            ErrorMessage = null;
            StateHasChanged();
        }

        /// <summary>
        /// Clears the error message
        /// </summary>
        public void ClearErrorMessage()
        {
            ErrorMessage = null;
            StateHasChanged();
        }

        /// <summary>
        /// Force a redraw of the component
        /// </summary>
        internal void Render()
        {
            StateHasChanged();
        }
    }
}
