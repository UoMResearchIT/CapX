// SPDX-FileCopyrightText: 2026 University of Manchester
//
// SPDX-License-Identifier: apache-2.0

using System.Data;
using System.Diagnostics;
using System.Linq.Dynamic.Core;
using System.Text.RegularExpressions;
using ApexCharts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.EntityFrameworkCore;
using Microsoft.JSInterop;
using PPMTool.Data;
using PPMTool.Data.Entities;
using PPMTool.Data.Enums;
using PPMTool.Helpers;
using PPMTool.Models;
using PPMTool.Pages.Components;
using PPMTool.Services;
using PPMTool.Services.StatusEvaluators;
using Radzen;
using Radzen.Blazor;

namespace PPMTool.Pages
{
    [Authorize(Roles = "Manager,Superuser,Developer,Reader,Finance")]
    public partial class ProjectDetails : BasePage
    {
        [Inject]
        private ProjectService ProjectService { get; set; }

        [Inject]
        private NoteService NoteService { get; set; }

        [Inject]
        private IJSRuntime JS { get; set; }

        [Inject]
        private EmailService EmailService { get; set; }

        [Inject]
        private IConfiguration Configuration { get; set; }

        [Inject]
        private DialogService DialogService { get; set; }

        [Inject]
        private InvoiceService InvoiceService { get; set; }

        [Inject]
        private PaymentService PaymentService { get; set; }

        [Inject]
        private FundingSourceService FundingSourceService { get; set; }

        [Inject]
        private SkillTagService SkillTagService { get; set; }

        [Inject]
        private PersonService PersonService { get; set; }

        [Inject]
        private HtmlContentSanitizerService HtmlContentSanitizer { get; set; }

        [Inject]
        private ProjectStatusEvaluator ProjectStatusEvaluator { get; set; }

        [Inject]
        private SubTaskStatusEvaluator SubTaskStatusEvaluator { get; set; }

        [Parameter]
        public int? ProjectId { get; set; }

        [Parameter]
        [SupplyParameterFromQuery(Name = "rtp")]
        public int? RTP { get; set; }

        [Parameter]
        [SupplyParameterFromQuery(Name = "filteredNote")]
        public int? FilteredNote { get; set; }

        [Parameter]
        [SupplyParameterFromQuery(Name = "filterDueNotes")]
        public bool FilterDueNotes { get; set; }

        // Chart stuff
        private List<GanttBlock> confirmedBlocks;
        private List<GanttBlock> provisionalBlocks;
        private List<GanttBlock> absenceBlocks;
        private List<ChartHelper.WeeklyTaskEffort> burnUpChartSource;
        private ApexChartOptions<GanttBlock> ganttChartOptions;
        private ApexChartOptions<ChartHelper.WeeklyTaskEffort> burnUpChartOptions;
        private bool groupLinkedTasks = true;
        private ApexChart<GanttBlock> scheduleChart;
        private bool loadingBurnUpChart = false;
        IEnumerable<Person> resources = new List<Person>();
        IList<Person> selectedResources = new List<Person>();

        // Basics
        private Project project;
        private FinanceSummaryItem financeSummaryItem;
        private bool isCurrentUserFollowing;
        private bool isProjectManager;
        private IEnumerable<SkillTag> skillsRequiredForProject;

        // Task grid
        private int count;
        private List<SubTask> allTasks;
        private IList<SubTask> gridTasks;

        // Notes
        private List<Note> allNotes;
        private bool isEditExistingNote;
        private bool editorVisible;
        private Note noteModel;
        private IList<Person> mentions;

        /// <summary>
        /// Intermediate property to hold the HTML from the editor to so we can sanitise before updating the actual model
        /// </summary>
        private string NoteHtmlContentValue
        {
            get => noteModel?.HtmlContent ?? string.Empty;
            set
            {
                if (noteModel == null) return;
                noteModel.HtmlContent = HtmlContentSanitizer.Sanitize(value);
            }
        }
        private string noteSearchTerms;
        private List<Note> filteredNotes;
        private bool showOnlyFinanceNotes;
        private bool showOnlyDueItems;
        private bool sortByDueDate;
        private readonly MentionState mention = new();
        private IList<Person> mentionables;
        private IList<Person> cachedMentionables;
        private RadzenHtmlEditor htmlEditor;
        private bool bound;
        private bool suppressNextInput;
        private string abbrev;

        // Loading parameter cache
        private int? lastRTP;
        private int? lastId;
        private int? lastNote;
        private bool lastDue;
        private CancellationTokenSource loadCts;

        // Feature statuses for ease of showing/hiding aspects of the page
        private bool financeEnabled;
        private bool timesheetsEnabled;
        private bool skillsEnabled;
        private bool absencesEnabled;

        /// <summary>
        /// Mention state
        /// </summary>
        private class MentionState
        {
            public bool Visible { get; set; }
            public char? Trigger { get; set; } = '@';
            public string Query { get; set; } = string.Empty;
            public string TopPx { get; set; } = "0px";
            public string LeftPx { get; set; } = "0px";
            public int? HighlightedId { get; set; }
            public List<Person> FilteredPeople { get; set; } = new();
        }


        /// <summary>
        ///  Container for JS interop result
        /// </summary>
        private class TokenInfo
        {
            public bool HasTrigger { get; set; }
            public char Trigger { get; set; }
            public string Text { get; set; }
            public double ClientTop { get; set; }
            public double ClientLeft { get; set; }
            public double ClientHeight { get; set; }
        }

        protected override string GetStorageTag() => "project-details";

        /// <summary>
        /// Fired when the component is first created - used here to check feature flags and log the page view
        /// </summary>
        protected override void OnInitialized()
        {
            base.OnInitialized();
            financeEnabled = FeatureService.IsFeatureEnabled(FeatureType.ProjectFinance);
            timesheetsEnabled = FeatureService.IsFeatureEnabled(FeatureType.Timesheets);
            skillsEnabled = FeatureService.IsFeatureEnabled(FeatureType.Skills);
            absencesEnabled = FeatureService.IsFeatureEnabled(FeatureType.Absences);
            abbrev = GetSetting(SettingType.ProjectAbbreviation);
            LogInformation("Viewing project details");
        }

