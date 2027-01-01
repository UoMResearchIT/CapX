// SPDX-FileCopyrightText: 2026 - 2027 University of Manchester
//
// SPDX-License-Identifier: apache-2.0

using System.Diagnostics;
using Microsoft.AspNetCore.Components;
using PPMTool.Data;
using PPMTool.Data.Entities;
using PPMTool.Data.Enums;
using PPMTool.Helpers;
using PPMTool.Models;
using PPMTool.Pages.Components;
using PPMTool.Services;
using Radzen;

namespace PPMTool.Pages
{
    public partial class AddTimesheet : DataGridPage<TimesheetEntry>
    {
        /// <summary>
        /// ID of the timesheet to edit if applicable
        /// </summary>
        [Parameter]
        public int? TimesheetId { get; set; }

        [Inject]
        private TimesheetService TimesheetService { get; set; }

        [Inject]
        private PersonService PersonService { get; set; }

        [Inject]
        private InnateCodeService InnateCodeService { get; set; }

        [Inject]
        public EmailService EmailService { get; set; }

        private Timesheet timesheet;
        private IList<InnateCode> innateCodeDropdownSource = new List<InnateCode>();
        private IEnumerable<InnateCodeTask> innateCodeTaskDropdownSource = new List<InnateCodeTask>();
        private double mondayHours;
        private double tuesdayHours;
        private double wednesdayHours;
        private double thursdayHours;
        private double fridayHours;
        private double saturdayHours;
        private double sundayHours;
        private double totalHours;
        private readonly int entryMinimum = 0;
        private readonly double entryStep = 0.25;
        private readonly string blankWhenZeroHoursFormat = "0.00;-0.00;#"; // positive, negative, zero
        private readonly Dictionary<string, string> dayColours = new Dictionary<string, string>
        {
            { "mon", "var(--rz-grid-foot-background-color)" },
            { "wed", "var(--rz-grid-foot-background-color)" },
            { "fri", "var(--rz-grid-foot-background-color)" },
            { "sat", "var(--rz-warning-lighter)" },
            { "sun", "var(--rz-warning-lighter)" }
        };
        private TimesheetStatus? newStatus;
        private Timesheet previousTimesheet;
        private Timesheet nextTimesheet;
        private WorkloadModelChange currentWLM;
        private WLMWeeklyDataChartItem wlmChartItem;
        private double totalFTEForTimesheet;
        private string timesheetHelpUrl = null;
        private bool allowTimesheetRefresh = false;

        // Permissions
        private bool CanEditEntries => timesheet?.IsPermittedToEditEntries(ActiveUser) ?? false;
        private bool CanReorderTemplate => timesheet?.IsPermittedToReorderTemplate(ActiveUser) ?? false;
        private bool CanSubmit => timesheet?.IsPermittedToSubmit(ActiveUser) ?? false;
        private bool CanRetract => timesheet?.IsPermittedToRetract(ActiveUser) ?? false;
        private bool CanApprove => timesheet?.IsPermittedToApprove(ActiveUser) ?? false;
        private bool CanReject => timesheet?.IsPermittedToReject(ActiveUser) ?? false;
        private bool CanDelete => timesheet?.IsPermittedToDelete(ActiveUser) ?? false;
        private bool CanSeeWLM => timesheet?.IsPermittedToSeeWLM(ActiveUser) ?? false;
        private bool CanRefreshFromTemplate =>
            CanEditEntries &&
            timesheet?.Status == TimesheetStatus.Rejected &&
            allowTimesheetRefresh &&
            entityToInsert == null &&
            entityToUpdate == null;

        protected override void OnInitialized()
        {
            base.OnInitialized();
            timesheetHelpUrl = GetSetting(SettingType.TimesheetHelpUrl);
        }

        protected override async Task OnParametersSetAsync()
        {
            await base.OnParametersSetAsync();

            Loading = true;
            StateHasChanged();

            EnqueueLoadData(GetTask);
        }

