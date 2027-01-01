// SPDX-FileCopyrightText: 2026 - 2027 University of Manchester
//
// SPDX-License-Identifier: apache-2.0

using Microsoft.EntityFrameworkCore;
using PPMTool.Data.Context;
using PPMTool.Data.Entities;

namespace PPMTool.Services
{
    public class PersonService : BaseEntityService<Person>
    {
        public PersonService(ILogger<PersonService> logger) : base(logger)
        {
        }

        /// <inheritdoc />
        public override int Add(PPMToolContext context, Person personModel, bool commitChanges = true)
        {
            if (DuplicateDetected(context, personModel))
            {
                // Duplicate found
                return -1;
            }
            if (DuplicateInitialsDetected(context, personModel))
            {
                // Duplicate found
                return -2;
            }

            context.People.Add(personModel);
            if (commitChanges) CommitChanges(context);
            return personModel.PersonId;
        }

        /// <summary>
        /// Duplicate determined by name
        /// </summary>
        /// <param name="context"></param>
        /// <param name="entity"></param>
        /// <returns></returns>
        public override bool DuplicateDetected(PPMToolContext context, Person entity)
        {
            return context.People.Any(p => p.Name.Trim().ToLower() == entity.Name.Trim().ToLower() && p.PersonId != entity.PersonId);
        }

        /// <summary>
        /// Duplicate determined by initials
        /// </summary>
        /// <param name="context"></param>
        /// <param name="entity"></param>
        /// <returns></returns>
        public bool DuplicateInitialsDetected(PPMToolContext context, Person entity)
        {
            return context.People.Any(p => p.ShortName.Trim().ToLower() == entity.ShortName.Trim().ToLower() && p.PersonId != entity.PersonId);
        }

        /// <inheritdoc />
        public override IEnumerable<Person> GetAll(PPMToolContext context)
        {
            return context.People
                .Include(p => p.OwnedSkills)
                    .ThenInclude(x => x.SkillTag)
                .Include(p => p.WorkloadModelChanges)
                    .ThenInclude(x => x.CostValueSet)
                .Include(p => p.Absences)
                .ToList();
        }

        /// <summary>
        /// Gets people table entities without any includes
        /// </summary>
        /// <param name="context"></param>
        /// <returns></returns>
        public async Task<IEnumerable<Person>> GetAllShallowAsync(PPMToolContext context)
        {
            return await context.People
                .OrderBy(x => x.Name)
                .ToListAsync();
        }

        /// <summary>
        /// Get a person based on their ID
        /// </summary>
        /// <param name="context"></param>
        /// <param name="personId"></param>
        /// <returns></returns>
        internal Person GetById(PPMToolContext context, int personId)
        {
            return GetAll(context).FirstOrDefault(x => x.PersonId == personId);
        }

        /// <inheritdoc />
        public override int Update(PPMToolContext context, Person personModel, bool commitChanges = true)
        {
            if (DuplicateDetected(context, personModel))
            {
                // Duplicate found
                return -1;
            }
            if (DuplicateInitialsDetected(context, personModel))
            {
                // Duplicate found
                return -2;
            }
            context.People.Update(personModel);
            if (commitChanges) CommitChanges(context);
            return personModel.PersonId;
        }

        /// <summary>
        /// Deletes the person and everything associated with them including notes they have authored or edited.
        /// Maintains projects they owned but unsets the PM.
        /// </summary>
        /// <param name="context"></param>
        /// <param name="entity"></param>
        /// <param name="commitChanges"></param>
        public override void Delete(PPMToolContext context, Person entity, bool commitChanges = true)
        {
            // Set project manager on all projects owned by person to null
            foreach (var project in context.Projects.Where(x => x.ProjectManager.PersonId == entity.PersonId))
            {
                project.ProjectManager = null;
            }

            // Delete all the resources that have been created against this person
            context.Resources.RemoveRange(context.Resources.Where(x => x.Person.PersonId == entity.PersonId));

            // Delete all absences created against the person
            context.Absence.RemoveRange(context.Absence.Where(x => x.Person.PersonId == entity.PersonId));

            // Delete all workload models created against the person
            context.WorkloadModelChanges.RemoveRange(context.WorkloadModelChanges.Where(x => x.Person.PersonId == entity.PersonId));

            // Delete all users created against the person
            context.Users.RemoveRange(context.Users.Where(x => x.Person.PersonId == entity.PersonId));

            // Delete all notes created or edited by the person
            context.Notes.RemoveRange(context.Notes.Where(x => x.Author.Person.PersonId == entity.PersonId || x.Editor.Person.PersonId == entity.PersonId));

            // Remove entity from the owned skills
            context.OwnedSkills.RemoveRange(context.OwnedSkills.Where(x => x.Owner.PersonId == entity.PersonId));

            // Remove the person from the table
            context.People.Remove(entity);

            // Save changes as required
            if (commitChanges)
            {
                CommitChanges(context);
            }
        }