        /// <summary>
        /// Fired when the paramters are changed
        /// </summary>
        protected override async Task OnParametersSetAsync()
        {
            await base.OnParametersSetAsync();

            // Detect parameter change safely
            bool changed =
                lastRTP != RTP ||
                lastId != ProjectId ||
                lastNote != FilteredNote ||
                lastDue != FilterDueNotes;

            Debug.WriteLine($"** [Project Details] OnParameters fired - changed={changed}");

            if (!changed)
                return;

            // Cancel any in-flight loads
            loadCts?.Cancel();
            loadCts = new CancellationTokenSource();

            // Snapshot parameters (null-safe)
            lastRTP = RTP;
            lastId = ProjectId;
            lastNote = FilteredNote;
            lastDue = FilterDueNotes;

            try
            {
                await LoadDataAsync(loadCts.Token);

                if (ProjectId is null)
                {
                    Navigation.NavigateTo("nothinghere");
                    return;
                }

                if (!Navigation.Uri.Contains("projects/projectdetails"))
                {
                    Navigation.NavigateTo(Navigation.Uri.Replace("/projectdetails", "/projects/projectdetails"));
                    return;
                }
            }
            catch (OperationCanceledException)
            {
                Debug.WriteLine("** Load cancelled");
            }
        }

        /// <summary>
        /// Method to get the background task that does all the intialisation work
        /// </summary>
        /// <returns></returns>
        private async Task LoadDataAsync(CancellationToken ct)
        {
            Debug.WriteLine("** [Project Details] Loading Data...");

            try
            {
                Loading = true;
                await Task.Yield();

                // Setup initial state
                showOnlyFinanceNotes = ActiveUserRoleType == RoleType.Finance;
                noteModel = new Note
                {
                    IsFinanceInfo = ActiveUserRoleType == RoleType.Finance
                };

                // Reset the search box
                noteSearchTerms = string.Empty;

                // Filter the mentions reset
                cachedMentionables = UserService
                    .GetAll(Context)
                    .Where(x => x.RoleType == RoleType.Manager || x.RoleType == RoleType.Superuser)
                    .DistinctBy(x => x.Person)
                    .Select(x => x.Person)
                    .ToList();
                mentionables = cachedMentionables;

                // Check if we can proceed
                if (ct.IsCancellationRequested) return;

                // Query string only consulted when Project ID is not specified in URL
                if (ProjectId == null && RTP != null)
                {
                    // Try get the project
                    ProjectId = ProjectService.GetAll(Context).FirstOrDefault(x => x.RTP == RTP)?.ProjectId;
                }

                // Load the project details if an ID was resolved
                if (ProjectId != null)
                {
                    project = ProjectService.GetAll(Context).FirstOrDefault(x => x.ProjectId == ProjectId);
                    var sources = FundingSourceService.GetAll(Context).Where(x => x.Project.ProjectId == ProjectId);

                    // Generate the list of skills
                    skillsRequiredForProject = SkillTagService.GetSkillsForProject(Context, project.ProjectId);

                    // Generate the funds requested and received
                    var transactions = FinanceHelper.ComputeTransactionBreakdown(
                        project.CostModel,
                        project.SubTasks,
                        sources,
                        InvoiceService.GetFundsRequested(Context, project.ProjectId),
                        PaymentService.GetFundsReceived(Context, project.ProjectId)
                    );

                    // Generate the finance item for the project
                    financeSummaryItem = new FinanceSummaryItem(
                        project,
                        project.School,
                        project.ProjectManager,
                        project.SubTasks?.RoundedSum(x => x.ActualWorkHours) ?? 0,
                        transactions
                    );

                    // Check if we can proceed
                    if (ct.IsCancellationRequested) return;

                    // Load the task grid
                    allTasks = project.SubTasks.OrderBy(x => x.StartDate).ToList();
                    LoadTaskData(new LoadDataArgs());

                    // Populate the resource dropdown
                    var resourceIds = project.SubTasks
                        .SelectMany(x => x.AssignedResources.Select(x => x.Person.PersonId))
                        .DistinctBy(x => x) ?? new List<int>();
                    var tempResourceNames = new List<Person>();
                    foreach (var id in resourceIds)
                    {
                        var person = PersonService.GetById(Context, id);
                        if (person != null)
                        {
                            tempResourceNames.Add(person);
                        }
                    }
                    resources = tempResourceNames;

                    // Check if we can proceed
                    if (ct.IsCancellationRequested) return;

                    // Go fetch the notes
                    LoadNotes();

                    // Check if we can proceed
                    if (ct.IsCancellationRequested) return;

                    // Load charts
                    LoadGanttChart();
                    LoadBurnUpChart();
                }

                LogInformation($"Viewing project details for {abbrev}-{project?.RTP}");
            }
            finally
            {
                Debug.WriteLine("** [Project Details] ...Finished Loading Data!");
                Loading = false;
                StateHasChanged();
            }
        }

        /// <summary>
        /// Fired once the page has been rendered
        /// </summary>
        /// <param name="firstRender"></param>
        /// <returns></returns>
        protected override async Task OnAfterRenderAsync(bool firstRender)
        {
            await base.OnAfterRenderAsync(firstRender);

            if (firstRender)
            {
                Debug.WriteLine("** [Project Details] After Render - first render!");

                // Load the swtich state from session storage
                groupLinkedTasks = await SessionStorage.GetItemAsync<bool?>($"{GetStorageTag()}-group-linked") ?? true;
                StateHasChanged();
                Debug.WriteLine($"** Loaded from session storage Group Linked = {groupLinkedTasks}");

                // Create a reference to self in JS
                await JS.InvokeVoidAsync("setDotNetReference", DotNetObjectReference.Create(this));

                // Bind keydown event
                if (!bound)
                {
                    bound = true;
                    await JS.InvokeVoidAsync("mentions.bindKeydown", "#editor-entry");
                }

                // Do the JS highlighting and scrolling if required
                await FilterHighlightScrollNotesAsync();
            }
        }

        /// <summary>
        /// Loads notes from the DB based on the state of the filter switches
        /// </summary>
        /// <returns></returns>
        private void LoadNotes()
        {
            // Set defaults applying from the parameters later
            showOnlyDueItems = false;
            sortByDueDate = false;

            // Set the switches based on the parameters
            if (FilterDueNotes)
            {
                showOnlyDueItems = true;
                sortByDueDate = true;
            }

            // If parameter is present to filter to a specific note then set in search box
            // if the search box is empty
            if (string.IsNullOrWhiteSpace(noteSearchTerms) && FilteredNote != null)
            {
                // Set the search term to filter
                noteSearchTerms = $"#id={FilteredNote}";
            }

            // Get the notes from the DB based on what is needed
            LoadNotesFromDB();
        }

