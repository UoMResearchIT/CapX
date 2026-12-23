// SPDX-FileCopyrightText: 2026 University of Manchester
//
// SPDX-License-Identifier: apache-2.0

namespace PPMTool.Tests.API.FundingSources
{
    public class AuthorizationTests : BaseApiTest
    {
        [Test]
        public async Task GetAllFundingSourcesAsNonManagerShouldReturnUnauthorised()
        {
            using (var client = GetClientAsDeveloper())
            {
                var response = await client.GetAsync($"fundingSources/getAll?projectId={ProjectId}");
                Assert.That(response.StatusCode, Is.EqualTo(System.Net.HttpStatusCode.Unauthorized));
            }
        }

        [Test]
        public async Task GetFundingSourceByIdAsNonManagerShouldReturnUnauthorised()
        {
            using (var client = GetClientAsDeveloper())
            {
                var response = await client.GetAsync($"fundingSources/getById?fundingSourceId={FundingSourceId}");
                Assert.That(response.StatusCode, Is.EqualTo(System.Net.HttpStatusCode.Unauthorized));
            }
        }
    }
}
