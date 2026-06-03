using Microsoft.Playwright;
using Microsoft.Playwright.NUnit;
using NUnit.Framework;
using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using EcommerceTests.Helpers;
using EcommerceTests.PageObjects;

namespace EcommerceTests.Integration
{
    [TestFixture]
    public class PromotionFlowTests : PageTest
    {
        private ApiClient _apiClient;
        private DatabaseHelper _dbHelper;
        private string _uiBaseUrl;
        private string _apiBaseUrl;

        [SetUp]
        public void Setup()
        {
            var configPath = Path.Combine(TestContext.CurrentContext.TestDirectory, "appsettings.json");
            if (!File.Exists(configPath))
            {
                throw new FileNotFoundException($"Configuration file not found at: {configPath}");
            }

            var configJson = File.ReadAllText(configPath);
            using var doc = JsonDocument.Parse(configJson);
            var root = doc.RootElement.GetProperty("TestConfiguration");

            // Setup API Client
            var apiNode = root.GetProperty("Api");
            _apiBaseUrl = apiNode.GetProperty("BaseUrl").GetString();
            _apiClient = new ApiClient(_apiBaseUrl);

            // Setup Database Helper
            var dbNode = root.GetProperty("Database");
            var dbHost = dbNode.GetProperty("Host").GetString();
            var dbPort = dbNode.GetProperty("Port").GetInt32();
            var dbDb = dbNode.GetProperty("Database").GetString();
            var dbUser = dbNode.GetProperty("Username").GetString();
            var dbPass = dbNode.GetProperty("Password").GetString();
            _dbHelper = new DatabaseHelper(dbHost, dbPort, dbDb, dbUser, dbPass);
            _dbHelper.Connect();

            // Setup UI Url
            var uiNode = root.GetProperty("UI");
            _uiBaseUrl = uiNode.GetProperty("BaseUrl").GetString();

            // Set headed/headless mode dynamically based on appsettings.json
            var headless = uiNode.GetProperty("Headless").GetBoolean();
            Environment.SetEnvironmentVariable("HEADED", headless ? "0" : "1");
        }
        [TearDown]
        public async Task Cleanup()
        {
            if (_dbHelper != null)
            {
                _dbHelper.Disconnect();
            }

            if (_apiClient != null)
            {
                // Reset database completely after each test to maintain idempotency
                await _apiClient.ResetDatabaseAsync();
            }
        }

        [Test]
        public async Task TestFullPromotionFlowHappyPath()
        {
            // 1. Create a valid promo code using API
            var promoData = new
            {
                code = "SPRING25",
                discountType = "PERCENTAGE",
                discountValue = 25,
                category = "ELECTRONICS",
                maxUses = 100,
                validFrom = DateTime.UtcNow.AddDays(-1).ToString("o"),
                validUntil = DateTime.UtcNow.AddDays(1).ToString("o")
            };

            var createdPromo = await _apiClient.CreatePromotionAsync(promoData);
            Assert.IsNotNull(createdPromo);
            Assert.IsNotNull(createdPromo.PromotionId);

            // 2. Perform checkout using UI
            var checkoutPage = new CheckoutPage(Page, _uiBaseUrl);
            await checkoutPage.NavigateAsync();

            var originalPrice = await checkoutPage.GetOriginalPriceAsync();
            Assert.AreEqual(1000.00m, originalPrice);

            await checkoutPage.ApplyPromoCodeAsync("SPRING25");
            await checkoutPage.VerifyDiscountApplied(250.00m);

            var finalPrice = await checkoutPage.GetFinalPriceAsync();
            Assert.AreEqual(750.00m, finalPrice);

            var orderId = await checkoutPage.PlaceOrderAsync();
            Assert.IsFalse(string.IsNullOrWhiteSpace(orderId), "Expected placed order to return a valid order ID");

            // 3. Verify order and audit log records in database
            var order = _dbHelper.GetOrderById(orderId);
            Assert.IsNotNull(order, "Order should be present in the database");
            Assert.AreEqual("test@example.com", order.CustomerEmail);
            Assert.AreEqual(1000.00m, order.OriginalAmount);
            Assert.AreEqual(250.00m, order.DiscountAmount);
            Assert.AreEqual(750.00m, order.FinalAmount);
            Assert.AreEqual("SPRING25", order.PromotionCode);
            Assert.AreEqual("COMPLETED", order.Status);

            var auditLog = _dbHelper.GetAuditLogByOrderId(orderId);
            Assert.IsNotNull(auditLog, "Audit log record should be present in the database");
            Assert.AreEqual(createdPromo.PromotionId, auditLog.PromotionId);
            Assert.AreEqual(250.00m, auditLog.DiscountApplied);
        }