        /// <summary>
        /// Method to filter the notes and invoke JS to based on the search terms to highlight and scroll to notes as required
        /// </summary>
        private async Task FilterHighlightScrollNotesAsync()
        {
            // Clear any existing highlights
            await JS.InvokeVoidAsync("clearHighlightInNotes");
            await Task.Delay(500);

            // No search terms so show all
            if (string.IsNullOrWhiteSpace(noteSearchTerms))
            {
                // Reset the filtered note if it was set
                if (FilteredNote != null)
                {
                    FilteredNote = null;
                    lastNote = null;
                    await JS.InvokeVoidAsync("removeQueryParameter", "filteredNote");
                }

                filteredNotes = allNotes;
                Debug.WriteLine($"** Notes reset");
                StateHasChanged();
                await Task.Yield();
            }

            // Search terms are present so filter the list content
            else
            {
                // Search by DB ID (useful for resolving links)
                if (noteSearchTerms.StartsWith("#id=") && noteSearchTerms.Length > 4 && int.TryParse(noteSearchTerms.Substring(4), out int noteId))
                {
                    filteredNotes = allNotes.Where(x => x.NoteId == noteId).ToList();
                    Debug.WriteLine($"** Filtered based on ID {noteId} giving {filteredNotes.Count} notes.");

                    // Re-render the view and allow a redraw by yiedling
                    StateHasChanged();
                    await Task.Yield();

                    // Call JS function to scroll to the note based on what should now be displayed
                    await JS.InvokeVoidAsync("scrollToElement", $"note_{noteId}");
                }
                else
                {
                    // Filter based on the search terms (plain text content)
                    filteredNotes = allNotes.Where(x =>
                    {
                        var plainText = HtmlHelper.ConvertToPlainText(x.HtmlContent);
                        return plainText.ToLower().Contains(noteSearchTerms.Clean());
                    }).ToList();

                    Debug.WriteLine($"** Filtered based on \"{noteSearchTerms}\" giving {filteredNotes.Count} notes.");

                    // Re-render the view and allow a redraw by yiedling
                    StateHasChanged();
                    await Task.Yield();

                    // Call JS function to highlight the terms of what now will be displayed
                    await JS.InvokeVoidAsync("highlightInNotes", noteSearchTerms.Trim());
                    await Task.Delay(500);
                }
            }

            // Check whether due notes are currently being shown before auto-scrolling
            if (showOnlyDueItems && filteredNotes?.Count > 0)
            {
                // Refresh then scroll last due note into view
                await Task.Delay(300);
                await JS.InvokeVoidAsync("scrollToElement", $"note_{filteredNotes.LastOrDefault()?.NoteId}");
            }
        }

        /// <summary>
        /// Method to load the data for the schedule chart
        /// </summary>
        private void LoadGanttChart()
        {
            Debug.WriteLine("** [Project Details] Loading Gantt...");

            // Generate the blocks for the schedule chart
            var allBlocks = new List<GanttBlock>();
            foreach (var t in allTasks)
            {
                // Initialise as the task name
                var groupName = t.Name;

                if (t.Predecessor != null)
                {
                    // Find predecessor in the existing list
                    var match = allBlocks.FirstOrDefault(x => x.Task.SubTaskId == t.Predecessor.SubTaskId);
                    if (match != null)
                    {
                        groupName = match.PredecessorGroupName;
                    }
                    else
                    {
                        Debug.WriteLine("** Shouldn't be here but predecessor grouping will fail!");
                        LogError("Cannot find predecessor task in temporary list!");
                    }
                }

                // Add to the list of blocks
                allBlocks.Add(new GanttBlock(t, groupName, duty: t.TaskDuty));
            }

            // Block duty grouped then each group by StartDate ascending
            allBlocks = allBlocks
                .OrderBy(x => x.BlockDuty.GetGanttSortOrder())
                .ThenBy(x => x.Task.StartDate)
                .ToList();

            // Fill in the data
            ChartHelper.CompleteChartSeries(
                allBlocks,
                c => new GanttBlock(new SubTask() { Name = c.Task.Name, StartDate = DateTime.Today, EndDate = DateTime.Today }, c.PredecessorGroupName, true),
                out confirmedBlocks,
                out provisionalBlocks
            );

            // Absences are a separate series, with their blocks placed on the row of the task they affect
            absenceBlocks = absencesEnabled
                ? allBlocks.SelectMany(BuildAbsenceBlocksForTask).ToList()
                : new List<GanttBlock>();

            // Update the UI                    
            isCurrentUserFollowing = project.Followers.Any(x => x.Name == ActiveUser?.Name) ||
                project.ProjectManager?.Name == ActiveUser?.Name;
            isProjectManager = ActiveUserRoleType == RoleType.Superuser || (ActiveUserRoleType == RoleType.Manager && ActiveUser?.Person?.PersonId == project?.ProjectManager?.PersonId);

            ganttChartOptions = new ApexChartOptions<GanttBlock>
            {
                Chart = new Chart
                {
                    Zoom = new Zoom
                    {
                        AllowMouseWheelZoom = false
                    }
                },
                PlotOptions = new PlotOptions
                {
                    Bar = new PlotOptionsBar
                    {
                        Horizontal = true,
                        RangeBarGroupRows = true
                    }
                },
                Fill = new Fill
                {
                    Opacity = 1,
                    Type = new FillTypeSelections(new FillType[] { FillType.Solid, FillType.Pattern }),
                    Pattern = new FillPattern
                    {
                        Style = new FillPatternStyleSelections(new FillPatternStyle[] { FillPatternStyle.SlantedLines }),
                    }
                },
                Legend = new ApexCharts.Legend
                {
                    Show = false
                },
                Annotations = new Annotations
                {
                    Xaxis = new List<AnnotationsXAxis>
                    {
                        new AnnotationsXAxis()
                        {
                            X = DateTime.Today.ToUnixTimeMilliseconds(),
                            BorderWidth = 2,
                            StrokeDashArray = 5,
                            BorderColor = "red",
                            Label = new Label
                            {
                                Text = "Current Week",
                                Position = LabelPosition.Right
                            }
                        }
                    }
                }
            };

            // Update the Gantt chart axis limits
            UpdateScheduleChartAxisLimits();
            Debug.WriteLine("** [Project Details] ...Finished Loading Gantt!");
        }

