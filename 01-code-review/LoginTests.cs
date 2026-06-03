using Microsoft.Playwright;
using Microsoft.Playwright.NUnit;
using NUnit.Framework;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace EcommerceTests
{
    [TestFixture]
    public class LoginTests : PageTest
    {
        private string baseUrl = "https://example-shop.com";
        private string email = "test@example.com";
        private string password = "Password123!";

        [Test]
        public async Task UserCanLoginWithValidCredentials()
        {
            await Page.GotoAsync(baseUrl + "/login");

            await Page.Locator("#email").FillAsync(email);
            await Page.Locator("#password").FillAsync(password);

            var loginButton = Page.Locator("button[type='submit']");
            await loginButton.ClickAsync();

            await Expect(Page).ToHaveURLAsync(baseUrl + "/dashboard");

            var userName = Page.Locator(".user-name");
            await Expect(userName).ToHaveTextAsync("Test User");
        }

        [Test]
        public async Task LoginFailsWithInvalidPassword()
        {
            await Page.GotoAsync(baseUrl + "/login");

            await Page.Locator("#email").FillAsync(email);
            await Page.Locator("#password").FillAsync("wrongpassword");

            var loginButton = Page.Locator("button[type='submit']");
            await loginButton.ClickAsync();

            var errorMsg = Page.Locator(".error-message");
            await Expect(errorMsg).ToBeVisibleAsync();
            await Expect(errorMsg).ToContainTextAsync("Invalid");
        }

        [Test]
        public async Task LoginFailsWithEmptyFields()
        {
            await Page.GotoAsync(baseUrl + "/login");

            var loginButton = Page.Locator("button[type='submit']");
            await loginButton.ClickAsync();

            await Expect(Page.Locator("#email-error")).ToBeVisibleAsync();
            await Expect(Page.Locator("#password-error")).ToBeVisibleAsync();
        }

        [Test]
        public async Task RememberMeCheckboxWorks()
        {
            await Page.GotoAsync(baseUrl + "/login");

            await Page.Locator("#email").FillAsync(email);
            await Page.Locator("#password").FillAsync(password);

            var rememberMe = Page.Locator("#remember-me");
            await rememberMe.CheckAsync();

            var loginButton = Page.Locator("button[type='submit']");
            await loginButton.ClickAsync();

            await Expect(Page).ToHaveURLAsync(baseUrl + "/dashboard");

            await Page.CloseAsync();

            var newPage = await Page.Context.NewPageAsync();
            await newPage.GotoAsync(baseUrl + "/dashboard");

            await Expect(newPage).ToHaveURLAsync(baseUrl + "/dashboard");
        }

        [Test]
        public async Task UserCanLogout()
        {
            await Page.GotoAsync(baseUrl + "/login");

            await Page.Locator("#email").FillAsync(email);
            await Page.Locator("#password").FillAsync(password);

            var loginButton = Page.Locator("button[type='submit']");
            await loginButton.ClickAsync();

            await Expect(Page).ToHaveURLAsync(baseUrl + "/dashboard");

            await Page.Locator(".logout-button").ClickAsync();

            await Expect(Page).ToHaveURLAsync(baseUrl + "/login");

            await Page.GotoAsync(baseUrl + "/dashboard");
            await Expect(Page).ToHaveURLAsync(baseUrl + "/login");
        }

        [Test]
        public async Task PasswordFieldShouldBeMasked()
        {
            await Page.GotoAsync(baseUrl + "/login");

            var passwordField = Page.Locator("#password");
            await Expect(passwordField).ToHaveAttributeAsync("type", "password");
        }

        [Test]
        public async Task ForgotPasswordLinkWorks()
        {
            await Page.GotoAsync(baseUrl + "/login");

            await Page.Locator("a.forgot-password-link").ClickAsync();

            await Expect(Page).ToHaveURLAsync(new Regex("forgot-password"));
        }

        [Test]
        public async Task SqlInjectionAttemptShouldFail()
        {
            await Page.GotoAsync(baseUrl + "/login");

            await Page.Locator("#email").FillAsync("admin' OR '1'='1");
            await Page.Locator("#password").FillAsync("admin' OR '1'='1");

            var loginButton = Page.Locator("button[type='submit']");
            await loginButton.ClickAsync();

            await Expect(Page).ToHaveURLAsync(baseUrl + "/login");
        }

        [Test]
        public async Task TestLoginWithSpacesInPassword()
        {
            await Page.GotoAsync(baseUrl + "/login");

            await Page.Locator("#email").FillAsync(email);
            await Page.Locator("#password").FillAsync("Password 123!");

            var loginButton = Page.Locator("button[type='submit']");
            await loginButton.ClickAsync();

            var errorMsg = Page.Locator(".error-message");
            await Expect(errorMsg).ToBeVisibleAsync();
        }

        [Test]
        public async Task TestMultipleLoginAttempts()
        {
            for (int i = 0; i < 3; i++)
            {
                await Page.GotoAsync(baseUrl + "/login");

                await Page.Locator("#email").FillAsync(email);
                await Page.Locator("#password").FillAsync("wrongpass" + i);

                var loginButton = Page.Locator("button[type='submit']");
                await loginButton.ClickAsync();

                await Expect(Page.Locator(".error-message")).ToBeVisibleAsync();
            }

            await Page.GotoAsync(baseUrl + "/login");

            await Page.Locator("#email").FillAsync(email);
            await Page.Locator("#password").FillAsync(password);

            var submitButton = Page.Locator("button[type='submit']");
            await submitButton.ClickAsync();

            await Expect(Page).ToHaveURLAsync(baseUrl + "/dashboard");
        }

        [Test]
        public async Task LoginWithEnterKey()
        {
            await Page.GotoAsync(baseUrl + "/login");

            await Page.Locator("#email").FillAsync(email);
            await Page.Locator("#password").FillAsync(password);

            await Page.Locator("#password").PressAsync("Enter");

            await Expect(Page).ToHaveURLAsync(new Regex("dashboard"));
        }

        private async Task DoLogin(string e, string p)
        {
            await Page.Locator("#email").FillAsync(e);
            await Page.Locator("#password").FillAsync(p);
            await Page.Locator("button[type='submit']").ClickAsync();
        }

        [Test]
        public async Task TestSessionTimeout()
        {
            await Page.GotoAsync(baseUrl + "/login");

            await DoLogin(email, password);
            await Expect(Page).ToHaveURLAsync(baseUrl + "/dashboard");

            // Simulate session timeout deterministically by clearing cookies
            await Page.Context.ClearCookiesAsync();

            await Page.GotoAsync(baseUrl + "/dashboard");
            await Expect(Page).ToHaveURLAsync(baseUrl + "/login");
        }

        [Test]
        public async Task LoginButtonShouldBeDisabledWhileLoading()
        {
            await Page.GotoAsync(baseUrl + "/login");

            await Page.Locator("#email").FillAsync(email);
            await Page.Locator("#password").FillAsync(password);

            var button = Page.Locator("button[type='submit']");
            await button.ClickAsync(new() { NoWaitAfter = true });

            await Expect(button).ToBeDisabledAsync();
        }

        [TearDown]
        public async Task Cleanup()
        {
            // No cleanup actions required for current context, but structure is maintained
            await Task.CompletedTask;
        }
    }
}