        /// <summary>
        /// Get the task to run in the background
        /// </summary>
        /// <returns></returns>
        /// <exception cref="Exception"></exception>
        private Task GetTask()
        {
            return Task.Run(async () =>
            {
                Debug.WriteLine("** Starting initialisation task...");

                // Handle if the user is not found
                if (ActiveUser == null)
                {
                    LogError($"No person found for {ActiveUserName} and they are accessing the add/edit timesheet page!");
                    return;
                }

                // If there is an ID, then lookup the timesheet
                if ((TimesheetId ?? 0) > 0)
                {
                    timesheet = TimesheetService.GetById(Context, TimesheetId);
                }

                // Check whether this user should have access or not
                if (timesheet != null && !timesheet.IsPermittedToView(ActiveUser))
                {
                    timesheet = null;
                }

                // If no timesheet and intention is create
                if (timesheet == null && TimesheetId == -1)
                {
                    return;
                }

                if (timesheet != null)
                {
                    // Get details for the prev/next timesheets based on the owner of the timesheet being viewed
                    // (to accommodate a manager looking at a staff timesheet).
                    previousTimesheet = null;
                    nextTimesheet = null;
                    DateTime previousDate = timesheet.StartDate.AddDays(-7);
                    DateTime nextDate = timesheet.StartDate.AddDays(7);
                    List<Timesheet> prevandnext = TimesheetService.GetAllTimesheetsForPersonInDateRange(Context, timesheet.Owner, previousDate, nextDate).ToList();
                    foreach (Timesheet t in prevandnext)
                    {
                        if (t.StartDate == previousDate) { previousTimesheet = t; }
                        if (t.StartDate == nextDate) { nextTimesheet = t; }
                    }

                    UpdateTimesheetRefreshAvailability();
                    PopulateDataGridDataSource();
                    UpdateDailyTotals();

                    // Innate codes are limited to active ones initially
                    await LoadInnateCodesAsync();

                    // Get WLM details of the staff member active at the time of the timesheet
                    Person personWithWLMData = PersonService.GetById(Context, timesheet.Owner.PersonId);
                    currentWLM = personWithWLMData.GetWorkloadModelOnDate(timesheet.StartDate) ?? new WorkloadModelChange();
                    wlmChartItem = WorkloadModelChartHelper.GetWorkloadModelChartData(timesheet.Owner, timesheet.StartDate, new List<Timesheet> { timesheet });

                    // Get total hours for the week across all duties
                    totalFTEForTimesheet = wlmChartItem.WeeklyValuesByDuty.Sum(x => x.Value);
                }

                LogInformation($"Viewing timesheet {timesheet?.TimesheetId} for {timesheet?.Owner?.Name}");
            }).ContinueWith(t =>
            {
                if (timesheet == null && TimesheetId == -1)
                {
                    // Get the start date for the new timesheet
                    var nextTimesheetStartDate = TimesheetService.GetNextTimesheetStartDateForUser(Context, ActiveUser?.Person);
                    timesheet = new Timesheet()
                    {
                        Owner = ActiveUser?.Person,
                        StartDate = nextTimesheetStartDate
                    };

                    // Immediately save the timesheet to the DB
                    int newId = TimesheetService.Add(Context, timesheet);

                    // If a duplicate is detected then throw an error as this should never happen
                    if (newId == -1)
                    {
                        throw new Exception("Error creating new timesheet!");
                    }
                    else
                    {
                        // Set-up the timesheet from the template
                        TimesheetService.SetupTimesheetFromTemplate(Context, timesheet, ActiveUser?.Person, InnateCodeService.GetAllTasks(Context));
                    }

                    // Redirect to the newly created Timesheet so refreshing the page
                    // with the -1 parameter doesn't create another new timesheet.
                    Navigation.NavigateTo($"timesheets/addtimesheet/{timesheet.TimesheetId}");

                    LogInformation($"Timesheet created with ID {timesheet?.TimesheetId} for {timesheet?.Owner?.Name}");
                }
                else
                {
                    Loading = false;
                    InvokeAsync(StateHasChanged);
                }
                Debug.WriteLine("** ...complete!");
            });
        }

        /// <summary>
        /// Method to get the timesheet entries for the datagrid
        /// </summary>
        private void PopulateDataGridDataSource()
        {
            if (timesheet.IsOwner(ActiveUser))
            {
                dataGridEntities = OrderByTemplate(
                    timesheet,
                    timesheet.Owner.TimesheetTemplateData);
            }
            else
            {
                dataGridEntities = timesheet.TimesheetEntries
                    .OrderBy(x => x.InnateCodeTask.Duty)
                    .ThenBy(x => x.InnateCodeTask.TaskName)
                    .ToList();
            }
        }

        /// <summary>
        /// Gets the user's template data to work with, and orders the timesheet entries accordingly.
        /// Items not part of the template get put at the end of the ordered list, ordered by InnateCodeTaskId
        /// </summary>
        /// <param name="timesheet">The timesheet being viewed</param>
        /// <param name="templateOrderDetail">The string of pipe-separated TaskIds detailing the user's template items</param>
        private List<TimesheetEntry> OrderByTemplate(Timesheet timesheet, string templateOrderDetail)
        {
            List<int> order = new List<int>();

            if (!string.IsNullOrEmpty(templateOrderDetail))
            {
                foreach (string s in templateOrderDetail.Split("|"))
                {
                    order.Add(int.Parse(s));
                }

                // Custom ordering
                var orderedResults = timesheet.TimesheetEntries
                    .OrderBy(r => order.IndexOf(r.InnateCodeTask.InnateCodeTaskId) == -1 ? int.MaxValue : order.IndexOf(r.InnateCodeTask.InnateCodeTaskId))
                    .ThenBy(r => r.InnateCodeTask.InnateCodeTaskId)
                    .ToList();

                // Sets a boolean for use in the datagrid to show which items are part of the template
                foreach (TimesheetEntry e in orderedResults)
                {
                    e.SetIsInTemplate(order.Contains(e.InnateCodeTask.InnateCodeTaskId));
                }

                return orderedResults;
            }
            else
            {
                return timesheet.TimesheetEntries.ToList();
            }
        }

