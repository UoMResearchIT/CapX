// SPDX-FileCopyrightText: 2026 University of Manchester
//
// SPDX-License-Identifier: apache-2.0

namespace PPMTool.Tests.API.SubTasks
{
    public class AuthorizationTests : BaseApiTest
    {
        [Test]
        public async Task GetAllSubTasksAsNonManagerShouldReturnForbidden()
        {
            using (var client = GetClientAsDeveloper())
            {
                var response = await client.GetAsync($"subTasks/getAll?projectId={ProjectId}");
                Assert.That(response.StatusCode, Is.EqualTo(System.Net.HttpStatusCode.Forbidden));
            }
        }

        [Test]
        public async Task GetSubTaskByIdAsNonManagerShouldReturnForbidden()
        {
            using (var client = GetClientAsDeveloper())
            {
                var response = await client.GetAsync($"subTasks/getById?subTaskId={SubTaskId}");
                Assert.That(response.StatusCode, Is.EqualTo(System.Net.HttpStatusCode.Forbidden));
            }
        }
    }
}
