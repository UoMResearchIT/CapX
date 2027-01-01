// SPDX-FileCopyrightText: 2026 - 2027 University of Manchester
//
// SPDX-License-Identifier: apache-2.0

#nullable enable

using PPMTool.API.DTOs;
using PPMTool.API.Helpers;
using PPMTool.Data.Context;
using PPMTool.Data.Entities;
using PPMTool.Services;

namespace PPMTool.API.Services
{
    /// <summary>
    /// Service for API write operations that validate and mutate Person entities.
    /// </summary>
    public class PersonWriteService
    {
        private readonly PersonService personService;
        private readonly UserService userService;

        /// <summary>
        /// Initializes a new instance of the <see cref="PersonWriteService"/> class.
        /// </summary>
        /// <param name="personService">Service used to validate and persist people.</param>
        /// <param name="userService">Service used to keep linked user display names in sync.</param>
        public PersonWriteService(
            PersonService personService,
            UserService userService)
        {
            this.personService = personService;
            this.userService = userService;
        }

        /// <summary>
        /// Validate a POST /api/people/add request without writing anything.
        /// </summary>
        /// <param name="context">Database context.</param>
        /// <param name="request">Incoming person creation request.</param>
        /// <returns>Validation errors, or an empty list when valid.</returns>
        public List<string> ValidatePerson(PPMToolContext context, WritePersonDTO request)
        {
            var errors = new List<string>();

            if (string.IsNullOrWhiteSpace(request.Name))
                errors.Add("Name is required");

            if (request.FTE < 0.0 || request.FTE > 1.0)
                errors.Add($"FTE {request.FTE} is out of range (must be 0.0-1.0)");

            if (request.EndDate.HasValue && request.EndDate.Value < request.StartDate)
                errors.Add("EndDate cannot be before StartDate");

            if (!string.IsNullOrWhiteSpace(request.Name))
            {
                var probe = new Person { Name = request.Name.Trim() };
                if (personService.DuplicateDetected(context, probe))
                    errors.Add($"A Person named '{request.Name}' already exists");
                else if (personService.DuplicateInitialsDetected(context, probe))
                    errors.Add($"A Person with initials '{probe.ShortName}' already exists");
            }

            return errors;
        }

        /// <summary>
        /// Create the Person. Caller is responsible for validating first.
        /// </summary>
        /// <param name="context">Database context.</param>
        /// <param name="request">Incoming person creation request.</param>
        /// <returns>Identifier payload for the created person.</returns>
        public WritePersonResponseDTO CreatePerson(PPMToolContext context, WritePersonDTO request)
        {
            var person = new Person
            {
                Name = request.Name.Trim(),
                StartDate = GeneralHelpers.AsUnspecifiedKind(request.StartDate),
                EndDate = request.EndDate.HasValue ? GeneralHelpers.AsUnspecifiedKind(request.EndDate.Value) : null,
                FTE = request.FTE,
            };
            personService.Add(context, person);

            return new WritePersonResponseDTO(person.PersonId, person.ShortName);
        }

        /// <summary>
        /// Validate a PUT /api/people/update request without writing anything.
        /// </summary>
        /// <param name="context">Database context.</param>
        /// <param name="request">Incoming person update request.</param>
        /// <returns>Validation errors, or an empty list when valid.</returns>
        public List<string> ValidatePersonUpdate(PPMToolContext context, UpdatePersonRequestDTO request)
        {
            var errors = new List<string>();

            var person = personService.GetById(context, request.PersonId);
            if (person == null)
            {
                errors.Add($"PersonId {request.PersonId} does not exist");
                return errors;
            }

            if (request.Name != null && string.IsNullOrWhiteSpace(request.Name))
                errors.Add("Name cannot be blank");

            if (request.FTE.HasValue && (request.FTE.Value < 0.0 || request.FTE.Value > 1.0))
                errors.Add($"FTE {request.FTE} is out of range (must be 0.0-1.0)");

            var resolvedStart = request.StartDate ?? person.StartDate;
            var resolvedEnd = request.EndDate ?? person.EndDate;
            if (resolvedEnd.HasValue && resolvedEnd.Value < resolvedStart)
                errors.Add("EndDate cannot be before StartDate");

            if (request.StartDate.HasValue)
            {
                var newStart = GeneralHelpers.AsUnspecifiedKind(request.StartDate.Value);
                var earlierTasks = context.Resources
                    .Where(r => r.Person.PersonId == person.PersonId && r.SubTask.StartDate < newStart)
                    .Select(r => new { r.SubTask.SubTaskId, r.SubTask.Name, r.SubTask.StartDate, r.SubTask.OwningProject.RTP })
                    .ToList();
                foreach (var t in earlierTasks)
                    errors.Add($"StartDate {newStart:yyyy-MM-dd} is after the start date {t.StartDate:yyyy-MM-dd} of task '{t.Name}' (SubTaskId {t.SubTaskId}, RTP {t.RTP}), which this person is assigned to");
            }

            if (!string.IsNullOrWhiteSpace(request.Name))
            {
                var probe = new Person { PersonId = person.PersonId, Name = request.Name.Trim() };
                if (personService.DuplicateDetected(context, probe))
                    errors.Add($"A different Person named '{request.Name}' already exists");
                else if (personService.DuplicateInitialsDetected(context, probe))
                    errors.Add($"A different Person with initials '{probe.ShortName}' already exists");
            }

            errors.AddRange(ValidateLineManagerFields(context, request, person.PersonId));

            return errors;
        }

