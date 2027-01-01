// SPDX-FileCopyrightText: 2026 - 2027 University of Manchester
//
// SPDX-License-Identifier: apache-2.0

using PPMTool.Services;

namespace PPMTool.UnitTests.Core
{
    [TestFixture]
    public class HtmlContentSanitizerServiceTests
    {
        private const string pngBase64 =
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==";

        private readonly HtmlContentSanitizerService sanitizer = new();

        [TestCase("jpg")]
        [TestCase("jpeg")]
        [TestCase("png")]
        public void SanitizePreservesBase64RasterImagesOnImgSrc(string imageType)
        {
            var html = $"<img src=\"data:image/{imageType};base64,{pngBase64}\">";

            var result = sanitizer.Sanitize(html);

            Assert.That(result, Is.EqualTo(html));
        }

        [TestCase("onerror", "alert(1)")]
        [TestCase("onload", "alert(1)")]
        [TestCase("onclick", "alert(1)")]
        public void SanitizeRemovesEventHandlerAttributesFromImages(string attribute, string value)
        {
            var html = $"<img src=\"data:image/png;base64,{pngBase64}\" {attribute}=\"{value}\">";

            var result = sanitizer.Sanitize(html);

            Assert.Multiple(() =>
            {
                Assert.That(result, Does.Contain($"data:image/png;base64,{pngBase64}"));
                Assert.That(result, Does.Not.Contain(attribute));
                Assert.That(result, Does.Not.Contain(value));
            });
        }

        [TestCase("<img src=\"data:image/svg+xml;base64,PHN2Zz48c2NyaXB0PmFsZXJ0KDEpPC9zY3JpcHQ+PC9zdmc+\">")]
        [TestCase("<img src=\"data:text/html;base64,PHNjcmlwdD5hbGVydCgxKTwvc2NyaXB0Pg==\">")]
        [TestCase("<img src=\"javascript:alert(1)\">")]
        public void SanitizeRemovesUnsupportedOrExecutableImgSources(string html)
        {
            var result = sanitizer.Sanitize(html);

            Assert.Multiple(() =>
            {
                Assert.That(result, Does.Contain("<img"));
                Assert.That(result, Does.Not.Contain("src="));
                Assert.That(result, Does.Not.Contain("alert(1)"));
            });
        }

        [TestCase("<iframe src=\"data:image/png;base64,{0}\"></iframe>")]
        [TestCase("<a href=\"data:image/png;base64,{0}\">link</a>")]
        [TestCase("<object data=\"data:image/png;base64,{0}\"></object>")]
        [TestCase("<embed src=\"data:image/png;base64,{0}\">")]
        [TestCase("<script src=\"data:image/png;base64,{0}\"></script>")]
        [TestCase("<img srcset=\"data:image/png;base64,{0} 1x\">")]
        public void SanitizeDoesNotAllowInlineImageExceptionOutsideImgSrc(string htmlTemplate)
        {
            var result = sanitizer.Sanitize(string.Format(htmlTemplate, pngBase64));

            Assert.That(result, Does.Not.Contain("data:image/"));
        }

        [Test]
        public void SanitizeRemovesHtmlInjectionAndPreservesOnlyTheSafeImageAttribute()
        {
            var html =
                $"<img src='data:image/png;base64,{pngBase64}' " +
                "onerror='alert(1)' onload='alert(1)' style='background:url(javascript:alert(1))'>" +
                "<script>alert(1)</script>";

            var result = sanitizer.Sanitize(html);

            Assert.Multiple(() =>
            {
                Assert.That(result, Does.Contain($"data:image/png;base64,{pngBase64}"));
                Assert.That(result, Does.Not.Contain("onerror"));
                Assert.That(result, Does.Not.Contain("onload"));
                Assert.That(result, Does.Not.Contain("javascript:"));
                Assert.That(result, Does.Not.Contain("<script"));
                Assert.That(result, Does.Not.Contain("alert(1)"));
            });
        }
    }
}