        /// <summary>
        /// Updates timesheet refresh availability by checking whether a rejected timesheet with template data is
        /// missing any template task IDs in its current entries.
        /// </summary>
        /// <remarks>Refresh is disabled by default and remains disabled unless the timesheet is rejected
        /// and template task data is present.</remarks>
        private void UpdateTimesheetRefreshAvailability()
        {
            allowTimesheetRefresh = false;

            if (timesheet?.Status != TimesheetStatus.Rejected ||
                string.IsNullOrWhiteSpace(timesheet.Owner?.TimesheetTemplateData))
            {
                return;
            }

            var templateTaskIds = timesheet.Owner.TimesheetTemplateData
                .Split('|', StringSplitOptions.RemoveEmptyEntries)
                .Select(int.Parse)
                .ToHashSet();

            var existingTaskIds = timesheet.TimesheetEntries
                .Select(x => x.InnateCodeTaskId)
                .ToHashSet();

            allowTimesheetRefresh = templateTaskIds.Except(existingTaskIds).Any();
        }

        /// <summary>
        /// Adds tasks missing from the current rejected timesheet using the timesheet owner's template.
        /// Existing entries are retained.
        /// </summary>
        private async Task RefreshFromTimesheetTemplateAsync()
        {
            TimesheetService.SetupTimesheetFromTemplate(
                Context,
                timesheet,
                timesheet.Owner,
                InnateCodeService.GetAllTasks(Context),
                true);

            PopulateDataGridDataSource();
            UpdateTimesheetRefreshAvailability();
            UpdateDailyTotals();
            await LoadInnateCodesAsync();
            await dataGrid.Reload();

            ShowNotification(new CapXNotificationMessage
            {
                Severity = NotificationSeverity.Success,
                Summary = "Refreshed",
                Detail = timesheet.IsOwner(ActiveUser)
                    ? "Your timesheet task list has been refreshed from your template."
                    : $"{timesheet.Owner.Name}'s timesheet task list has been refreshed from their template."
            });
        }

        /// <summary>
        /// Method tied to the datagrid called when the column sorting icons are clicked.
        /// Uses the data passed to calculate what needs to be ordered and how.
        /// </summary>
        /// <param name="args"></param>
        void OnDataLoad(LoadDataArgs args)
        {
            IQueryable<TimesheetEntry> query = timesheet.TimesheetEntries.AsQueryable();

            // The ordering of timesheet entries depends on who is logged in 
            // and whose timesheet they are viewing
            if (!string.IsNullOrEmpty(args.OrderBy)) // Sorting link has been clicked
            {
                if (args.OrderBy.Contains("Duty"))
                {
                    // "WLM Task & Duty" column sorting has been clicked
                    query = args.OrderBy.EndsWith("desc")
                    ? query.OrderByDescending(e => e.InnateCodeTask.Duty.ToNiceString()).ThenBy(e => e.InnateCodeTask.TaskName)
                    : query.OrderBy(e => e.InnateCodeTask.Duty.ToNiceString()).ThenBy(e => e.InnateCodeTask.TaskName);
                }
                else
                {
                    // Innate code column sorting has been clicked
                    query = args.OrderBy.EndsWith("desc")
                    ? query.OrderByDescending(e => e.InnateCodeTask.InnateCode.ActivityCode)
                    : query.OrderBy(e => e.InnateCodeTask.InnateCode.ActivityCode);
                }

                dataGridEntities = query.ToList();
            }
            else
            {
                // Default is to order by the user's template if viewing their own timesheet
                PopulateDataGridDataSource();
            }
        }

