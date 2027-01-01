// SPDX-FileCopyrightText: 2026 - 2027 University of Manchester
//
// SPDX-License-Identifier: apache-2.0

using Microsoft.EntityFrameworkCore;
using PPMTool.Data.Context;
using PPMTool.Data.Entities;
using PPMTool.Data.Enums;

namespace PPMTool.Services
{
    public class UserService : BaseEntityService<User>
    {
        public UserService(ILogger<UserService> logger) : base(logger)
        {
        }

        /// <inheritdoc />
        public override int Add(PPMToolContext context, User entity, bool commitChanges = true)
        {
            if (DuplicateDetected(context, entity))
            {
                return -1;
            }
            context.Users.Add(entity);
            if (commitChanges) CommitChanges(context);
            return entity.UserId;
        }

        /// <inheritdoc />
        public override bool DuplicateDetected(PPMToolContext context, User entity)
        {
            return GetAll(context).Any(x => x.GetStandardisedUserName() == entity.GetStandardisedUserName() && x.UserId != entity.UserId);
        }

        /// <inheritdoc />
        public override void Delete(PPMToolContext context, User entity, bool commitChanges = true)
        {
            context.Users.Remove(entity);
            if (commitChanges) CommitChanges(context);
        }

        /// <inheritdoc />
        public override IEnumerable<User> GetAll(PPMToolContext context)
        {
            return context.Users
                .Include(x => x.Person);
        }

        /// <inheritdoc />
        public override int Update(PPMToolContext context, User entity, bool commitChanges = true)
        {
            if (DuplicateDetected(context, entity))
            {
                return -1;
            }
            context.Users.Update(entity);
            if (commitChanges) CommitChanges(context);
            return entity.UserId;
        }

        /// <summary>
        /// Get the user that matches the given username
        /// </summary>
        /// <param name="context"></param>
        /// <param name="username"></param>
        /// <returns></returns>
        public User GetByUsername(PPMToolContext context, string username)
        {
            return GetAll(context)
                .FirstOrDefault(x => x.GetStandardisedUserName() == username);
        }

        /// <summary>
        /// Get the role type for the given username
        /// </summary>
        /// <param name="context"></param>
        /// <param name="username"></param>
        /// <returns></returns>
        public RoleType GetRoleTypeForUsername(PPMToolContext context, string username)
        {
            User match = GetAll(context)
                .FirstOrDefault(x => x.GetStandardisedUserName() == username);

            // Read role type or else no role
            if (match != null)
            {
                return match.RoleType;
            }
            return RoleType.None;
        }

        /// <summary>
        /// Update the last logged in time for the given user
        /// </summary>
        /// <param name="context"></param>
        /// <param name="userEntity"></param>
        public void UpdateLastLoggedIn(PPMToolContext context, User userEntity)
        {
            userEntity.LastLoggedIn = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            context.Users.Update(userEntity);
            CommitChanges(context);
        }

        /// <summary>
        /// Get the user that matches the given username or email
        /// </summary>
        /// <param name="context"></param>
        /// <param name="normalisedUsernameOrEmail"></param>
        /// <returns></returns>
        public User GetByUsernameOrEmail(PPMToolContext context, string normalisedUsernameOrEmail)
        {
            return GetAll(context)
                .FirstOrDefault(x => x.MatchesClaim(normalisedUsernameOrEmail));
        }

        /// <summary>
        /// Get a list of primary keys of the person objects associated with managers or superusers
        /// </summary>
        /// <param name="context"></param>
        /// <returns></returns>
        internal IEnumerable<int> GetAllManagerPersonId(PPMToolContext context)
        {
            return context.Users
                .Include(x => x.Person)
                .Where(x => (x.RoleType == RoleType.Manager || x.RoleType == RoleType.Superuser) && x.Person != null)
                .Select(x => x.Person.PersonId);
        }

        /// <summary>
        /// Update the display name for all users linked to the given person model
        /// </summary>
        /// <param name="context"></param>
        /// <param name="personModel"></param>
        internal void UpdateDisplayName(PPMToolContext context, Person personModel)
        {
            // If person model is null then there is nothing to update
            if (personModel == null) { return; }

            // Find linked users
            var linkedUsers =
                context.Users
                    .Include(x => x.Person)
                    .Where(x => x.Person != null && x.Person!.PersonId == personModel.PersonId);

            // If there is a person linked to this user
            if (linkedUsers.Count() > 0)
            {
                // Update the display name for all users linked to this person
                foreach (var user in linkedUsers)
                {
                    if (user.Name != personModel.Name)
                    {
                        logger.LogInformation($"Updating display name for {personModel.Name}");
                        user.Name = personModel.Name;
                        Update(context, user);
                    }
                }
            }
        }

        /// <summary>
        /// Get a user entity by its primary key.
        /// </summary>
        /// <param name="context"></param>
        /// <param name="userId"></param>
        /// <returns></returns>
        public User GetById(PPMToolContext context, int userId)
        {
            return GetAll(context)
                .FirstOrDefault(x => x.UserId == userId);
        }

        /// <summary>
        /// Get the user with the given username, ignoring case and surrounding whitespace, with
        /// their person and that person's workload model changes, which assignment checks need.
        /// </summary>
        /// <param name="context"></param>
        /// <param name="username"></param>
        /// <returns>The user, or null if there is none.</returns>
        public User GetByUsernameWithWorkloadModels(PPMToolContext context, string username)
        {
            if (string.IsNullOrWhiteSpace(username)) return null;
            var normalised = username.Trim().ToLower();
            return context.Users
                .Include(x => x.Person)
                    .ThenInclude(x => x.WorkloadModelChanges)
                .FirstOrDefault(x => x.CASUserName.Trim().ToLower() == normalised);
        }
    }
}