        /// <summary>
        /// Update the Person's Name, StartDate, EndDate, FTE and/or LineManager.
        /// </summary>
        /// <param name="context">Database context.</param>
        /// <param name="request">Incoming person update request.</param>
        /// <returns>Identifier payload for the updated person.</returns>
        public WritePersonResponseDTO UpdatePerson(PPMToolContext context, UpdatePersonRequestDTO request)
        {
            var person = personService.GetById(context, request.PersonId)!;

            if (request.Name != null) person.Name = request.Name.Trim();
            if (request.StartDate.HasValue) person.StartDate = GeneralHelpers.AsUnspecifiedKind(request.StartDate.Value);
            if (request.EndDate.HasValue) person.EndDate = GeneralHelpers.AsUnspecifiedKind(request.EndDate.Value);
            if (request.FTE.HasValue) person.FTE = request.FTE.Value;

            var lineManager = ResolveLineManager(context, request);
            if (lineManager != null) person.LineManager = lineManager;

            var result = personService.Update(context, person);
            if (result < 0)
                throw new InvalidOperationException($"PersonService.Update returned {result} (duplicate) despite passing ValidatePersonUpdate() -- possible race condition");

            if (request.Name != null)
                userService.UpdateDisplayName(context, person);

            return new WritePersonResponseDTO(person.PersonId, person.ShortName);
        }

        /// <summary>
        /// Validates line-manager fields in an update person request.
        /// </summary>
        /// <param name="context">Database context.</param>
        /// <param name="request">Incoming person update request.</param>
        /// <param name="subjectPersonId">Identifier of the person being updated.</param>
        /// <returns>Validation errors, or an empty list when valid.</returns>
        private List<string> ValidateLineManagerFields(PPMToolContext context, UpdatePersonRequestDTO request, int subjectPersonId)
        {
            var errors = new List<string>();

            var hasId = request.LineManagerPersonId.HasValue;
            var hasUsername = !string.IsNullOrWhiteSpace(request.LineManagerUsername);

            if (hasId && hasUsername)
            {
                errors.Add("Supply at most one of LineManagerPersonId or LineManagerUsername, not both");
                return errors;
            }

            if (!hasId && !hasUsername) return errors;

            if (hasUsername)
            {
                // A line manager is a Person, so the username has to lead to one
                var user = userService.GetByUsernameWithWorkloadModels(context, request.LineManagerUsername!);
                if (user == null)
                {
                    errors.Add($"LineManagerUsername '{request.LineManagerUsername}' does not match any User");
                    return errors;
                }
                if (user.Person == null)
                {
                    errors.Add($"LineManagerUsername '{request.LineManagerUsername}' belongs to a User with no linked Person, so it can't name a line manager; use LineManagerPersonId");
                    return errors;
                }
            }

            var manager = ResolveLineManager(context, request);
            if (manager == null)
            {
                errors.Add($"LineManagerPersonId {request.LineManagerPersonId} does not exist");
            }
            else if (manager.PersonId == subjectPersonId)
            {
                errors.Add("A Person cannot be their own line manager");
            }

            return errors;
        }

        /// <summary>
        /// Resolves the requested line manager from person ID or username fields.
        /// </summary>
        /// <param name="context">Database context.</param>
        /// <param name="request">Incoming person update request.</param>
        /// <returns>The resolved manager, or <c>null</c> when no change is requested.</returns>
        private Person? ResolveLineManager(PPMToolContext context, UpdatePersonRequestDTO request)
        {
            if (request.LineManagerPersonId.HasValue)
                return personService.GetById(context, request.LineManagerPersonId.Value);

            if (!string.IsNullOrWhiteSpace(request.LineManagerUsername))
                return userService.GetByUsernameWithWorkloadModels(context, request.LineManagerUsername)?.Person;

            return null;
        }
    }
}
