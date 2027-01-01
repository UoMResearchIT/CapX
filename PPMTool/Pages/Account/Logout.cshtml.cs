// SPDX-FileCopyrightText: 2026 - 2027 University of Manchester
//
// SPDX-License-Identifier: apache-2.0

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
#if RELEASE
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
#endif

#pragma warning disable IDE0052

namespace PPMTool.Pages.Account
{
    public class LogoutModel : PageModel
    {
        private readonly IConfiguration configuration;

        public LogoutModel(IConfiguration configuration)
        {
            this.configuration = configuration;
        }

#if RELEASE
        public IActionResult OnGet()
        {
            var authType = configuration.GetValue<string>("Authentication:Type", "CAS");
            if (authType == "CAS")
            {
                return SignOut(CookieAuthenticationDefaults.AuthenticationScheme);
            }
            else if (authType == "AzureAd")
            {
                return SignOut(
                    new AuthenticationProperties
                    {
                        RedirectUri = "/"
                    },
                    OpenIdConnectDefaults.AuthenticationScheme,
                    CookieAuthenticationDefaults.AuthenticationScheme);
            }
            throw new InvalidOperationException($"Unsupported authentication type: {authType}");
        }
#else
        public IActionResult OnGet()
        {
            HttpContext.SignOutAsync().GetAwaiter().GetResult();
            return Redirect("/");
        }
#endif
    }
}
