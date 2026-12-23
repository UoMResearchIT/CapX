// SPDX-FileCopyrightText: 2026 University of Manchester
//
// SPDX-License-Identifier: apache-2.0

namespace PPMTool.Tests.API.Resources
{
    public class AuthorizationTests : BaseApiTest
    {
        [Test]
        public async Task GetAllResourcesAsNonManagerShouldReturnForbidden()
        {
            using (var client = GetClientAsDeveloper())
            {
                var response = await client.GetAsync($"resources/getAll?subTaskId={SubTaskId}");
                Assert.That(response.StatusCode, Is.EqualTo(System.Net.HttpStatusCode.Forbidden));
            }
        }

        [Test]
        public async Task GetResourceByIdAsNonManagerShouldReturnForbidden()
        {
            using (var client = GetClientAsDeveloper())
            {
                var response = await client.GetAsync($"resources/getById?resourceId={ResourceId}");
                Assert.That(response.StatusCode, Is.EqualTo(System.Net.HttpStatusCode.Forbidden));
            }
        }

        [Test]
        public async Task GetAllResourcesForProjectAsNonManagerShouldReturnForbidden()
        {
            using (var client = GetClientAsDeveloper())
            {
                var response = await client.GetAsync($"resources/getAllForProject?projectId={ProjectId}");
                Assert.That(response.StatusCode, Is.EqualTo(System.Net.HttpStatusCode.Forbidden));
            }
        }
    }
}