        /// <summary>
        /// Builds the absence blocks for a single task, so that absences of the assigned resources are
        /// shown on the row of the task they affect. Absences of different people can overlap and
        /// overlapping bars hide each other on the chart so the task is split into periods in which
        /// the same people are absent throughout and each period with an absence becomes one block.
        /// </summary>
        /// <param name="taskBlock">The block of the task to build the absence blocks for</param>
        /// <returns></returns>
        private static List<GanttBlock> BuildAbsenceBlocksForTask(GanttBlock taskBlock)
        {
            var absenceBlocks = new List<GanttBlock>();
            var task = taskBlock.Task;

            // Every absence of everyone assigned to the task. Those outside the task dates need no
            // filtering here as they never cover a period of the task.
            var absences = task.AssignedResources.SelectMany(r => r.Person.Absences).ToList();

            foreach (var period in GetAbsencePeriods(task, absences))
            {
                var absencesInPeriod = absences.Where(x => x.CoversPeriod(period.Start, period.End)).ToList();

                // Periods in which nobody is absent get no block
                if (absencesInPeriod.Count > 0)
                {
                    absenceBlocks.Add(new GanttBlock(
                        task,
                        taskBlock.PredecessorGroupName,
                        duty: taskBlock.BlockDuty,
                        absences: absencesInPeriod,
                        startDate: period.Start,
                        endDate: period.End
                    ));
                }
            }

            return absenceBlocks;
        }

        /// <summary>
        /// Splits the task into periods, in date order, in which the same people are absent throughout.
        /// The periods cover the whole task, so they include the periods in which nobody is absent.
        /// </summary>
        /// <param name="task">The task to split into periods</param>
        /// <param name="absences">The absences of the resources assigned to the task</param>
        /// <returns>The first and last day of each period</returns>
        private static List<(DateTime Start, DateTime End)> GetAbsencePeriods(SubTask task, List<Absence> absences)
        {
            var taskStart = task.StartDate.Date;
            var dayAfterTaskEnd = task.EndDate.Date.AddDays(1);

            // A new period starts at the task start, at the start of each absence and on the day after each
            // absence ends. The day after the task ends is added so that the last period has an end.
            var periodStartDates = new List<DateTime> { taskStart, dayAfterTaskEnd };
            foreach (var absence in absences)
            {
                periodStartDates.Add(absence.StartDate.Date);

                // An absence with no end date carries on until the task ends
                if (absence.EndDate != null)
                {
                    periodStartDates.Add(absence.EndDate.Value.Date.AddDays(1));
                }
            }

            // Dates outside the task are dropped, which trims the absences to the task dates
            periodStartDates = periodStartDates
                .Where(x => x >= taskStart && x <= dayAfterTaskEnd)
                .Distinct()
                .OrderBy(x => x)
                .ToList();

            // Each period runs from its start date up to the day before the next period starts
            var periods = new List<(DateTime Start, DateTime End)>();
            for (var i = 0; i < periodStartDates.Count - 1; i++)
            {
                periods.Add((periodStartDates[i], periodStartDates[i + 1].AddDays(-1)));
            }

            return periods;
        }

        /// <summary>
        /// Method to load the burn-up chart
        /// </summary>
        private void LoadBurnUpChart()
        {
            Debug.WriteLine("** [Project Details] Loading Burn-Up...");

            // Create the burn-up chart items
            burnUpChartSource = new List<ChartHelper.WeeklyTaskEffort>();

            // Get details of weekly effort
            var temp = ChartHelper.GetWeeklyTaskEffortItems(project.SubTasks).ToList();
            Debug.WriteLine($"** Returned {temp.Count} weeks of items; {temp.FirstOrDefault()?.ResourceEffort.Count} unqiue resources.");

            // Generate burn-up series by aggregating the values
            for (var i = 0; i < temp.Count; ++i)
            {
                var lastWeek = i == 0 ? null : burnUpChartSource[i - 1];
                var thisWeek = temp[i];
                burnUpChartSource.Add(new ChartHelper.WeeklyTaskEffort(thisWeek, lastWeek));
            }

            // Early exit if chartSource has no data
            if (burnUpChartSource.Count < 1) return;

            // Create a new data point to indicate progress
            var seriesStart = burnUpChartSource.Min(x => x.WeekDate);
            var seriesEnd = burnUpChartSource.Max(x => x.WeekDate);
            var todayLine = DateTime.Today;

            // If the task has started yet or has already finished then x coordinate is the limits of the series
            if (DateTime.Today < seriesStart) todayLine = seriesStart;
            else if (DateTime.Today > seriesEnd) todayLine = seriesEnd;

            // Set options
            burnUpChartOptions = new ApexChartOptions<ChartHelper.WeeklyTaskEffort>
            {
                Chart = new Chart
                {
                    Zoom = new Zoom
                    {
                        AllowMouseWheelZoom = false,
                        Enabled = true,
                        Type = AxisType.Xy
                    }
                },
                Stroke = new Stroke
                {
                    Curve = new CurveSelections([Curve.Straight])
                },
                Annotations = new Annotations
                {
                    Xaxis = new List<AnnotationsXAxis>
                    {
                        new AnnotationsXAxis()
                        {
                            X = todayLine.ToUnixTimeMilliseconds(),
                            BorderWidth = 2,
                            StrokeDashArray = 3,
                            BorderColor = "black",
                            Label = new Label
                            {
                                Text = "Current Week",
                                Position = LabelPosition.Right
                            }
                        }
                    }
                },
                Xaxis = new XAxis
                {
                    Title = new AxisTitle { Text = "Week Beginning" }
                },
                Yaxis = new List<YAxis>
                {
                    new YAxis { Title = new AxisTitle { Text = "Work (Hours)" } }
                }
            };

            Debug.WriteLine("** [Project Details] ...Finished Loading Burn-Up!");
        }

        /// <summary>
        /// Updates the schedule chart axis limits as switching between grouped and ungrouped doesn't auto update properly
        /// </summary>
        private void UpdateScheduleChartAxisLimits()
        {
            var allBlocks = confirmedBlocks.Concat(provisionalBlocks).Where(x => !x.IsFake());

            // Set the axis limits
            ganttChartOptions.Yaxis = new List<YAxis>
            {
                new YAxis
                {
                    Min = allBlocks.Count() == 0 ? null : allBlocks.Min(x => x.Task.StartDate).ToUnixTimeMilliseconds(),
                    Max = allBlocks.Count() == 0 ? null : allBlocks.Max(x => x.Task.EndDate).ToUnixTimeMilliseconds()
                }
            };
            scheduleChart?.UpdateOptionsAsync(false, false, false);
        }

