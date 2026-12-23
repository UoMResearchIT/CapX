// SPDX-FileCopyrightText: 2026 University of Manchester
//
// SPDX-License-Identifier: apache-2.0

namespace PPMTool.Tests.API.OrgUnits
{
    public class AuthorizationTests : BaseApiTest
    {
        [Test]
        public async Task GetAllSchoolsAsNonManagerShouldReturnForbidden()
        {
            using (var client = GetClientAsDeveloper())
            {
                var response = await client.GetAsync("schools/getAll");
                Assert.That(response.StatusCode, Is.EqualTo(System.Net.HttpStatusCode.Forbidden));
            }
        }

        [Test]
        public async Task GetSchoolByIdAsNonManagerShouldReturnForbidden()
        {
            using (var client = GetClientAsDeveloper())
            {
                var response = await client.GetAsync($"schools/getById?schoolId={SchoolId}");
                Assert.That(response.StatusCode, Is.EqualTo(System.Net.HttpStatusCode.Forbidden));
            }
        }

        [Test]
        public async Task GetAllFacultiesAsNonManagerShouldReturnForbidden()
        {
            using (var client = GetClientAsDeveloper())
            {
                var response = await client.GetAsync("faculties/getAll");
                Assert.That(response.StatusCode, Is.EqualTo(System.Net.HttpStatusCode.Forbidden));
            }
        }

        [Test]
        public async Task GetFacultyByIdAsNonManagerShouldReturnForbidden()
        {
            using (var client = GetClientAsDeveloper())
            {
                var response = await client.GetAsync($"faculties/getById?facultyId={FacultyId}");
                Assert.That(response.StatusCode, Is.EqualTo(System.Net.HttpStatusCode.Forbidden));
            }
        }
    }
}
