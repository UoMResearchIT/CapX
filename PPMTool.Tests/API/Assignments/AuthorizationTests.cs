// SPDX-FileCopyrightText: 2026 University of Manchester
//
// SPDX-License-Identifier: apache-2.0

namespace PPMTool.Tests.API.Assignments
{
    public class AuthorizationTests : BaseApiTest
    {
        [Test]
        public async Task GetAssignmentsAsNonManagerShouldReturnForbidden()
        {
            using (var client = GetClientAsDeveloper())
            {
                // Confirm that the authenticated non-manager is forbidden from accessing the endpoint.
                var response = await client.GetAsync($"assignments/getAssignments?startDate={GetStartDate()}&endDate={GetEndDate()}");
                Assert.That(response.StatusCode, Is.EqualTo(System.Net.HttpStatusCode.Forbidden));
            }
        }
    }
}
