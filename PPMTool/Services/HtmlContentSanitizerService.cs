// SPDX-FileCopyrightText: 2026 - 2027 University of Manchester
//
// SPDX-License-Identifier: apache-2.0

using System.Text.RegularExpressions;
using Ganss.Xss;

namespace PPMTool.Services
{
    /// <summary>
    /// HTML sanitisation service for removing potentially dangerous HTML content from user input.
    /// This is important for preventing XSS attacks and ensuring that only safe HTML is stored and displayed.
    /// </summary>
    public class HtmlContentSanitizerService
    {
        // SVG data can contain JavaScript, so allow only base64 JPEG and PNG images
        private static readonly Regex inlineImagePattern = new(
            @"^data:image/(?:jpg|jpeg|png);base64,[a-z0-9+/]*={0,2}$",
            RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

        /// <summary>
        /// The actual santiser instance
        /// </summary>
        private readonly HtmlSanitizer sanitizer;

        /// <summary>
        /// Constructor that configures the sanitizer to allow certain attributes like "class" and "data-id" while removing potentially harmful content.
        /// </summary>
        public HtmlContentSanitizerService()
        {
            sanitizer = new HtmlSanitizer();
            sanitizer.AllowedAttributes.Add("class");

            // Radzen stores pasted images as base64 data URLs. HtmlSanitizer removes these by default,
            // so restore only src attributes that pass our image format and content check
            sanitizer.RemovingAttribute += KeepSafeInlineImage;

            // This in particular should still all the mention tags in notes to work correctly
            sanitizer.AllowedAttributes.Add("data-id");
        }

        /// <summary>
        /// Sanitises the provided HTML string, removing any potentially harmful content while preserving allowed attributes.
        /// </summary>
        /// <param name="html"></param>
        /// <returns></returns>
        public string Sanitize(string html)
        {
            return string.IsNullOrWhiteSpace(html) ? string.Empty : sanitizer.Sanitize(html);
        }

        /// <summary>
        /// Keeps base64 JPEG and PNG image sources while the sanitiser removes other data URLs.
        /// </summary>
        /// <param name="sender">The sanitiser raising the event.</param>
        /// <param name="args">Details of the attribute being removed.</param>
        private static void KeepSafeInlineImage(object sender, RemovingAttributeEventArgs args)
        {
            // Cancelling removal keeps the attribute. Restrict this exception to img src attributes
            // so other elements and data URLs retain the sanitiser's default protection
            args.Cancel = args.Tag.NodeName.Equals("img", StringComparison.OrdinalIgnoreCase)
                          && args.Attribute.Name.Equals("src", StringComparison.OrdinalIgnoreCase)
                          && inlineImagePattern.IsMatch(args.Attribute.Value);
        }
    }
}
