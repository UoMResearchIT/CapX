// SPDX-FileCopyrightText: 2026 - 2027 University of Manchester
//
// SPDX-License-Identifier: apache-2.0

using Microsoft.AspNetCore.Components;
using Microsoft.EntityFrameworkCore;
using PPMTool.Data;
using PPMTool.Data.Context;
using PPMTool.Data.Entities;
using PPMTool.Data.Enums;

namespace PPMTool.Services
{
    public class InnateCodeService : BaseEntityService<InnateCode>
    {
        public InnateCodeService(ILogger<InnateCodeService> logger) : base(logger)
        {
        }

        /// <inheritdoc />
        public override int Add(PPMToolContext context, InnateCode entity, bool commitChanges = true)
        {
            if (DuplicateDetected(context, entity))
            {
                // Duplicate found!
                return -1;
            }

            context.InnateCodes.Add(entity);
            if (commitChanges) CommitChanges(context);
            return entity.InnateCodeId;
        }

        /// <summary>
        /// Duplicate detected if the name or the code are the same as another 
        /// or if any of the tasks within the code have the same name as another task on the code
        /// </summary>
        /// <param name="context"></param>
        /// <param name="entity"></param>
        /// <returns></returns>
        public override bool DuplicateDetected(PPMToolContext context, InnateCode entity)
        {
            var all = GetAll(context);
            var duplicatesNameOfAnother = all
                .Any(x =>
                (x.ActivityName.Trim().ToLower() == entity.ActivityName.Trim().ToLower() ||
                x.ActivityCode.Trim().ToLower() == entity.ActivityCode.Trim().ToLower()) &&
                x.InnateCodeId != entity.InnateCodeId);
            var duplicatesTasks = entity.Tasks.DistinctBy(x => x.TaskName.Trim().ToLower()).Count() != entity.Tasks.Count;
            return duplicatesNameOfAnother || duplicatesTasks;
        }

        /// <inheritdoc />
        public override void Delete(PPMToolContext context, InnateCode entity, bool commitChanges = true)
        {
            // Remove tasks so they are not orphaned
            var tasks = context.InnateCodeTasks.Where(x => x.InnateCode.InnateCodeId == entity.InnateCodeId);
            context.InnateCodeTasks.RemoveRange(tasks);
            context.InnateCodes.Remove(entity);
            if (commitChanges) CommitChanges(context);
        }

        /// <inheritdoc />
        public override IEnumerable<InnateCode> GetAll(PPMToolContext context)
        {
            return context.InnateCodes
                .OrderBy(x => x.ActivityCode)
                .Include(x => x.Tasks);
        }

        /// <inheritdoc />
        public override int Update(PPMToolContext context, InnateCode entity, bool commitChanges = true)
        {
            if (DuplicateDetected(context, entity))
            {
                // Duplicate found!
                return -1;
            }
            context.InnateCodes.Update(entity);
            if (commitChanges) CommitChanges(context);
            return entity.InnateCodeId;
        }

        internal InnateCode GetById(PPMToolContext context, int innateCodeId)
        {
            return GetAll(context).FirstOrDefault(x => x.InnateCodeId == innateCodeId);
        }

        /// <summary>
        /// Looks up a activity and task combination by name and determines the duty it is categorised by.
        /// </summary>
        /// <param name="context"></param>
        /// <param name="activity"></param>
        /// <param name="task"></param>
        /// <returns>Duty as int or -1 if not match found</returns>
        internal int FindDutyForTask(PPMToolContext context, string activity, string task)
        {
            var activityToMatch = activity.Clean();
            var taskToMatch = task.Clean();
            var splitActivityParams = activityToMatch.Split(" - ", 2);
            if (splitActivityParams.Length < 2) return -1;
            var matchAct = context.InnateCodes.FirstOrDefault(x => x.ActivityCode.Trim().ToLower() == splitActivityParams[0].Trim().ToLower() && x.ActivityName.Trim().ToLower() == splitActivityParams[1].Trim().ToLower());
            if (matchAct != null)
            {
                var matchTask = context.InnateCodeTasks.FirstOrDefault(x => x.InnateCode == matchAct && x.TaskName.Trim().ToLower() == task.Trim().ToLower());
                if (matchTask != null)
                {
                    return (int)matchTask.Duty;
                }
            }
            return -1;
        }

        /// <summary>
        /// Get the active timesheet codes
        /// </summary>
        /// <param name="context"></param>
        /// <returns></returns>
        internal IEnumerable<InnateCode> GetActive(PPMToolContext context)
        {
            return context.InnateCodes
                .Where(x => x.IsActive)
                .Include(x => x.Tasks)
                .OrderBy(x => x.ActivityCode);
        }

        /// <summary>
        /// Return all tasks including their parent Innate Code entity 
        /// </summary>
        /// <param name="context"></param>
        /// <returns></returns>
        internal IEnumerable<InnateCodeTask> GetAllTasks(PPMToolContext context)
        {
            return context.InnateCodeTasks
                .Include(x => x.InnateCode);
        }