        /// <summary>
        /// Load innate codes to populate the dropdown source. If there is a timesheet then remove codes that have been used and have no tasks left.
        /// </summary>
        private async Task LoadInnateCodesAsync()
        {
            Debug.WriteLine("** Loading innate codes...");

            // Get all active from the DB
            var temp = InnateCodeService.GetActive(Context).ToList();

            // If this timesheet contains codes that are not in the dropdown list then add them in
            foreach (var code in timesheet.TimesheetEntries.Select(x => x.InnateCodeTask.InnateCode))
            {
                if (!temp.Any(x => x.InnateCodeId == code.InnateCodeId))
                {
                    Debug.WriteLine($"** Loaded timesheet has inactive code: {code.GetCodeAsString()} -- adding to dropdown...");
                    temp.Add(code);
                }
            }

            // Remove codes that have been used on the timesheet already and have no tasks left
            var entries = await TimesheetService.GetEntriesForTimesheetAsync(Context, timesheet.TimesheetId);
            var codesInUse = entries.Select(x => x.InnateCodeTask).GroupBy(x => x.InnateCode);
            foreach (var code in codesInUse.Select(x => x.Key))
            {
                // Match code in use to active code in initial source
                var match = temp.FirstOrDefault(x => x.InnateCodeId == code.InnateCodeId);
                if (match != null)
                {
                    // If all tasks for this code are in use then remove the code from the dropdown source
                    if (match.Tasks.Count == codesInUse.FirstOrDefault(x => x.Key == code)?.Count())
                    {
                        temp.Remove(match);
                    }
                }
            }

            Debug.WriteLine($"** Populate code dropdown with {temp.Count} tasks");
            innateCodeDropdownSource = temp;
            await OnInnateCodeChangedAsync(null);
        }

        /// <summary>
        /// Determines whether a change to the specified timesheet status is permitted.
        /// </summary>
        /// <remarks>Permission is evaluated against the corresponding capability flag for each supported
        /// status. Unsupported statuses are not permitted.</remarks>
        /// <param name="status">The timesheet status to evaluate.</param>
        /// <returns><see langword="true"/> if the status change is permitted; otherwise, <see langword="false"/>.</returns>
        private bool IsPermittedStatusChange(TimesheetStatus? status)
        {
            return status switch
            {
                TimesheetStatus.New => CanRetract,
                TimesheetStatus.Submitted => CanSubmit,
                TimesheetStatus.Approved => CanApprove,
                TimesheetStatus.Rejected => CanReject,
                _ => false
            };
        }

        /// <summary>
        /// Method to sum up the total hours per day and for the whole timesheet
        /// </summary>
        private void UpdateDailyTotals()
        {
            // The entity to add has not been included in the datagrid entites list yet
            var allEntities = dataGridEntities;
            Debug.WriteLine($"** Hours changed, datagrid count = {dataGridEntities.Count}");
            if (entityToInsert != null && !allEntities.Contains(entityToInsert))
            {
                allEntities.Add(entityToInsert);
                Debug.WriteLine($"** Added entity, all entities count = {allEntities.Count}");
            }

            // Now sum up the hours
            mondayHours = allEntities.Sum(x => x.MondayHours);
            tuesdayHours = allEntities.Sum(x => x.TuesdayHours);
            wednesdayHours = allEntities.Sum(x => x.WednesdayHours);
            thursdayHours = allEntities.Sum(x => x.ThursdayHours);
            fridayHours = allEntities.Sum(x => x.FridayHours);
            saturdayHours = allEntities.Sum(x => x.SaturdayHours);
            sundayHours = allEntities.Sum(x => x.SundayHours);
            totalHours = mondayHours + tuesdayHours + wednesdayHours + thursdayHours + fridayHours + saturdayHours + sundayHours;

            // Manually update the total hours on the entities. Urgh!
            foreach (var entity in allEntities)
            {
                entity.UpdateTotalHours();
            }

            InvokeAsync(StateHasChanged);
        }

        /// <summary>
        /// Delete a timesheet with prompt
        /// </summary>
        private async Task DeleteTimesheet()
        {
            if (TimesheetId > 0)
            {
                // Prompt
                bool confirmed = await DialogService.Confirm($"You are about to delete this timesheet. This cannot be undone!",
                    "Delete Timesheet") ?? false;
                if (confirmed)
                {
                    LogInformation($"Deleting timesheet {timesheet.TimesheetId}");

                    // Delete from DB
                    TimesheetService.Delete(Context, timesheet);

                    // Navigate back
                    Navigation.NavigateTo("timesheets");
                }
            }
        }

        /// <summary>
        /// Method fired when the timesheet note is changed
        /// </summary>
        public void NoteChanged()
        {
            TimesheetService.Update(Context, timesheet);

            // Show notification for save action
            ShowNotification(new CapXNotificationMessage
            {
                Severity = NotificationSeverity.Success,
                Summary = "Saved",
                Detail = "Your timesheet has been updated."
            });
            return;
        }