        [Test]
        public async Task TestInvalidPromoCode()
        {
            // 1. Perform checkout using UI
            var checkoutPage = new CheckoutPage(Page, _uiBaseUrl);
            await checkoutPage.NavigateAsync();

            var originalPrice = await checkoutPage.GetOriginalPriceAsync();
            Assert.AreEqual(1000.00m, originalPrice);

            await checkoutPage.ApplyPromoCodeAsync("INVALID_CODE_123");

            // 2. Verify UI displays error state
            var isError = await checkoutPage.IsErrorDisplayedAsync();
            Assert.IsTrue(isError, "UI should display error message");

            var errorMsg = await checkoutPage.GetErrorMessageAsync();
            Assert.IsTrue(errorMsg.Contains("Invalid") || errorMsg.Contains("not found"), 
                $"Expected invalid message but got: '{errorMsg}'");

            // 3. Verify no discount is applied
            var finalPrice = await checkoutPage.GetFinalPriceAsync();
            Assert.AreEqual(1000.00m, finalPrice);
        }

        [Test]
        public async Task TestExpiredPromoCode()
        {
            // 1. Create an expired promotion via API
            var promoData = new
            {
                code = "EXPIRED25",
                discountType = "PERCENTAGE",
                discountValue = 25,
                category = "ELECTRONICS",
                maxUses = 100,
                validFrom = DateTime.UtcNow.AddDays(-10).ToString("o"),
                validUntil = DateTime.UtcNow.AddDays(-5).ToString("o")
            };

            var createdPromo = await _apiClient.CreatePromotionAsync(promoData);
            Assert.IsNotNull(createdPromo);

            // 2. Perform checkout using UI
            var checkoutPage = new CheckoutPage(Page, _uiBaseUrl);
            await checkoutPage.NavigateAsync();

            await checkoutPage.ApplyPromoCodeAsync("EXPIRED25");

            // 3. Verify UI displays expired error message
            var isError = await checkoutPage.IsErrorDisplayedAsync();
            Assert.IsTrue(isError, "UI should display error message");

            var errorMsg = await checkoutPage.GetErrorMessageAsync();
            Assert.IsTrue(errorMsg.Contains("expired") || errorMsg.Contains("not yet valid"), 
                $"Expected expired message but got: '{errorMsg}'");

            // 4. Verify no discount is applied
            var finalPrice = await checkoutPage.GetFinalPriceAsync();
            Assert.AreEqual(1000.00m, finalPrice);
        }

        [Test]
        public async Task TestWrongCategoryPromo()
        {
            // 1. Create a promo code with category BOOKS via API
            var promoData = new
            {
                code = "BOOKS20",
                discountType = "PERCENTAGE",
                discountValue = 20,
                category = "BOOKS",
                maxUses = 100,
                validFrom = DateTime.UtcNow.AddDays(-1).ToString("o"),
                validUntil = DateTime.UtcNow.AddDays(1).ToString("o")
            };

            var createdPromo = await _apiClient.CreatePromotionAsync(promoData);
            Assert.IsNotNull(createdPromo);

            // 2. Perform checkout using UI (for an ELECTRONICS product)
            var checkoutPage = new CheckoutPage(Page, _uiBaseUrl);
            await checkoutPage.NavigateAsync();

            await checkoutPage.ApplyPromoCodeAsync("BOOKS20");

            // 3. Verify UI displays category mismatch error
            var isError = await checkoutPage.IsErrorDisplayedAsync();
            Assert.IsTrue(isError, "UI should display error message");

            var errorMsg = await checkoutPage.GetErrorMessageAsync();
            Assert.IsTrue(errorMsg.Contains("not valid for ELECTRONICS"), 
                $"Expected category mismatch error message but got: '{errorMsg}'");

            // 4. Verify no discount is applied
            var finalPrice = await checkoutPage.GetFinalPriceAsync();
            Assert.AreEqual(1000.00m, finalPrice);
        }
    }
}
