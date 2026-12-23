// SPDX-FileCopyrightText: 2026 University of Manchester
//
// SPDX-License-Identifier: apache-2.0

using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PPMTool.API.DTOs;
using PPMTool.API.Helpers;
using PPMTool.API.Services;
using PPMTool.Data.Context;
using PPMTool.Services;

namespace PPMTool.API.Endpoints;

/// <summary>
/// People endpoint methods.
/// </summary>
public static class People
{
    /// <summary>
    /// Get all people.
    /// </summary>
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(IEnumerable<PersonDTO>))]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public static async Task<IResult> GetAllPeopleAsync(
        PPMToolContext context,
        ILogger logger,
        HttpContext http)
    {
        try
        {
            var caller = GeneralHelpers.GetCurrentUser(http);
            var canAccess = GeneralHelpers.IsSuperUserOrManager(caller);
            if (!canAccess)
            {
                logger.LogWarning("API: GetAllPeople: Caller does not have permission to access people data.");
                return Results.StatusCode(StatusCodes.Status403Forbidden);
            }

            var people = await context.People
                .AsNoTracking()
                .Include(x => x.LineManager)
                .OrderBy(x => x.Name)
                .ToListAsync();

            // Person has no navigation to User, so look usernames up from Users.
            var usernamesByPersonId = (await context.Users
                .Where(u => u.Person != null)
                .OrderBy(u => u.UserId)
                .Select(u => new { u.Person!.PersonId, u.CASUserName })
                .ToListAsync())
                .GroupBy(x => x.PersonId)
                .ToDictionary(g => g.Key, g => (IReadOnlyList<string>)g.Select(x => x.CASUserName).ToList());

            var personDtos = people.Select(x => new PersonDTO(
                PersonId: x.PersonId,
                EmployeeId: x.StaffId,
                Name: x.Name,
                ShortName: x.ShortName,
                PostFTE: x.FTE,
                StartDate: DateOnly.FromDateTime(x.StartDate),
                EndDate: x.EndDate.HasValue
                    ? DateOnly.FromDateTime(x.EndDate.Value)
                    : null,
                LineManagerId: x.LineManager?.PersonId,
                LineManagerName: x.LineManager?.Name,
                Usernames: usernamesByPersonId.GetValueOrDefault(x.PersonId) ?? []
            )).ToList();

            logger.LogInformation("API: GetAllPeople: Returned {Count} people records.", personDtos.Count);
            return Results.Json(personDtos);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "API: GetAllPeople: error");
            return Results.StatusCode(StatusCodes.Status500InternalServerError);
        }
    }

    /// <summary>
    /// Get one person by person ID.
    /// </summary>
    /// <param name="context"></param>
    /// <param name="logger"></param>
    /// <param name="http"></param>
    /// <param name="personId">The person ID.</param>
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(PersonDTO))]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public static async Task<IResult> GetPersonByIdAsync(
        PPMToolContext context,
        ILogger logger,
        HttpContext http,
        [FromQuery] int? personId)
    {
        try
        {
            if (!personId.HasValue || personId.Value <= 0)
            {
                logger.LogWarning("API: GetPersonById: Invalid personId {PersonId}", personId);
                return Results.BadRequest("Person ID must be greater than zero.");
            }

            var canAccess = GeneralHelpers.IsSuperUserOrManagerOrSelf(http, personId.Value);
            if (!canAccess)
            {
                logger.LogWarning("API: GetPersonById: Caller does not have permission to access this person's data.");
                return Results.StatusCode(StatusCodes.Status403Forbidden);
            }

            var person = await context.People
                .AsNoTracking()
                .Include(x => x.LineManager)
                .FirstOrDefaultAsync(x => x.PersonId == personId);

            if (person == null)
            {
                logger.LogWarning("API: GetPersonById: No person found for personId {PersonId}", personId);
                return Results.NotFound();
            }

            var usernames = await context.Users
                .Where(u => u.Person != null && u.Person.PersonId == person.PersonId)
                .OrderBy(u => u.UserId)
                .Select(u => u.CASUserName)
                .ToListAsync();

            var dto = new PersonDTO(
                PersonId: person.PersonId,
                EmployeeId: person.StaffId,
                Name: person.Name,
                ShortName: person.ShortName,
                PostFTE: person.FTE,
                StartDate: DateOnly.FromDateTime(person.StartDate),
                EndDate: person.EndDate.HasValue
                    ? DateOnly.FromDateTime(person.EndDate.Value)
                    : null,
                LineManagerId: person.LineManager?.PersonId,
                LineManagerName: person.LineManager?.Name,
                Usernames: usernames
            );

            logger.LogInformation("API: GetPersonById: Returned person record for personId {PersonId}", personId);
            return Results.Json(dto);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "API: GetPersonById: error");
            return Results.StatusCode(StatusCodes.Status500InternalServerError);
        }
    }

    /// <summary>
    /// Create a Person with no User. Superuser only.
    /// </summary>
    [ProducesResponseType(StatusCodes.Status201Created, Type = typeof(WritePersonResponseDTO))]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(WriteErrorDTO))]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public static IResult CreatePerson(
        PPMToolContext context,
        PersonWriteService writeService,
        SettingsService settingsService,
        ILogger logger,
        HttpContext http,
        [FromBody] WritePersonDTO request)
    {
        return GeneralHelpers.ExecuteWrite(
            settingsService,
            http,
            logger,
            $"{nameof(People)}.{nameof(CreatePerson)}",
            validate: _ => writeService.ValidatePerson(context, request),
            logValidationFailure: errors => logger.LogWarning("API: People: person validation failed for '{Name}': {Errors}", request.Name, string.Join("; ", errors)),
            execute: caller =>
            {
                var result = writeService.CreatePerson(context, request);
                logger.LogInformation(
                    "API: People: created Person {PersonId} '{Name}' ({ShortName}) by {User}",
                    result.PersonId, request.Name, result.ShortName, caller.Name);
                return Results.Created($"/api/people/getById?personId={result.PersonId}", result);
            },
            logException: ex => logger.LogError(ex, "API: People: error creating person '{Name}'", request.Name));
    }

    /// <summary>
    /// Update a Person's Name, StartDate, EndDate, FTE or line manager,
    /// identified by PersonId. Superuser only.
    /// </summary>
    [ProducesResponseType(StatusCodes.Status200OK, Type = typeof(WritePersonResponseDTO))]
    [ProducesResponseType(StatusCodes.Status400BadRequest, Type = typeof(WriteErrorDTO))]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public static IResult UpdatePerson(
        PPMToolContext context,
        PersonWriteService writeService,
        SettingsService settingsService,
        ILogger logger,
        HttpContext http,
        [FromBody] UpdatePersonRequestDTO request)
    {
        return GeneralHelpers.ExecuteWrite(
            settingsService,
            http,
            logger,
            $"{nameof(People)}.{nameof(UpdatePerson)}",
            validate: _ => writeService.ValidatePersonUpdate(context, request),
            logValidationFailure: errors => logger.LogWarning("API: People: person update validation failed for PersonId {PersonId}: {Errors}", request.PersonId, string.Join("; ", errors)),
            execute: caller =>
            {
                // PersonService.Update and the display-name update on linked Users commit separately.
                using var transaction = context.Database.BeginTransaction();
                var result = writeService.UpdatePerson(context, request);
                transaction.Commit();
                logger.LogInformation(
                    "API: People: updated Person {PersonId} ('{ShortName}') by {User}",
                    result.PersonId, result.ShortName, caller.Name);
                return Results.Ok(result);
            },
            logException: ex => logger.LogError(ex, "API: People: error updating person {PersonId}", request.PersonId));
    }
}