        /// <summary>
        /// Handle the validation and submission of the timesheet.
        /// </summary>
        private async Task HandleValidSubmit()
        {
            // Validate before making any changes
            if (!IsPermittedStatusChange(newStatus))
            {
                SetErrorMessage(new StatusMessage(
                    "You are not permitted to make this status change.",
                    StatusMessage.MessageType.Error));
                return;
            }

            if (!await CanChangeStatus())
                return;

            // Get the value
            var targetStatus = newStatus!.Value;

            // Confirm the status change
            var confirmed = await DialogService.Confirm(
                $"By continuing you will change the status of this timesheet to \"{targetStatus.ToNiceString()}\".",
                "Change Timesheet Status") ?? false;

            if (!confirmed) return;

            // Get rejection note if required
            var rejectionNote = string.Empty;
            if (targetStatus == TimesheetStatus.Rejected)
            {
                // Present the dialog and handle button clicks
                var (confirmedRejection, note) = await ShowRejectionNoteDialog();
                if (!confirmedRejection) return;
                rejectionNote = note;
            }

            // Store status and update the current timesheet model
            var oldStatus = timesheet.Status;
            timesheet.Status = targetStatus;

            // Reset the errors
            ClearErrorMessage();

            // A submitted timesheet must contain at least one entry
            if (IsSubmitting() && dataGridEntities.Count == 0)
            {
                SetErrorMessage(new StatusMessage(
                    "You must have at least one entry in your timesheet to submit it!",
                    StatusMessage.MessageType.Error));

                timesheet.Status = oldStatus;
                return;
            }

            // Update the timesheet entries in the database if submitting
            if (IsSubmitting())
                UpdateTimesheetEntries();

            // Set the status change details if applicable
            SetStatusChangeDetails(oldStatus);

            // Save
            LogInformation(
                $"Saving timesheet {timesheet.CreatedDate.ToShortDateString()} for {timesheet.Owner.Name}. " +
                $"New status = {timesheet.Status.ToNiceString()}...");

            TimesheetService.Update(Context, timesheet);

            // Send notifications
            SendStatusChangeNotification(oldStatus, rejectionNote);

            // Saving leaves us on the page; status changes return to the list
            if (timesheet.Status != TimesheetStatus.New)
            {
                Navigation.NavigateTo("timesheets");
                return;
            }

            await dataGrid.Reload();
            StateHasChanged();
        }

        /// <summary>
        /// Send an email notification to the relevant parties based on the status change of the timesheet.
        /// </summary>
        /// <param name="oldStatus"></param>
        /// <param name="rejectionNote"></param>
        private void SendStatusChangeNotification(
            TimesheetStatus oldStatus,
            string rejectionNote)
        {
            // User submitted their own timesheet
            if (timesheet.Status == TimesheetStatus.Submitted &&
                oldStatus != TimesheetStatus.Submitted &&
                !timesheet.IsLineManager(ActiveUser))
            {
                Debug.WriteLine("** Sending an email to the Line Manager...");

                _ = EmailService.SendTimesheetSubmissionEmailNotificationAsync(
                    timesheet.Owner,
                    timesheet);
            }

            // Someone else rejected the owner's timesheet
            if (timesheet.Status == TimesheetStatus.Rejected &&
                timesheet.Owner != ActiveUser?.Person)
            {
                Debug.WriteLine("** Sending an email to the Timesheet Owner...");

                _ = EmailService.SendTimesheetRejectionEmailNotificationAsync(
                    timesheet,
                    rejectionNote);
            }
        }

        /// <summary>
        /// Set the date and user for the status change if applicable
        /// </summary>
        /// <param name="oldStatus"></param>
        private void SetStatusChangeDetails(TimesheetStatus oldStatus)
        {
            if (timesheet.Status == TimesheetStatus.New &&
                oldStatus != TimesheetStatus.Submitted)
            {
                return;
            }

            timesheet.DateStatusChanged = DateTime.Now;
            timesheet.StatusChangedBy = ActiveUser?.Person;
        }

        /// <summary>
        /// Check whether the timesheet can be submitted based on whether it contains any inactive tasks or activities
        /// </summary>
        /// <returns></returns>
        private async Task<bool> CanChangeStatus()
        {
            // Inactive codes are checked when submitting, except when
            // resubmitting a previously rejected timesheet.
            if (newStatus != TimesheetStatus.Submitted ||
                timesheet.Status == TimesheetStatus.Rejected ||
                timesheet.TimesheetEntries.Count == 0)
            {
                return true;
            }

            var hasInactiveTask = timesheet.TimesheetEntries.Any(x =>
                (!x.InnateCodeTask.IsActive || !x.InnateCodeTask.InnateCode.IsActive) &&
                x.TotalHours > 0);

            // Exit early if we are OK on task active status
            if (!hasInactiveTask) return true;

            await DialogService.Alert(
                "You cannot submit a timesheet which uses an inactive activity or task. " +
                "If you need a code to be reactivated then contact your project manager to organise this.",
                "Booked to Inactive Code");

            return false;
        }