        /// <summary>
        /// Callback for when the values of the dropdown are changed
        /// </summary>
        /// <param name="values"></param>
        private async Task ResourceSelectionChangedAsync(object values)
        {
            var personIds = values as IEnumerable<int>;
            selectedResources = new List<Person>();
            if (personIds != null)
            {
                foreach (var id in personIds)
                {
                    // Find the person by ID
                    var person = resources.First(x => x.PersonId == id);
                    selectedResources.Add(person);
                }
            }

            // Reload the chart
            loadingBurnUpChart = true;
            await Task.Yield();
            LoadBurnUpChart();
            loadingBurnUpChart = false;
            StateHasChanged();
        }

        /// <summary>
        /// Handler for switching the group linked tasks option
        /// </summary>
        /// <param name="value"></param>
        private async Task GroupTasksChanged(bool value)
        {
            groupLinkedTasks = value;
            await SessionStorage.SetItemAsync($"{GetStorageTag()}-group-linked", value);

            // Now update the chart axis limits as switching between grouped and ungrouped doesn't auto update properly
            UpdateScheduleChartAxisLimits();

            // Redraw the chart
            await scheduleChart?.RenderAsync();
        }

        /// <summary>
        /// Toggle the following status by adding or removing the current acitve user to the project's follower list
        /// </summary>
        private void ToggleFollowing()
        {
            var person = ActiveUser?.Person;
            if (person == null) return;
            try
            {
                if (project.Followers.Contains(person))
                {
                    project.Followers.Remove(person);
                    ProjectService.Update(Context, project);
                    isCurrentUserFollowing = false;
                    LogInformation($"Stopped following project {project.GetSensibleObjectName()}");
                }
                else
                {
                    project.Followers.Add(person);
                    ProjectService.Update(Context, project);
                    isCurrentUserFollowing = true;
                    LogInformation($"Now following project {project.GetSensibleObjectName()}");
                }
            }
            catch (DbUpdateException ex)
            {
                LogError($"Could not save following status for project {project.GetSensibleObjectName()}", ex);
                ShowNotification(new CapXNotificationMessage
                {
                    Severity = NotificationSeverity.Error,
                    Summary = "Unable to Save Following Status",
                    Detail = "The following status may have changed in another tab. Please reload the page before trying again."
                });
                return;
            }
            StateHasChanged();
        }

        /// <summary>
        /// Method fired when the HTML editor input changes.
        /// Really used to trigger the JS events / mention panel since data is stored to the model using data binding.
        /// </summary>
        /// <param name="html"></param>
        /// <returns></returns>
        private async Task OnEditorInput(string html)
        {
            // If the last input was ignored, then re-enable the next one and exit
            if (suppressNextInput)
            {
                suppressNextInput = false;
                return;
            }

            // Ask JS for the current token and caret position
            var info = await JS.InvokeAsync<TokenInfo>("mentions.getTokenInfo", "#editor-entry", "@,#");

            // Check whether the token info has a trigger condition to show the popup
            if (info?.HasTrigger == true)
            {
                mention.Trigger = info.Trigger;

                // Set the search text to whatever is after the trigger if there is anything
                mention.Query = info.Text ?? string.Empty;

                // Filter your people list (case-insensitive initials, name, etc.)
                mention.FilteredPeople = FilterPeople(mention.Query);

                // Position the panel
                mention.TopPx = $"{info.ClientTop + info.ClientHeight}px";
                mention.LeftPx = $"{info.ClientLeft}px";

                // Show the popup is there are matches and highlight the first in the list
                mention.Visible = mention.FilteredPeople.Count > 0;
                mention.HighlightedId = mention.FilteredPeople.FirstOrDefault()?.PersonId;

                // Tell JS whether to suppress keys on the editor
                await SetMentionActiveAsync(mention.Visible);

            }
            else
            {
                // Hide the panel if no trigger present
                await HideMentionPanelAsync();
            }

            StateHasChanged();
        }

        /// <summary>
        /// Fired when a key is pressed while the HTML editor has focus
        /// </summary>
        /// <param name="e"></param>
        /// <returns></returns>
        private async Task OnEditorKeyDown(KeyboardEventArgs e)
        {
            // If the popup is not visible, check for trigger key
            if (!mention.Visible)
            {
                // Start mention on '@' (or '#' -- maybe in the future)
                if (e.Key is "@")
                {
                    // Save caret so we can restore/replace safely if focus ever moves
                    await htmlEditor!.SaveSelectionAsync();

                    // Prime the popup at caret even before any query chars
                    var info = await JS.InvokeAsync<TokenInfo>("mentions.getTokenInfo", "#editor-entry", "@");
                    mention.Trigger = e.Key[0];
                    mention.Query = string.Empty;
                    mention.FilteredPeople = FilterPeople(""); // show top N
                    mention.TopPx = $"{info.ClientTop + info.ClientHeight}px";
                    mention.LeftPx = $"{info.ClientLeft}px";
                    mention.Visible = mention.FilteredPeople.Count > 0;
                    mention.HighlightedId = mention.FilteredPeople.FirstOrDefault()?.PersonId;

                    StateHasChanged();
                }
                return;
            }

            // When popup is visible, handle navigation/selection
            switch (e.Key)
            {
                case "ArrowDown":
                    MoveHighlight(1); break;
                case "ArrowUp":
                    MoveHighlight(-1); break;
                case "Enter":
                case "Tab":
                    if (TryGetHighlighted(out var person))
                    {
                        await SelectMention(person);
                        return;
                    }
                    break;
                case "Escape":
                    await HideMentionPanelAsync();
                    StateHasChanged();
                    break;
            }
        }

        /// <summary>
        /// Fired when a person is selected from the mention popup
        /// </summary>
        /// <param name="p"></param>
        /// <returns></returns>
        private async Task SelectMention(Person p)
        {
            // Replace from trigger to caret, then insert semantic markup via Radzen API
            await JS.InvokeVoidAsync("mentions.selectFromTriggerToCaret", "#editor-entry", mention.Trigger?.ToString() ?? "@");

            // Compose the HTML to be inserted
            var initials = p.ShortName ?? string.Empty;
            var markup = $"<span class=\"mention\" data-id=\"{p.PersonId}\">@{initials}</span>&nbsp;";

            // Prevent the follow-up Input from re-triggering
            suppressNextInput = true;

            // Insert the HTML directly into the editor which will update the backing field properly
            await htmlEditor!.ExecuteCommandAsync(HtmlEditorCommands.InsertHtml, markup);

            // Hide the popup
            await HideMentionPanelAsync();
            StateHasChanged();
        }