        /// <summary>
        /// Returns a list of absences in the DB for the people provided
        /// </summary>
        /// <param name="context"></param>
        /// <param name="people"></param>
        /// <returns></returns>
        internal IEnumerable<Absence> GetAbsencesForPeople(PPMToolContext context, IEnumerable<Person> people)
        {
            return context.Absence.Where(x => people.Select(x => x.PersonId).Contains(x.Person.PersonId));
        }

        /// <summary>
        /// Get a person based on their name
        /// </summary>
        /// <param name="context"></param>
        /// <param name="name"></param>
        /// <returns></returns>
        internal Person GetByName(PPMToolContext context, string name)
        {
            return context.People.Where(x => x.Name == name).Include(x => x.WorkloadModelChanges).FirstOrDefault();
        }

        /// <summary>
        /// Gets all people managed by the supplied person
        /// </summary>
        /// <param name="context"></param>
        /// <param name="activeUser"></param>
        /// <returns></returns>
        internal IEnumerable<Person> GetManagedStaff(PPMToolContext context, Person activeUser)
        {
            return context.People.Where(x => activeUser != null && x.LineManager != null && x.LineManager.PersonId == activeUser.PersonId);
        }

        /// <summary>
        /// Gets all the workload model changes for the person
        /// </summary>
        /// <param name="context"></param>
        /// <param name="personId"></param>
        /// <returns></returns>
        internal IEnumerable<WorkloadModelChange> GetWorkloadModelChanges(PPMToolContext context, int personId)
        {
            return context.WorkloadModelChanges
                .Include(x => x.Person)
                .Where(x => x.Person.PersonId == personId);
        }

        /// <summary>
        /// Get the people who are actively employed during the window given (inclusive dates)
        /// </summary>
        /// <param name="context"></param>
        /// <param name="startDate"></param>
        /// <param name="endDate"></param>
        /// <returns></returns>
        internal async Task<IList<Person>> GetEmployedPeopleShallowAsync(PPMToolContext context, DateTime startDate, DateTime endDate)
        {
            var people = await GetAllShallowAsync(context);
            return people
                .Where(x => x.StartDate <= endDate && (x.EndDate == null || x.EndDate >= startDate))
                .ToList();
        }

        /// <summary>
        /// Get all people who have a Project Management allowance during the given window
        /// </summary>
        /// <param name="context"></param>
        /// <param name="startDate"></param>
        /// <param name="endDate"></param>
        /// <returns></returns>
        public IEnumerable<Person> GetPeopleWithProjectManagementAllowanceDuringWindow(PPMToolContext context, DateTime startDate, DateTime endDate)
        {
            var employedPeople = context.People
                .Where(x => x.StartDate.Date <= endDate && (x.EndDate == null || x.EndDate.Value.Date >= startDate))
                .ToList();

            return employedPeople
                .Where(person =>
                {
                    // Get all WLM changes for this person ordered by date descending
                    var allWlmChanges = context.WorkloadModelChanges
                        .Where(w => w.Person.PersonId == person.PersonId)
                        .OrderByDescending(w => w.ChangeDate)
                        .ToList();

                    // If none then return
                    if (!allWlmChanges.Any())
                        return false;

                    // Get the last change before the window starts (applies at window start)
                    var changeBeforeWindow = allWlmChanges
                        .Where(w => w.ChangeDate.Date < startDate)
                        .FirstOrDefault();

                    // Get all changes that occur during the window
                    var changesInWindow = allWlmChanges
                        .Where(w => w.ChangeDate.Date >= startDate && w.ChangeDate.Date <= endDate)
                        .ToList();

                    // Concat them all into a single range
                    var relevantChanges = new List<WorkloadModelChange>();
                    if (changeBeforeWindow != null)
                        relevantChanges.Add(changeBeforeWindow);
                    relevantChanges.AddRange(changesInWindow);

                    // Return true if any relevant change has Project Management allowance
                    return relevantChanges.Any(w => w.ProjectManagementFTE > 0);
                })
                .ToList();
        }

        /// <summary>
        /// Get a shallow load of a person based on their short name.
        /// </summary>
        /// <param name="context"></param>
        /// <param name="shortName"></param>
        /// <returns></returns>
        public Person GetByShortName(PPMToolContext context, string shortName)
        {
            return context.People.FirstOrDefault(x => x.ShortName.ToLower() == shortName.ToLower());
        }
    }
}