        /// <summary>
        /// Check whether the timesheet is being submitted (or resubmitted after being rejected)
        /// </summary>
        /// <returns></returns>
        private bool IsSubmitting()
        {
            return timesheet.Status == TimesheetStatus.Submitted;
        }

        /// <summary>
        /// Update the timesheet entries in the database based on the current state of the datagrid.
        /// This method clears the existing entries in the timesheet and adds the current entries from the datagrid, removing any blank entries if the timesheet is being submitted.
        /// </summary>
        private void UpdateTimesheetEntries()
        {
            timesheet.TimesheetEntries.Clear();

            // Take a copy because dataGridEntities may change during processing
            var entries = dataGridEntities.ToList();

            Debug.WriteLine($"** {entries.Count} items in the datagrid");

            foreach (var entry in entries)
            {
                if (entry.TotalHours == 0 && IsSubmitting())
                {
                    LogInformation($"Removing blank timesheet entry from DB for {entry.GetSensibleObjectName()}...");
                    TimesheetService.DeleteEntry(Context, entry, false);
                    continue;
                }

                Debug.WriteLine($"** Adding entry {entry.GetSensibleObjectName()} to timesheet");
                timesheet.TimesheetEntries.Add(entry);
            }
        }

        /// <summary>
        /// Handle a change in the code on the first dropdown
        /// </summary>
        /// <param name="value"></param>
        private async Task OnInnateCodeChangedAsync(object value)
        {
            // If value is null then just clear the lists
            if (value == null)
            {
                Debug.WriteLine($"** Clearing task list");
                innateCodeTaskDropdownSource = new List<InnateCodeTask>();
                return;
            }

            // Load the innate tasks associated with the selected innate code
            Debug.WriteLine($"** Selected {value}");
            var tasks = innateCodeDropdownSource
                .FirstOrDefault(x => x.GetCodeAsString() == (value as string))?
                .Tasks
                .ToList();

            // Find all existing entries that use this same code
            var entries = await TimesheetService.GetEntriesForTimesheetAsync(Context, timesheet.TimesheetId);
            var tasksInUse = entries
                .Where(x => x.InnateCodeTask.InnateCode.GetCodeAsString() == (value as string))
                .Select(x => x.InnateCodeTask)
                .ToList();

            // Remove the tasks from the list that are already in use
            tasks?.RemoveAll(x => tasksInUse.Contains(x));

            // Now filter the remaining list to only include active tasks
            tasks = tasks?.Where(x => x.IsActive).ToList();

            // Assign the tasks
            innateCodeTaskDropdownSource = tasks;
            Debug.WriteLine($"** {tasks.Count} tasks in list");

            // If there is only one task then select it
            if (tasks.Count == 1)
            {
                entityToInsert.InnateCodeTask = tasks.First();
            }

            // Force a re-render
            StateHasChanged();
        }

        /// <summary>
        /// Do not track TimesheetEntry changes with Timesheet service so override
        /// </summary>
        /// <param name="entity"></param>
        protected override void OnCreateRow(TimesheetEntry entity)
        {
            LogInformation($"Add row to database for <{entity?.GetSensibleObjectName()}>");
            TimesheetService.AddEntry(Context, entity);

            // Keep the saved row in the grid source so later grid operations can find it.
            if (!dataGridEntities.Contains(entity))
            {
                dataGridEntities.Add(entity);
            }

            if (timesheet.IsOwner(ActiveUser))
            {
                TimesheetService.AddToTemplate(Context, timesheet.Owner, entity.InnateCodeTask);

                ShowNotification(new CapXNotificationMessage
                {
                    Severity = NotificationSeverity.Success,
                    Summary = "Updated",
                    Detail = "Your timesheet template has been updated. The added task row will show when you next create a new timesheet."
                });
            }
            else
            {
                ShowNotification(new CapXNotificationMessage
                {
                    Severity = NotificationSeverity.Success,
                    Summary = "Task added",
                    Detail = "The task row has been added to this timesheet."
                });
            }

            LoadInnateCodesAsync().GetAwaiter().GetResult();
            UpdateTimesheetRefreshAvailability();
        }

        /// <summary>
        /// Do not track TimesheetEntry changes with Timesheet service so override
        /// </summary>
        /// <param name="entity"></param>
        protected override void OnUpdateRow(TimesheetEntry entity)
        {
            LogInformation($"Update row in database for <{entity?.GetSensibleObjectName()}>");
            TimesheetService.UpdateEntry(Context, entity);

            // Saved hours must be reflected in the column and weekly totals immediately
            UpdateDailyTotals();
        }