        /// <summary>
        /// Hide and reset the mention popup panel
        /// </summary>
        /// <returns></returns>
        private async Task HideMentionPanelAsync()
        {
            mention.Visible = false;
            mention.Trigger = null;
            mention.Query = string.Empty;
            mention.HighlightedId = null;
            mention.FilteredPeople.Clear();
            await SetMentionActiveAsync(false);
        }

        /// <summary>
        /// FIlter the list of people to show in the mention panel
        /// </summary>
        /// <param name="q"></param>
        /// <returns></returns>
        private List<Person> FilterPeople(string q)
        {
            q ??= string.Empty;
            var query = q.Trim();

            // Filter based on the query being in the name or short name
            return mentionables
                .Where(p => string.IsNullOrEmpty(query)
                         || p.ShortName.Contains(query, StringComparison.OrdinalIgnoreCase)
                         || p.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
                .Take(20)
                .ToList();
        }

        /// <summary>
        /// Move the highlighting up or down the list
        /// </summary>
        /// <param name="delta"></param>
        private void MoveHighlight(int delta)
        {
            if (mention.FilteredPeople.Count == 0) return;
            var idx = mention.FilteredPeople.FindIndex(p => p.PersonId == mention.HighlightedId);
            if (idx < 0) idx = 0;

            // Wrap round
            idx = (idx + delta + mention.FilteredPeople.Count) % mention.FilteredPeople.Count;

            // Update the highlighted person ID
            mention.HighlightedId = mention.FilteredPeople[idx].PersonId;
        }

        /// <summary>
        /// Try get the person who corresponds to the highlighted ID
        /// </summary>
        /// <param name="p"></param>
        /// <returns></returns>
        private bool TryGetHighlighted(out Person p)
        {
            p = mention.FilteredPeople.FirstOrDefault(x => x.PersonId == mention.HighlightedId) ?? mention.FilteredPeople.FirstOrDefault();
            return p is not null;
        }

        /// <summary>
        /// Change the active flag within the JS so it stays in sync with the state in C#
        /// </summary>
        /// <param name="isActive"></param>
        /// <returns></returns>
        private async Task SetMentionActiveAsync(bool isActive)
            => await JS.InvokeVoidAsync("mentions.setActive", isActive);


        /// <summary>
        /// Invoked when the notes filter switch is toggled
        /// </summary>
        private async Task FilterSwitchToggled()
        {
            LoadNotesFromDB();

            if (!showOnlyDueItems && !sortByDueDate && FilterDueNotes)
            {
                FilterDueNotes = false;
                lastDue = false;
                await JS.InvokeVoidAsync("removeQueryParameter", "filterDueNotes");
            }

            await FilterHighlightScrollNotesAsync();
        }

        /// <summary>
        /// Populates the notes to be show in the list
        /// </summary>
        private void LoadNotesFromDB()
        {
            Debug.WriteLine("** [Project Details] Populating notes...");
            allNotes = NoteService.GetAll(Context).Where(x => x.Project.ProjectId == ProjectId).ToList();
            if (showOnlyFinanceNotes) allNotes = allNotes.Where(x => x.IsFinanceInfo).ToList();
            if (showOnlyDueItems) allNotes = allNotes.Where(x => x.IsDue() || x.IsOverDue()).ToList();

            if (sortByDueDate)
            {
                allNotes = allNotes
                    .OrderBy(x => x.DueDate ?? DateTime.MaxValue)
                    .ThenByDescending(x => x.CreatedDate)
                    .ThenByDescending(x => x.NoteId)
                    .ToList();
            }
            else
            {
                allNotes = allNotes
                    .OrderByDescending(x => x.CreatedDate)
                    .ThenByDescending(x => x.NoteId)
                    .ToList();
            }

            filteredNotes = allNotes;
        }

        /// <summary>
        /// Clears the search terms and resets the filter
        /// </summary>
        private async Task ClearSearch()
        {
            noteSearchTerms = string.Empty;

            // Reset the filtered note if it was set
            if (FilteredNote != null)
            {
                FilteredNote = null;
                lastNote = null;
                await JS.InvokeVoidAsync("removeQueryParameter", "filteredNote");
            }

            await FilterHighlightScrollNotesAsync();
        }

        /// <summary>
        /// Shows or hides the HTML editor div with scrolling to the editor via JS
        /// </summary>
        /// <param name="show"></param>
        private async void ShowOrHideEditor(bool show)
        {
            // Set visibility
            editorVisible = show;

            if (editorVisible)
            {
                // Scroll to the new editor window after a delay to allow the page to render
                await Task.Delay(300);
                await JS.InvokeVoidAsync("scrollToElement", "note-editor");

            }
            StateHasChanged();

            // Needs to be called after state has changed
            if (editorVisible)
            {
                await htmlEditor.FocusAsync();
            }
        }

        /// <summary>
        /// Navigate to the edit project page
        /// </summary>
        /// <param name="project"></param>
        private void EditProject(Project project)
        {
            Navigation.NavigateTo($"projects/addproject/{project.ProjectId}");
        }

        /// <summary>
        /// Navigate to the finance page for that project
        /// </summary>
        /// <param name="project"></param>
        private void EditFinance(Project project)
        {
            Navigation.NavigateTo($"managefinancialitems?rtp={project?.RTP}");
        }

        /// <summary>
        /// Handles the add note button click
        /// </summary>
        private void AddClicked()
        {
            noteModel = new Note
            {
                IsFinanceInfo = ActiveUserRoleType == RoleType.Finance
            };
            isEditExistingNote = false;
            ShowOrHideEditor(true);
        }

        /// <summary>
        /// Handles the note edit discard button
        /// </summary>
        private void DiscardClicked()
        {
            LogInformation($"Discarding changes to note {noteModel?.NoteId} on {project.GetSensibleObjectName()}");
            if (isEditExistingNote)
            {
                NoteService.RestoreModel(Context, ref noteModel);
            }
            isEditExistingNote = false;
            LoadNotesFromDB();
            InvokeAsync(async () => await FilterHighlightScrollNotesAsync());
            ShowOrHideEditor(false);
        }

        /// <summary>
        /// Saves a new note to the database and hides the editor
        /// </summary>
        private void SaveNote()
        {
            Debug.WriteLine("** SAVING NOTE!!! ");

            if (project == null || project.ProjectId < 0)
            {
                ShowOrHideEditor(false);
                LogError("Attempt to add a note when no project model present!");
                return;
            }

            // Populate model and add to DB
            noteModel.Project = project;
            noteModel.Author = ActiveUser;
            noteModel.CreatedDate = DateTime.Now;
            ResolveMentionsInCurrentNoteModel();
            NoteService.Add(Context, noteModel);
            LogInformation($"Added note for {project.GetSensibleObjectName()}");
            noteSearchTerms = string.Empty;
            LoadNotesFromDB();
            InvokeAsync(async () => await FilterHighlightScrollNotesAsync());
            ShowOrHideEditor(false);
            _ = EmailService.SendMentionAndOwnerEmailNotificationsAsync(noteModel, mentions);
        }

        /// <summary>
        /// Updates an existing note in the DB and hides the editor
        /// </summary>
        private void UpdateNote()
        {
            // Update model in DB
            noteModel.EditedDate = DateTime.Now;
            noteModel.Editor = ActiveUser;
            ResolveMentionsInCurrentNoteModel();
            NoteService.Update(Context, noteModel, false);
            var listOfNoteChanges = NoteService.GetDiffList<Note>(Context);
            NoteService.Update(Context, noteModel, true);
            LogInformation($"Updated note {noteModel.NoteId} for {project.GetSensibleObjectName()}");
            LoadNotesFromDB();
            InvokeAsync(async () => await FilterHighlightScrollNotesAsync());
            ShowOrHideEditor(false);
            _ = EmailService.SendMentionAndOwnerEmailNotificationsAsync(noteModel, mentions, listOfNoteChanges);
        }

        /// <summary>
        /// Enters note edit mode
        /// </summary>
        /// <param name="noteToEdit"></param>
        private void EditNote(Note noteToEdit)
        {
            // Remove the note from the list so it doesn't confuse the user
            filteredNotes.Remove(noteToEdit);

            // Set state
            ShowOrHideEditor(true);
            LogInformation($"Editing note {noteModel.NoteId} for {project.GetSensibleObjectName()}");
            noteModel = noteToEdit;
            isEditExistingNote = true;
        }

        /// <summary>
        /// Deletes a note
        /// </summary>
        /// <param name="noteToDelete"></param>
        private async void DeleteNote(Note noteToDelete)
        {
            bool confirmed = await DialogService.Confirm($"You are about to delete a note from {ProjectService.GetFullName(project)}!", "Delete Note") ?? false;
            if (confirmed)
            {
                LogInformation($"Deleting note {noteToDelete.NoteId} | {noteToDelete.HtmlContent} | {noteToDelete.GetNoteAuthorText()}");
                NoteService.Delete(Context, noteToDelete);
                LoadNotesFromDB();
                await FilterHighlightScrollNotesAsync();
                StateHasChanged();
            }
        }

        /// <summary>
        /// Generates the absolute URL which filters the notes to the one selected via JS
        /// </summary>
        /// <param name="noteTolink"></param>
        private string GetCopyLinkText(Note noteTolink)
        {
            return $"{Configuration["Authentication:HostUrl"]}/projects/projectdetails/{project.ProjectId}?filteredNote={noteTolink.NoteId}";
        }

        /// <summary>
        /// Marks a due date flag on a note as complete
        /// </summary>
        /// <param name="note"></param>
        private void MarkComplete(Note note)
        {
            LogInformation($"Completing note {note.NoteId} for {project.GetSensibleObjectName()}");
            note.CompletedDate = DateTime.Now;
            NoteService.Update(Context, note);
            StateHasChanged();
        }

        /// <summary>
        /// Attempts to resolve the mentions and links in the note content for the current note model.
        /// </summary>
        private void ResolveMentionsInCurrentNoteModel()
        {
            Debug.WriteLine($"** Content Resolve: {noteModel.HtmlContent}");

            // Match the special span capturing the person ID and the short name in two groups
            var regex = new Regex(@"<span\s+class=""mention""\s+data-id=""(\d+)""\s*>@(\w+)</span>",
                                  RegexOptions.IgnoreCase);
            var matches = regex.Matches(noteModel.HtmlContent);

            // Load managers
            var managers = UserService.GetAll(Context)
                .Where(x => x.RoleType == RoleType.Manager || x.RoleType == RoleType.Superuser)
                .Select(x => x.Person)
                .ToList();

            // Go through the matches and find the people
            foreach (Match m in matches)
            {
                var fullTag = m.Value;
                var personIdAsString = m.Groups[1].Value;
                var shortName = m.Groups[2].Value;

                // Parse the ID as an int skipping those that fail
                if (!int.TryParse(personIdAsString, out int personId)) continue;

                // Lookup person by id
                var person = managers.FirstOrDefault(x => x.PersonId == personId);

                if (person != null)
                {
                    Debug.WriteLine($"** Replacing mention {shortName} (id={personId}) with {person.Name}");

                    var replacement = $"<span class=\"badge badge-primary\">{person.Name}</span>";
                    noteModel.HtmlContent = noteModel.HtmlContent.Replace(fullTag, replacement);
                }
                else
                {
                    // Person lookup failed
                    ShowNotification(new CapXNotificationMessage
                    {
                        Summary = "Mention Failure",
                        Detail = $"The mention @${shortName} (id={personId}) could not be resolved! Please edit your note to correct."
                    });
                }
            }

            // Update the mentions list (for notifications) by extracting the formatted tags
            var resolvedMentions = new List<string>();
            matches = Regex.Matches(noteModel.HtmlContent, @"<span class=""badge badge-primary"">(.*?)<\/span>");
            resolvedMentions.AddRange(matches.Select(x => x.Groups[1].Value.Trim()).Distinct());
            mentions = new List<Person>();
            foreach (var m in resolvedMentions)
            {
                // Extract the name from the match
                var match = managers.FirstOrDefault(x => x.Name.Equals(m, StringComparison.OrdinalIgnoreCase));
                if (match != null)
                {
                    mentions.Add(match);
                }
            }

            // Get list of all new RTP-XXX references in the note content
            var newRtpRefs = new List<string>();
            var pattern = $@"(&gt;|^|\s)#{Regex.Escape(abbrev)}-\w+(\s|$)";
            matches = Regex.Matches(noteModel.HtmlContent, pattern, RegexOptions.IgnoreCase);
            newRtpRefs.AddRange(matches.Select(x => x.Value.Trim()).Distinct());

            // For each reference, attempt to resolve it and replace in the HTMl content
            foreach (var r in newRtpRefs)
            {
                var trimmedMatch = TrimMatch(r, '#');
                var match = ProjectService.GetAllShallow(Context)
                    .FirstOrDefault(x => x.RTP.ToString().Equals(trimmedMatch.Substring(5), StringComparison.OrdinalIgnoreCase));
                if (match != null)
                {
                    var fullName = ProjectService.GetFullName(match);
                    noteModel.HtmlContent = noteModel.HtmlContent.Replace(trimmedMatch, $"&nbsp;<a href=\"{Configuration["Authentication:HostUrl"]}/projects/projectdetails/{match.ProjectId}\" class=\"badge badge-success\">{fullName}</a>&nbsp;");
                }
                else
                {
                    // Warning if the reference cannot be resolved
                    ShowNotification(new CapXNotificationMessage
                    {
                        Summary = $"{abbrev} Reference Failure",
                        Detail = $"The reference {trimmedMatch} could not be resolved! Please edit your note to correct."
                    });
                }
            }
        }

        /// <summary>
        /// Method to trim the matches to remove their preceding characters if necessary
        /// </summary>
        /// <param name="match"></param>
        /// <param name="delimiter"></param>
        /// <returns></returns>
        private string TrimMatch(string match, char delimiter)
        {
            if (match.StartsWith(">") || char.IsWhiteSpace(match[0]))
            {
                int atIndex = match.IndexOf(delimiter);
                if (atIndex != -1)
                {
                    return match.Substring(atIndex);
                }
            }
            return match;
        }

        /// <summary>
        /// Handler for when a task is selected in the schedule chart -- navigates to the edit task page
        /// </summary>
        /// <param name="dataPoint"></param>
        private void TaskSelected(SelectedData<GanttBlock> dataPoint)
        {
            if (!EditAuthorised) return;

            // Only so the navigation when in project view mode
            if (dataPoint.IsSelected)
            {
                var selectedBlock = dataPoint.DataPoint.Items.FirstOrDefault();

                // Absence blocks are for information only, so clicking one does not open the task
                if (selectedBlock == null || selectedBlock.IsAbsence())
                {
                    return;
                }

                var task = selectedBlock.Task;
                Debug.WriteLine($"** Selected {task.Name}. Navigating to task edit page...");
                EditTask(task);
            }
        }

        /// <summary>
        /// Navigates to the edit task page
        /// </summary>
        /// <param name="task"></param>
        void EditTask(SubTask task)
        {
            Navigation.NavigateTo($"projects/addtask/{project.ProjectId}/{task.SubTaskId}");
        }

        /// <summary>
        /// Navigates to the add task page
        /// </summary>
        void AddTask()
        {
            Navigation.NavigateTo($"projects/addtask/{project.ProjectId}/-1");
        }

        /// <summary>
        /// Navigates to the add task page with the copy parameter set
        /// </summary>
        /// <param name="task"></param>
        void CopyTask(SubTask task)
        {
            // Navigate to the add task page passing the task ID to be copied and the query string parameter to indicate it is a copy
            Navigation.NavigateTo($"projects/addtask/{project.ProjectId}/{task.SubTaskId}?copy=true");
        }

        /// <summary>
        /// Navigates to the split task page
        /// </summary>
        /// <param name="task"></param>
        void SplitTask(SubTask task)
        {
            // Navigate to the split task page passing the task ID to be split
            Navigation.NavigateTo($"projects/splittask/{project.ProjectId}/{task.SubTaskId}");
        }

        /// <summary>
        /// Loads the task data grid content. Necessary to ensure that we can filter the resources on the fly.
        /// </summary>
        /// <param name="args"></param>
        private void LoadTaskData(LoadDataArgs args)
        {
            Debug.WriteLine("** Loading the tasks in the grid...");

            var query = project.SubTasks.ToList().AsQueryable();

            if (!string.IsNullOrEmpty(args.Filter))
            {
                // Filter via the Where method
                query = query.Where(args.Filter);
            }

            // Now apply the resources filter
            if (args.Filters != null && args.Filters.Count() > 0)
            {
                var filter = args.Filters.FirstOrDefault(x => x.Property == "Resources");
                var filterValue = filter?.FilterValue as string;
                if (filter != null && filterValue != null)
                {
                    var cleaned = filterValue.Clean();
                    query = query.Where(x => x.AssignedResources.Any(x => x.Person.ShortName.ToLowerInvariant().Contains(cleaned)));
                }
            }

            if (!string.IsNullOrEmpty(args.OrderBy))
            {
                // Sort via the OrderBy method
                query = query.OrderBy(args.OrderBy);
            }
            else
            {
                // By default sort by start date
                query = query.OrderBy(x => x.StartDate);
            }

            // Important!!! Make sure the Count property of RadzenDataGrid is set.
            count = query.Count();

            // Perform paging
            gridTasks = query.Skip(args.Skip ?? 0).Take(args.Top ?? PageCount).ToList();

        }

        /// <summary>
        /// Show dialog popup of the project description
        /// </summary>
        private async Task ViewDescription()
        {
            await DialogService.OpenAsync<ProjectDescriptionPopupComponent>(ProjectService.GetFullName(project), new Dictionary<string, object>() { { "Project", project } });
        }

        /// <summary>
        /// Resets the actuals timestamp after a prompt
        /// </summary>
        private async void ResetActualsTimeStamp()
        {
            // Prompt
            bool confirmed = await DialogService.Confirm($"By clicking this button you are confirming that you have checked the actuals against timesheet data. This will silence any warning about out-of-date actuals for a month. This cannot be undone!",
                "Have you checked the actuals?") ?? false;
            if (confirmed)
            {
                LogInformation($"Silencing actuals warning for {project.GetSensibleObjectName()}");

                // Set timestamp and save to DB
                project.ActualsLastUpdated = DateTime.Now.ToString("R");
                ProjectService.Update(Context, project);
                StateHasChanged();
            }
        }
    }
}
