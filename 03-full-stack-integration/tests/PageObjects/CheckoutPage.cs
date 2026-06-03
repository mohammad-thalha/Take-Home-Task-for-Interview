using Microsoft.Playwright;
using System;
using System.Threading.Tasks;

namespace EcommerceTests.PageObjects
{
    public class CheckoutPage
    {
        private readonly IPage _page;
        private readonly string _baseUrl;

        private ILocator PromoCodeInput => _page.Locator("#promo-code");
        private ILocator ApplyPromoButton => _page.Locator("#apply-promo");
        private ILocator OriginalPrice => _page.Locator(".original-price");
        private ILocator DiscountAmount => _page.Locator(".discount-amount");
        private ILocator FinalPrice => _page.Locator(".final-price");
        private ILocator PlaceOrderButton => _page.Locator("#place-order");
        private ILocator OrderNumber => _page.Locator(".order-number");
        private ILocator SuccessMessage => _page.Locator(".success-message");
        private ILocator ErrorMessage => _page.Locator(".error-message");

        public CheckoutPage(IPage page) : this(page, "http://localhost:8080")
        {
        }

        public CheckoutPage(IPage page, string baseUrl)
        {
            _page = page;
            _baseUrl = baseUrl;
        }

        public async Task NavigateAsync()
        {
            await _page.GotoAsync(_baseUrl);
        }

        public async Task ApplyPromoCodeAsync(string code)
        {
            await PromoCodeInput.FillAsync(code);
            await ApplyPromoButton.ClickAsync();
        }

        public async Task<decimal> GetOriginalPriceAsync()
        {
            var text = await OriginalPrice.TextContentAsync();
            return decimal.Parse(text.Replace("$", "").Replace(",", "").Trim());
        }

        public async Task<decimal> GetDiscountAmountAsync()
        {
            var text = await DiscountAmount.TextContentAsync();
            return decimal.Parse(text.Replace("-", "").Replace("$", "").Replace(",", "").Trim());
        }

        public async Task<decimal> GetFinalPriceAsync()
        {
            var text = await FinalPrice.TextContentAsync();
            return decimal.Parse(text.Replace("$", "").Replace(",", "").Trim());
        }

        public async Task VerifyDiscountApplied(decimal expectedDiscount)
        {
            // Use Assertions.Expect to auto-wait/retry until the correct text is shown in the UI
            await Assertions.Expect(DiscountAmount).ToHaveTextAsync($"-${expectedDiscount:N2}");
        }

        public async Task<string> PlaceOrderAsync()
        {
            await PlaceOrderButton.ClickAsync();
            await OrderNumber.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
            var orderId = await OrderNumber.TextContentAsync();
            return orderId.Trim();
        }

        public async Task<bool> IsErrorDisplayedAsync()
        {
            try
            {
                // Wait up to 5 seconds for the error element to become visible, handling network latency
                await ErrorMessage.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = 5000 });
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public async Task<string> GetErrorMessageAsync()
        {
            return await ErrorMessage.TextContentAsync();
        }
    }
}