        /// <summary>
        /// Necessary override since Timesheet and TimesheetEntry entities are edited on the same page
        /// </summary>
        /// <param name="entity"></param>
        protected override void CancelEdit(TimesheetEntry entity)
        {
            LogInformation($"Restore model and cancel edit row in view for <{entity?.GetSensibleObjectName()}>");
            Reset();
            TimesheetService.RestoreModel(Context, ref entity);
            dataGrid.CancelEditRow(entity);

            // Remove entries that have not been added to the DB
            var itemsToRemove = dataGridEntities.Where(x => x.TimesheetEntryId == 0).ToList();
            foreach (var e in itemsToRemove)
            {
                Debug.WriteLine($"** Removing empty entry {e.GetSensibleObjectName()}");
                dataGridEntities.Remove(e);
            }

            // Update the totals
            UpdateDailyTotals();
            entity.UpdateTotalHours();

            // Refresh the code and task dropdowns
            LoadInnateCodesAsync().GetAwaiter().GetResult();
        }

        /// <summary>
        /// Override to make sure we add the timesheet reference to the entry
        /// </summary>
        /// <returns></returns>
        protected override async Task InsertRow()
        {
            await base.InsertRow();
            entityToInsert.Timesheet = timesheet;
            LogInformation($"(Override) Add row in view for <{entityToInsert?.GetSensibleObjectName()}>");
        }

        /// <summary>
        /// Remove the entity from the DB table
        /// </summary>
        /// <param name="entity"></param>
        /// <returns></returns>
        protected override async Task DeleteRow(TimesheetEntry entity)
        {
            var ownerEditing = timesheet.IsOwner(ActiveUser);
            var message = ownerEditing
                ? "This task will be removed from your timesheet template. If you want it to remain on future timesheets, leave the row empty instead."
                : $"This task will be removed from {timesheet.Owner.Name}'s current timesheet. Their timesheet template will not be changed.";

            var confirmed = await DialogService.Confirm(message, "Delete Task Row") ?? false;
            if (!confirmed)
                return;

            if (ownerEditing)
                TimesheetService.DeleteFromTemplate(Context, timesheet.Owner, entity.InnateCodeTask);

            TimesheetService.DeleteEntry(Context, entity);

            // The grid reloads from this collection, so leave no stale deleted entry behind
            timesheet.TimesheetEntries.Remove(entity);
            await base.DeleteRow(entity);
            UpdateDailyTotals();
            await LoadInnateCodesAsync();
            UpdateTimesheetRefreshAvailability();

            ShowNotification(new CapXNotificationMessage
            {
                Severity = ownerEditing ? NotificationSeverity.Error : NotificationSeverity.Success,
                Summary = "Task removed",
                Detail = ownerEditing
                    ? "The task row has been removed from your template and will no longer appear by default on new timesheets."
                    : "The task row has been removed from this timesheet. The owner's template has not been changed."
            });
        }

        /// <summary>
        /// Method to handle the rendering of the datagrid cells. This is used to apply custom styling to the cells based on the data they contain.
        /// </summary>
        /// <param name="args"></param>
        private void CellRender(DataGridCellRenderEventArgs<TimesheetEntry> args)
        {
            // If the column property is null then we can't do anything
            if (args?.Column?.Property == null)
                return;

            // Check if the task is active or not based on the task itself and the owning activity
            var isActiveTask =
                (args.Data.InnateCodeTask?.IsActive ?? true) &&
                (args.Data.InnateCodeTask?.InnateCode?.IsActive ?? true);

            // Inactive tasks are highlighted in red and have a tooltip to explain why
            if (!isActiveTask)
            {
                // The "edge" (IsInTemplate column) is highlighted in red, the rest of the row is a lighter red
                var colour = args.Column.Property == "IsInTemplate"
                    ? "red"
                    : "var(--rz-danger-lighter)";

                args.Attributes["style"] = $"background-color: {colour};";
                args.Attributes["title"] = "Task or Activity is no longer active";
                return;
            }

            // Active tasks are highlighted based on the day of the week and whether they are part of the user's template
            string style = null;
            string title = null;

            // Day colour
            var theDay = args.Column.Title?.Clean();
            if (theDay != null && dayColours.TryGetValue(theDay, out var dayColour))
            {
                style = $"background-color: {dayColour};";
            }

            // Template styling
            if (args.Column.Property == "IsInTemplate" && args.Data.IsInTemplate == true)
            {
                style = "background-color: var(--rz-panel-menu-item-2nd-level-active-background-color);";
                title = timesheet.IsOwner(ActiveUser)
                    ? "Task is part of your template"
                    : "Task is part of the timesheet owner's template";
            }

            // Apply styling
            if (style != null)
                args.Attributes["style"] = style;

            if (title != null)
                args.Attributes["title"] = title;
        }

