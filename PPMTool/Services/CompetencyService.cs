// SPDX-FileCopyrightText: 2026 - 2027 University of Manchester
//
// SPDX-License-Identifier: apache-2.0

using Microsoft.EntityFrameworkCore;
using PPMTool.Data;
using PPMTool.Data.Context;
using PPMTool.Data.Entities;

namespace PPMTool.Services
{
    public class CompetencyService : BaseEntityService<Competency>
    {
        private readonly HtmlContentSanitizerService htmlContentSanitizer;

        public CompetencyService(HtmlContentSanitizerService htmlContentSanitizer, ILogger<CompetencyService> logger) : base(logger)
        {
            this.htmlContentSanitizer = htmlContentSanitizer;
        }

        /// <inheritdoc />
        public override int Add(PPMToolContext context, Competency entity, bool commitChanges = true)
        {
            if (DuplicateDetected(context, entity))
            {
                return -1;
            }
            SanitizeCompetencyHtml(entity);
            context.Competencies.Add(entity);
            if (commitChanges)
            {
                CommitChanges(context);
            }
            return entity.CompetencyId;
        }

        /// <summary>
        /// We probably don't ever want to delete a competency as it would be messy if associated with past competency 
        /// assessments so it ought to be a soft delete by setting the <see cref="Competency.IsActive" /> property to false.
        /// </summary>
        /// <param name="context"></param>
        /// <param name="entity"></param>
        /// <param name="commitChanges"></param>
        public override void Delete(PPMToolContext context, Competency entity, bool commitChanges = true)
        {
            entity.IsActive = false;
            Update(context, entity);
        }

        /// <summary>
        /// Return all the competencies in the DB
        /// </summary>
        /// <param name="context"></param>
        /// <returns></returns>
        public override IEnumerable<Competency> GetAll(PPMToolContext context)
        {
            return context.Competencies
                .Include(x => x.Assessments);
        }

        /// <summary>
        /// Return all the competencies in the DB and asynchronously copies them to memory
        /// </summary>
        /// <param name="context"></param>
        /// <returns></returns>
        public async Task<IEnumerable<Competency>> GetAllAsync(PPMToolContext context)
        {
            return await context.Competencies
                .Include(x => x.Assessments)
                .ToListAsync();
        }

        /// <summary>
        /// Return only active competencies
        /// </summary>
        /// <param name="context"></param>
        /// <returns></returns>
        public async Task<IEnumerable<Competency>> GetAllActiveAsync(PPMToolContext context)
        {
            var allCompetencies = await GetAllAsync(context);
            return allCompetencies
                .Where(x => x.IsActive);
        }

        /// <summary>
        /// Returns the number of active competencies the given person has no assessment of any kind against
        /// </summary>
        /// <param name="context"></param>
        /// <param name="personId"></param>
        /// <returns></returns>
        public async Task<int> GetUnassessedCountAsync(PPMToolContext context, int personId)
        {
            return await context.Competencies
                .Where(x => x.IsActive && !x.Assessments.Any(a => a.PersonId == personId))
                .CountAsync();
        }

        /// <inheritdoc />
        public override int Update(PPMToolContext context, Competency entity, bool commitChanges = true)
        {
            if (DuplicateDetected(context, entity))
            {
                return -1;
            }
            SanitizeCompetencyHtml(entity);
            context.Competencies.Update(entity);
            if (commitChanges)
            {
                CommitChanges(context);
            }
            return entity.CompetencyId;
        }

        /// <summary>
        /// Return a competency by its ID
        /// </summary>
        /// <param name="context"></param>
        /// <param name="competencyId"></param>
        /// <returns></returns>
        public Competency GetById(PPMToolContext context, int competencyId)
        {
            return context.Competencies.FirstOrDefault(x => x.CompetencyId == competencyId);
        }

        /// <summary>
        /// Duplicate detected based on legacy ID
        /// </summary>
        /// <param name="context"></param>
        /// <param name="entity"></param>
        /// <returns></returns>
        public override bool DuplicateDetected(PPMToolContext context, Competency entity)
        {
            if (string.IsNullOrEmpty(entity?.LegacyId))
            {
                return false;
            }
            var legacyId = entity?.LegacyId.Clean();
            return context.Competencies.Any(x => x.CompetencyId != entity.CompetencyId && x.LegacyId.Trim().ToLower() == legacyId);
        }

        /// <summary>
        /// Update a competency assessment
        /// </summary>
        /// <param name="context"></param>
        /// <param name="entity"></param>
        /// <param name="commitChanges"></param>
        /// <returns></returns>
        public int UpdateAssessment(PPMToolContext context, CompetencyAssessment entity, bool commitChanges = true)
        {
            SanitizeAssessmentHtml(entity);
            context.CompetencyAssessments.Update(entity);
            if (commitChanges)
            {
                CommitChanges(context);
            }
            return entity.CompetencyAssessmentId;
        }

        /// <summary>
        /// Add a new competency assessment
        /// </summary>
        /// <param name="context"></param>
        /// <param name="entity"></param>
        /// <param name="commitChanges"></param>
        /// <returns></returns>
        public int AddAssessment(PPMToolContext context, CompetencyAssessment entity, bool commitChanges = true)
        {
            SanitizeAssessmentHtml(entity);
            context.CompetencyAssessments.Add(entity);
            if (commitChanges)
            {
                CommitChanges(context);
            }
            return entity.CompetencyAssessmentId;
        }

        /// <summary>
        /// Method to sanitise the HTML content in the competency
        /// </summary>
        /// <param name="competency"></param>
        private void SanitizeCompetencyHtml(Competency competency)
        {
            competency.Description = htmlContentSanitizer.Sanitize(competency.Description);
            competency.Objective = htmlContentSanitizer.Sanitize(competency.Objective);
        }

        /// <summary>
        /// Method to sanitise the HTML content in the assessment
        /// </summary>
        /// <param name="assessment"></param>
        private void SanitizeAssessmentHtml(CompetencyAssessment assessment)
        {
            assessment.Evidence = htmlContentSanitizer.Sanitize(assessment.Evidence);
            assessment.CompetencyDescription = htmlContentSanitizer.Sanitize(assessment.CompetencyDescription);
            assessment.CompetencyObjective = htmlContentSanitizer.Sanitize(assessment.CompetencyObjective);
        }
    }
}
