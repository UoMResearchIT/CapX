// SPDX-FileCopyrightText: 2026 University of Manchester
//
// SPDX-License-Identifier: apache-2.0

using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PPMTool.API.DTOs;
using PPMTool.API.Helpers;
using PPMTool.API.Services;
using PPMTool.Data.Context;
using PPMTool.Data.Enums;
using PPMTool.Services;

namespace PPMTool.API.Endpoints
{
    /// <summary>
    /// Sub-task endpoint methods.
    /// </summary>
    public static class SubTasks
    {
        /// <summary>
        /// Get all sub-tasks for a project.
        /// </summary>
        /// <param name="context"></param>
        /// <param name="logger"></param>
        /// <param name="http"></param>
        /// <param name="projectId">The project ID (primary key).</param>
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(IEnumerable<SubTaskDTO>))]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public static async Task<IResult> GetAllSubTasksAsync(
            PPMToolContext context,
            ILogger logger,
            HttpContext http,
            [FromQuery] int? projectId)
        {
            try
            {
                if (!projectId.HasValue || projectId.Value <= 0)
                {
                    logger.LogWarning(
                        "API: GetAllSubTasks: Invalid projectId {ProjectId}",
                        projectId);

                    return Results.BadRequest("Project ID must be greater than zero.");
                }

                var caller = GeneralHelpers.GetCurrentUser(http);
                var canAccess = GeneralHelpers.IsSuperUserOrManager(caller);
                if (!canAccess)
                {
                    logger.LogWarning(
                        "API: GetAllSubTasks: Caller does not have permission to access sub-task data.");

                    return Results.StatusCode(StatusCodes.Status403Forbidden);
                }

                var subTasks = await context.SubTasks
                    .AsNoTracking()
                    .Include(x => x.OwningProject)
                    .Where(x => x.OwningProject.ProjectId == projectId.Value)
                    .OrderBy(x => x.StartDate)
                    .ThenBy(x => x.Name)
                    .ToListAsync();

                var subTaskDtos = subTasks.Select(x => new SubTaskDTO(
                    SubTaskId: x.SubTaskId,
                    OwningProjectProjectId: x.OwningProject.ProjectId,
                    Name: x.Name,
                    StartDate: DateOnly.FromDateTime(x.StartDate),
                    EndDate: DateOnly.FromDateTime(x.EndDate),
                    TaskDuty: x.TaskDuty.GetDescription(),
                    Demand: x.Demand,
                    OriginalDemand: x.OriginalDemand,
                    UnmetDemand: x.UnmetDemand
                )).ToList();

                logger.LogInformation(
                    "API: GetAllSubTasks: Returned {Count} sub-task records for projectId {ProjectId}.",
                    subTaskDtos.Count,
                    projectId);

                return Results.Json(subTaskDtos);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "API: GetAllSubTasks: error");
                return Results.StatusCode(StatusCodes.Status500InternalServerError);
            }
        }

        /// <summary>
        /// Get one sub-task by sub-task ID.
        /// </summary>
        /// <param name="context"></param>
        /// <param name="logger"></param>
        /// <param name="http"></param>
        /// <param name="subTaskId">The sub-task ID.</param>
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(SubTaskDTO))]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public static async Task<IResult> GetSubTaskByIdAsync(
            PPMToolContext context,
            ILogger logger,
            HttpContext http,
            [FromQuery] int? subTaskId)
        {
            try
            {
                if (!subTaskId.HasValue || subTaskId.Value <= 0)
                {
                    logger.LogWarning(
                        "API: GetSubTaskById: Invalid subTaskId {SubTaskId}",
                        subTaskId);

                    return Results.BadRequest("Sub-task ID must be greater than zero.");
                }

                var caller = GeneralHelpers.GetCurrentUser(http);
                var canAccess = GeneralHelpers.IsSuperUserOrManager(caller);
                if (!canAccess)
                {
                    logger.LogWarning(
                        "API: GetSubTaskById: Caller does not have permission to access sub-task data.");

                    return Results.StatusCode(StatusCodes.Status403Forbidden);
                }

                var subTask = await context.SubTasks
                    .AsNoTracking()
                    .Include(x => x.OwningProject)
                    .FirstOrDefaultAsync(x => x.SubTaskId == subTaskId.Value);

                if (subTask == null)
                {
                    logger.LogWarning(
                        "API: GetSubTaskById: No sub-task found for subTaskId {SubTaskId}",
                        subTaskId);

                    return Results.NotFound();
                }

                var dto = new SubTaskDTO(
                    SubTaskId: subTask.SubTaskId,
                    OwningProjectProjectId: subTask.OwningProject.ProjectId,
                    Name: subTask.Name,
                    StartDate: DateOnly.FromDateTime(subTask.StartDate),
                    EndDate: DateOnly.FromDateTime(subTask.EndDate),
                    TaskDuty: subTask.TaskDuty.GetDescription(),
                    Demand: subTask.Demand,
                    OriginalDemand: subTask.OriginalDemand,
                    UnmetDemand: subTask.UnmetDemand
                );

                logger.LogInformation(
                    "API: GetSubTaskById: Returned sub-task record for subTaskId {SubTaskId}",
                    subTaskId);

                return Results.Json(dto);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "API: GetSubTaskById: error");
                return Results.StatusCode(StatusCodes.Status500InternalServerError);
            }
        }

        /// <summary>
        /// Create a fixed-duration task on an existing Project.
        /// </summary>
        [ProducesResponseType(StatusCodes.Status201Created, Type = typeof(WriteSubTaskResponseDTO))]
        [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(WriteErrorDTO))]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public static IResult CreateSubTask(
            PPMToolContext context,
            TaskWriteService writeService,
            SettingsService settingsService,
            ILogger logger,
            HttpContext http,
            [FromBody] WriteSubTaskDTO request)
        {
            return GeneralHelpers.ExecuteWrite(
                settingsService,
                http,
                logger,
                $"{nameof(SubTasks)}.{nameof(CreateSubTask)}",
                validate: _ => writeService.ValidateTaskCreate(context, request),
                logValidationFailure: errors => logger.LogWarning("API: SubTasks: task create validation failed for CapXProjectId {CapXProjectId}/'{Name}': {Errors}", request.CapXProjectId, request.Name, string.Join("; ", errors)),
                execute: caller =>
                {
                    // CreateTask saves more than once (SubTaskService.Add commits), so a
                    // failure part-way through would otherwise leave a partial write.
                    using var transaction = context.Database.BeginTransaction();
                    var result = writeService.CreateTask(context, request);
                    transaction.Commit();
                    logger.LogInformation("API: SubTasks: created SubTask {SubTaskId} ('{Name}') on CapXProjectId {CapXProjectId} by {User}", result.SubTaskId, request.Name, request.CapXProjectId, caller.Name);
                    return Results.Created($"/api/subtasks/getById?subTaskId={result.SubTaskId}", result);
                },
                logException: ex => logger.LogError(ex, "API: SubTasks: error creating task for CapXProjectId {CapXProjectId}/'{Name}'", request.CapXProjectId, request.Name));
        }

        /// <summary>
        /// Update a task's name, duty, dates or demand, identified by SubTaskId.
        /// </summary>
        [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(UpdateSubTaskResponseDTO))]
        [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(WriteErrorDTO))]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(StatusCodes.Status403Forbidden)]
        [ProducesResponseType(StatusCodes.Status500InternalServerError)]
        public static IResult UpdateSubTask(
            PPMToolContext context,
            TaskWriteService writeService,
            SettingsService settingsService,
            ILogger logger,
            HttpContext http,
            [FromBody] UpdateSubTaskRequestDTO request)
        {
            return GeneralHelpers.ExecuteWrite(
                settingsService,
                http,
                logger,
                $"{nameof(SubTasks)}.{nameof(UpdateSubTask)}",
                validate: _ => writeService.ValidateTaskUpdate(context, request),
                logValidationFailure: errors => logger.LogWarning("API: SubTasks: task update validation failed for SubTaskId {SubTaskId}: {Errors}", request.SubTaskId, string.Join("; ", errors)),
                execute: caller =>
                {
                    // SubTaskService.Update commits before the cost recalculation saves again.
                    using var transaction = context.Database.BeginTransaction();
                    var result = writeService.UpdateTask(context, request);
                    transaction.Commit();
                    logger.LogInformation("API: SubTasks: updated SubTask {SubTaskId} by {User}", result.SubTaskId, caller.Name);
                    return Results.Ok(result);
                },
                logException: ex => logger.LogError(ex, "API: SubTasks: error updating SubTask {SubTaskId}", request.SubTaskId));
        }
    }
}