        /// <summary>
        /// Method to check the valid entered into an input and correct it if not in the allowable set of values
        /// </summary>
        /// <param name="value"></param>
        /// <param name="entry"></param>
        /// <param name="propertyName"></param>
        private void ValidateNumericInput(double value, TimesheetEntry entry, string propertyName)
        {
            // Ensure the value is within the range and adheres to the step
            var hasBeenCorrected = false;
            var idealValue = Math.Round(value / entryStep) * entryStep;
            if (value < entryMinimum)
            {
                value = entryMinimum;
                hasBeenCorrected = true;
            }
            else if (idealValue != value)
            {
                value = idealValue;
                hasBeenCorrected = true;
            }

            // Update the property with the validated value
            if (hasBeenCorrected)
            {
                switch (propertyName)
                {
                    case nameof(entry.MondayHours):
                        entry.MondayHours = value;
                        break;
                    case nameof(entry.TuesdayHours):
                        entry.TuesdayHours = value;
                        break;
                    case nameof(entry.WednesdayHours):
                        entry.WednesdayHours = value;
                        break;
                    case nameof(entry.ThursdayHours):
                        entry.ThursdayHours = value;
                        break;
                    case nameof(entry.FridayHours):
                        entry.FridayHours = value;
                        break;
                    case nameof(entry.SaturdayHours):
                        entry.SaturdayHours = value;
                        break;
                    case nameof(entry.SundayHours):
                        entry.SundayHours = value;
                        break;
                }

                // Show a notification to the user that their value has been corrected
                ShowNotification(new CapXNotificationMessage
                {
                    Severity = NotificationSeverity.Info,
                    Summary = "Value Adjusted",
                    Detail = $"Value must be greater than {entryMinimum} and in steps of {entryStep}. Value has been corrected."
                });
            }

            // Update the daily totals regardless of correction
            UpdateDailyTotals();
        }

        /// <summary>
        /// Method fired when an hours cell is changed. Validates the value and saves the entry straight away.
        /// </summary>
        /// <param name="value"></param>
        /// <param name="entry"></param>
        /// <param name="propertyName"></param>
        private void ValidateAndSaveHours(double value, TimesheetEntry entry, string propertyName)
        {
            ValidateNumericInput(value, entry, propertyName);

            // A row still being added is saved with its own save button
            var isRowBeingAdded = entry == entityToInsert;
            if (!isRowBeingAdded)
            {
                TimesheetService.UpdateEntry(Context, entry);
            }
        }

        /// <summary>
        /// Navigate to timesheet
        /// </summary>
        /// <param name="timesheet"></param>
        public void GoToTimesheet(Timesheet timesheet)
        {
            Navigation.NavigateTo($"timesheets/addtimesheet/{timesheet.TimesheetId}");
        }

        /// <summary>
        /// Opens the dialog with the ReorderTimesheet page as its content. The passed timesheet
        /// is only so we can return and reload the correct page that we came from
        /// </summary>
        /// <param name="timesheet"></param>
        private async Task ReorderTimesheetTemplate(Timesheet timesheet)
        {
            await DialogService.OpenAsync<ReorderTimesheet>("Drag and drop tasks to reorder them",
               new Dictionary<string, object>()
               {
                   { "TimesheetId", timesheet.TimesheetId },
                   { nameof(ReorderTimesheet.FormClosed), () => FormClosedHandler() }
               },
               new DialogOptions()
               {
                   ShowClose = false,
                   Width = "50%"
               });
        }

        /// <summary>
        /// Show the dialog to input a rejection note
        /// </summary>
        /// <returns>A tuple containing the status and the note.</returns>
        private async Task<(bool, string)> ShowRejectionNoteDialog()
        {
            var status = false;
            var note = string.Empty;

            // Show dialog and pass back the data in the callback
            var dialog = await DialogService.OpenAsync<TimesheetRejectedNoteComponent>($"Reject Timesheet for Week {timesheet.StartDate.ToShortDateString()}",
               new Dictionary<string, object>()
               {
                   {
                       nameof(TimesheetRejectedNoteComponent.OnNoteSubmitted), (Action<bool, string>)((submitted, text) => { status = submitted; note = text; })
                   }
               },
               new DialogOptions()
               {
                   ShowClose = false,
                   Width = "50%"
               });
            return (status, note);
        }

        /// <summary>
        /// Callback which runs when the template edit form closes
        /// </summary>
        private void FormClosedHandler()
        {
            // Force a reload of the page - seems the only way to be sure that we're getting the fresh data!
            Navigation.NavigateTo($"/timesheets/addtimesheet/{timesheet.TimesheetId.ToString()}", true);
        }
    }
}
