// SPDX-FileCopyrightText: 2026 University of Manchester
//
// SPDX-License-Identifier: apache-2.0

using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using PPMTool.API.Authentication;
using PPMTool.API.Services;
using PPMTool.Data.Context;
using PPMTool.Data.Entities;
using PPMTool.Data.Enums;

namespace PPMTool.Tests.API
{
    /// <summary>
    /// Contains tests for API key authentication middleware behavior.
    /// </summary>
    /// <remarks>Verifies missing or unknown API keys return unauthorized responses and expired active keys
    /// are deactivated.</remarks>
    [TestFixture]
    public class AuthMiddlewareTests
    {
        /// <summary>
        /// Verifies that a request without an API key is rejected as unauthorized.
        /// </summary>
        /// <returns>A task that represents the asynchronous assertion.</returns>
        [Test]
        public async Task MissingApiKeyReturnsUnauthorized()
        {
            // Pass a null key to the middleware and assert it returns unauthorized without throwing exceptions.
            await AssertUnauthorizedAsync(null);
        }

        /// <summary>
        /// Verifies that an unknown API key results in an unauthorized response.
        /// </summary>
        /// <returns>A task that represents the asynchronous test operation.</returns>
        [Test]
        public async Task UnknownApiKeyReturnsUnauthorized()
        {
            // Pass a fake API key to the middleware and assert it returns unauthorized without throwing exceptions.
            await AssertUnauthorizedAsync("unknown-api-key");
        }

        /// <summary>
        /// Verifies that an expired API key is rejected and deactivated.
        /// </summary>
        /// <remarks>Confirms that the middleware returns unauthorized and updates the key's active state
        /// to false.</remarks>
        /// <returns>A task that represents the asynchronous test operation.</returns>
        [Test]
        public async Task ExpiredApiKeyReturnsUnauthorizedAndIsDeactivated()
        {
            // Create an in-memory context and put a test API key in it that is already expired.
            await using var context = CreateContext();
            var key = new ApiKey
            {
                Owner = new User
                {
                    RoleType = RoleType.Developer,
                    CASUserName = "expired-key-test",
                    Name = "Expired Key Test",
                    EmailAddress = "expired-key-test@example.org"
                },
                Key = "expired-api-key",
                Description = "Expired middleware test key",
                Active = true,
                ExpiresAt = DateTime.UtcNow.AddMinutes(-1)
            };
            context.ApiKeys.Add(key);
            await context.SaveChangesAsync();

            // Invoke the middleware with the expired key and the context created here and verify it returns unauthorized.
            await AssertUnauthorizedAsync(key.Key, context);

            // Middleware should have set the key's Active property to false, so reload it from the context and assert that it is now inactive.
            Assert.That(key.Active, Is.False);
        }

        /// <summary>
        /// Asserts that the API key is unauthorized.
        /// </summary>
        /// <param name="apiKey">The API key to validate.</param>
        /// <returns>A task that represents the asynchronous operation.</returns>
        private static async Task AssertUnauthorizedAsync(string? apiKey)
        {
            // Create an in-memory context for the middleware to use.
            await using var context = CreateContext();

            // Invoke the middleware with the provided API key and the in-memory context, asserting that it returns unauthorized.
            await AssertUnauthorizedAsync(apiKey, context);
        }

        /// <summary>
        /// Verifies that an API key is rejected without invoking the downstream endpoint.
        /// </summary>
        /// <param name="apiKey">The API key to include in the request headers, or null to omit the header.</param>
        /// <param name="context">The PPM tool context supplied to the authentication middleware.</param>
        /// <returns>A task that completes after the unauthorized response and downstream invocation are verified.</returns>
        private static async Task AssertUnauthorizedAsync(string? apiKey, PPMToolContext context)
        {
            // Invoke the middleware directly with an in-memory request.
            var httpContext = new DefaultHttpContext();
            httpContext.Response.Body = new MemoryStream();
            if (apiKey != null)
            {
                httpContext.Request.Headers["x-api-key"] = apiKey;
            }

            // Track downstream invocation to prove rejected keys never reach the endpoint.
            var nextCalled = false;
            var middleware = new APIKeyAuthMiddleware(_ =>
            {
                nextCalled = true;
                return Task.CompletedTask;
            }, new APIAuthService());

            // Directly invoke the middleware with the in-memory HTTP context and the in-memory database context.
            await middleware.Invoke(httpContext, context);

            // Assert that the response status code is 401 Unauthorized and that the downstream endpoint was not called.
            Assert.That(httpContext.Response.StatusCode, Is.EqualTo(StatusCodes.Status401Unauthorized));
            Assert.That(nextCalled, Is.False);
        }

        /// <summary>
        /// Creates an in-memory PPM tool database context.
        /// </summary>
        /// <returns>A new PPMToolContext configured with a unique in-memory database.</returns>
        private static PPMToolContext CreateContext()
        {
            var options = new DbContextOptionsBuilder<PPMToolContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;
            return new PPMToolContext(options);
        }
    }
}