        /// <summary>
        /// Gets details of active timesheet codes which could be marked as inactive
        /// because they are associated with one or more projects, none of which
        /// still require the code for timesheet bookings.
        /// </summary>
        /// <param name="context">The database context.</param>
        /// <returns>Details of the timesheet codes which could be marked as inactive.</returns>
        public async Task<IEnumerable<CodeToDeactivate>> GetCodesToDeactivateAsync(PPMToolContext context)
        {
            // Set the cutoff date for finished projects.
            // Codes associated with finished projects are retained for 28 days to allow for final timesheet submissions.
            var cutoffDate = DateTime.Today.AddDays(-28);

            // Get active codes which are associated with at least one project and
            // which are not associated with any projects that still require the code.
            // Finished projects retain their codes for 28 days to allow people to
            // submit final timesheets against recently finished projects.
            // Codes which are not associated with a project are deliberately ignored,
            // as there is no reliable way to determine whether they are project codes.
            var codes = await context.InnateCodes
                .Where(ic => ic.IsActive &&

                    // Code is associated with at least one project
                    context.Projects.Any(p =>
                        p.InnateActivity.InnateCodeId == ic.InnateCodeId) &&

                    // Exclude those where code matches an active project or is inside cutoff period
                    !context.Projects.Any(p =>
                        p.InnateActivity.InnateCodeId == ic.InnateCodeId &&
                        ((int)p.ProjectStatus < (int)ProjectStatus.Finished ||
                         (p.ProjectStatus == ProjectStatus.Finished &&
                          p.EndDate > cutoffDate))
                    )
                )
                .ToListAsync();

            // Map the codes to CodeToDeactivate objects
            IList<CodeToDeactivate> codesToDeactivate = new List<CodeToDeactivate>();
            foreach (var code in codes)
            {
                var projects = await context.Projects
                    .Include(p => p.ProjectManager)
                    .Include(p => p.InnateActivity)
                    .Where(p => p.InnateActivity.InnateCodeId == code.InnateCodeId)
                    .ToListAsync();
                var pmNames = projects.Select(x => x.ProjectManager == null ? "Not Set" : x.ProjectManager.Name);
                var obj = new CodeToDeactivate(code, pmNames, projects.Select(x => x.RTP));
                codesToDeactivate.Add(obj);
            }

            return codesToDeactivate;
        }

        /// <summary>
        /// Get the innate code with the given activity code, ignoring case and surrounding
        /// whitespace, with its tasks.
        /// </summary>
        /// <param name="context"></param>
        /// <param name="activityCode"></param>
        /// <returns>The code, or null if there is none.</returns>
        public InnateCode GetByActivityCode(PPMToolContext context, string activityCode)
        {
            if (string.IsNullOrWhiteSpace(activityCode)) return null;
            var normalised = activityCode.Trim().ToLower();
            return context.InnateCodes
                .Include(x => x.Tasks)
                .FirstOrDefault(x => x.ActivityCode.Trim().ToLower() == normalised);
        }

        /// <summary>
        /// Object to represent information about a code to be deactivated
        /// </summary>
        public class CodeToDeactivate
        {
            public int InnateCodeId { get; }
            public string ActivityCode { get; }
            public string ActivityName { get; }
            public IEnumerable<string> ProjectManagerNames { get; }
            public IEnumerable<int> ProjectRTP { get; }

            public CodeToDeactivate(InnateCode code, IEnumerable<string> projectManagerNames, IEnumerable<int> projectRTP)
            {
                InnateCodeId = code.InnateCodeId;
                ActivityCode = code.ActivityCode;
                ActivityName = code.ActivityName;
                ProjectManagerNames = projectManagerNames;
                ProjectRTP = projectRTP;
            }

            /// <summary>
            /// Method to return the strings as links to the projects
            /// </summary>
            /// <param name="configuration"></param>
            /// <param name="abbrev"></param>
            /// <returns></returns>
            public MarkupString GetRTPAsMarkup(IConfiguration configuration, string abbrev)
            {
                if (ProjectRTP != null && ProjectRTP.Count() > 0)
                {
                    var temp = new List<string>();
                    foreach (var rtp in ProjectRTP)
                    {
                        temp.Add($"<a href=\"{configuration["Authentication:HostUrl"]}/projects/projectdetails?rtp={rtp}\">{abbrev}-{rtp}</a>");
                    }
                    return (MarkupString)string.Join("<br />", temp);
                }
                return (MarkupString)"<span>None</span>";
            }

            /// <summary>
            /// Method to format the project manager names
            /// </summary>
            /// <returns></returns>
            public MarkupString GetProjectManagerNamesAsMarkup()
            {
                if (ProjectManagerNames != null && ProjectManagerNames.Count() > 0)
                {
                    var temp = new List<string>();
                    foreach (var name in ProjectManagerNames)
                    {
                        temp.Add($"<span>{name ?? "Not Set"}</span>");
                    }
                    return (MarkupString)string.Join("<br />", temp);
                }
                return (MarkupString)"<span>None</span>";
            }
        }
    }
}
