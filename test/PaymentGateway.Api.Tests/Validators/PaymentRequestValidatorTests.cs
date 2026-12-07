using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using Moq;

using PaymentGateway.Api.Models.Requests;
using PaymentGateway.Api.Validation;

namespace PaymentGateway.Api.Tests.Validators
{
    public class PaymentRequestValidatorTests
    {
        private readonly PaymentRequestValidator _validator;

        public PaymentRequestValidatorTests()
        {
            var timeProviderMock = new Mock<TimeProvider>();

            timeProviderMock
                .Setup(x => x.GetUtcNow())
                .Returns(new DateTimeOffset(
                    2026, 6, 15, 12, 0, 0, TimeSpan.Zero));

            _validator = new PaymentRequestValidator(
                timeProviderMock.Object);
        }

        private static PostPaymentRequest CreateValidRequest(
            string? cardNumber = "2222405343248877",
            int expiryMonth = 12,
            int expiryYear = 2027,
            string? currency = "GBP",
            int amount = 1000,
            string? cvv = "123")
        {
            return new PostPaymentRequest
            {
                CardNumber = cardNumber!,
                ExpiryMonth = expiryMonth,
                ExpiryYear = expiryYear,
                Currency = currency!,
                Amount = amount,
                Cvv = cvv!
            };
        }

        [Fact]
        public void Validate_WithValidRequest_ReturnsNoErrors()
        {
            // Arrange
            var request = CreateValidRequest();

            // Act
            var result = _validator.Validate(request);

            // Assert
            Assert.Empty(result);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData(" ")]
        public void Validate_WithMissingCardNumber_ReturnsRequiredError(string? cardNumber)
        {
            // Arrange
            var request = CreateValidRequest(cardNumber: cardNumber);

            // Act
            var result = _validator.Validate(request);

            // Assert
            Assert.Single(result);

            Assert.Equal(
                "Card number is required.",
                Assert.Single(result[nameof(PostPaymentRequest.CardNumber)]));
        }

        [Theory]
        [InlineData(14)]
        [InlineData(19)]
        public void Validate_WithValidCardNumberLength_ReturnsNoErrors(int cardNumberLength)
        {
            var cardNumber = new string('1', cardNumberLength);
            var request = CreateValidRequest(cardNumber);

            var result = _validator.Validate(request);

            Assert.Empty(result);
        }

        [Theory]
        [InlineData(13)]
        [InlineData(20)]
        public void Validate_WithInvalidCardNumberLength_ReturnsError(int cardNumberLength)
        {
            var cardNumber = new string('1', cardNumberLength);
            var request = CreateValidRequest(cardNumber);

            var result = _validator.Validate(request);

            Assert.Single(result);

            Assert.Equal(
                "Card number must be between 14 and 19 digits.",
                Assert.Single(result[nameof(PostPaymentRequest.CardNumber)]));
        }

        [Theory]
        [InlineData("222240534324887A")]
        [InlineData("222240534324887 ")]
        [InlineData("222240534324887-")]
        [InlineData("222240534324887١")]
        public void Validate_WithNonNumericCardNumber_ReturnsError(string cardNumber)
        {
            // Arrange
            var request = CreateValidRequest(cardNumber: cardNumber);

            // Act
            var result = _validator.Validate(request);

            // Assert
            Assert.Single(result);

            Assert.Equal(
                "Card number must contain only digits.",
                Assert.Single(result[nameof(PostPaymentRequest.CardNumber)]));
        }

        [Theory]
        [InlineData(-1)]
        [InlineData(0)]
        [InlineData(13)]
        public void Validate_WithInvalidExpiryMonth_ReturnsError(int expiryMonth)
        {
            // Arrange
            var request = CreateValidRequest(expiryMonth: expiryMonth);

            // Act
            var result = _validator.Validate(request);

            // Assert
            Assert.Single(result);
            Assert.Equal(
                "Expiry month must be between 1 and 12.",
                Assert.Single(result[nameof(PostPaymentRequest.ExpiryMonth)]));
        }

        [Theory]
        [InlineData(1)]
        [InlineData(12)]
        public void Validate_WithValidExpiryMonth_ReturnsNoErrors(int expiryMonth)
        {
            // Arrange
            var request = CreateValidRequest(expiryMonth: expiryMonth);

            // Act
            var result = _validator.Validate(request);

            // Assert
            Assert.Empty(result);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(2025)]
        [InlineData(10000)]
        public void Validate_WithInvalidExpiryYear_ReturnsError(int expiryYear)
        {
            // Arrange
            var request = CreateValidRequest(expiryYear: expiryYear);

            // Act
            var result = _validator.Validate(request);

            // Assert
            Assert.Single(result);
            Assert.Equal(
                "Expiry year is invalid.",
                Assert.Single(result[nameof(PostPaymentRequest.ExpiryYear)]));
        }

        [Theory]
        [InlineData(1)]
        [InlineData(5)]
        public void Validate_WithExpiredCard_ReturnsError(int expiryMonth)
        {
            // Arrange
            var request = CreateValidRequest(
                expiryMonth: expiryMonth,
                expiryYear: 2026);

            // Act
            var result = _validator.Validate(request);

            // Assert
            Assert.Single(result);
            Assert.Equal(
                "Card has expired.",
                Assert.Single(result[nameof(PostPaymentRequest.ExpiryMonth)]));
        }

        [Theory]
        [InlineData(6, 2026)]
        [InlineData(7, 2026)]
        [InlineData(12, 2026)]
        [InlineData(1, 2027)]
        [InlineData(12, 9999)]
        public void Validate_WithValidExpiryDate_ReturnsNoErrors(int expiryMonth, int expiryYear)
        {
            // Arrange
            var request = CreateValidRequest(
                expiryMonth: expiryMonth,
                expiryYear: expiryYear);

            // Act
            var result = _validator.Validate(request);

            // Assert
            Assert.Empty(result);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData(" ")]
        public void Validate_WithMissingCurrency_ReturnsRequiredError(string? currency)
        {
            // Arrange
            var request = CreateValidRequest(currency: currency);

            // Act
            var result = _validator.Validate(request);

            // Assert
            Assert.Single(result);
            Assert.Equal(
                "Currency is required.",
                Assert.Single(result[nameof(PostPaymentRequest.Currency)]));
        }

        [Theory]
        [InlineData("TRY")]
        [InlineData("JPY")]
        [InlineData("GB")]
        [InlineData("GBPP")]
        [InlineData(" GBP")]
        public void Validate_WithUnsupportedCurrency_ReturnsError(string currency)
        {
            // Arrange
            var request = CreateValidRequest(currency: currency);

            // Act
            var result = _validator.Validate(request);

            // Assert
            Assert.Single(result);
            Assert.Single(result[nameof(PostPaymentRequest.Currency)]);
        }

        [Theory]
        [InlineData("GBP")]
        [InlineData("USD")]
        [InlineData("EUR")]
        [InlineData("gbp")]
        [InlineData("usd")]
        [InlineData("EuR")]
        public void Validate_WithSupportedCurrency_ReturnsNoErrors(string currency)
        {
            // Arrange
            var request = CreateValidRequest(currency: currency);

            // Act
            var result = _validator.Validate(request);

            // Assert
            Assert.Empty(result);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        [InlineData(int.MinValue)]
        public void Validate_WithInvalidAmount_ReturnsError(int amount)
        {
            // Arrange
            var request = CreateValidRequest(amount: amount);

            // Act
            var result = _validator.Validate(request);

            // Assert
            Assert.Single(result);
            Assert.Equal(
                "Amount must be greater than zero.",
                Assert.Single(result[nameof(PostPaymentRequest.Amount)]));
        }

        [Theory]
        [InlineData(1)]
        [InlineData(1000)]
        [InlineData(int.MaxValue)]
        public void Validate_WithValidAmount_ReturnsNoErrors(int amount)
        {
            // Arrange
            var request = CreateValidRequest(amount: amount);

            // Act
            var result = _validator.Validate(request);

            // Assert
            Assert.Empty(result);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData(" ")]
        public void Validate_WithMissingCvv_ReturnsRequiredError(string? cvv)
        {
            // Arrange
            var request = CreateValidRequest(cvv: cvv);

            // Act
            var result = _validator.Validate(request);

            // Assert
            Assert.Single(result);
            Assert.Equal(
                "CVV is required.",
                Assert.Single(result[nameof(PostPaymentRequest.Cvv)]));
        }

        [Theory]
        [InlineData("12")]
        [InlineData("12345")]
        public void Validate_WithInvalidCvvLength_ReturnsError(string cvv)
        {
            // Arrange
            var request = CreateValidRequest(cvv: cvv);

            // Act
            var result = _validator.Validate(request);

            // Assert
            Assert.Single(result);
            Assert.Equal(
                "CVV must be between 3 and 4 digits.",
                Assert.Single(result[nameof(PostPaymentRequest.Cvv)]));
        }

        [Theory]
        [InlineData("12A")]
        [InlineData("12 ")]
        [InlineData("12-")]
        [InlineData("12١")]
        public void Validate_WithNonNumericCvv_ReturnsError(string cvv)
        {
            // Arrange
            var request = CreateValidRequest(cvv: cvv);

            // Act
            var result = _validator.Validate(request);

            // Assert
            Assert.Single(result);
            Assert.Equal(
                "CVV must contain only digits.",
                Assert.Single(result[nameof(PostPaymentRequest.Cvv)]));
        }

        [Theory]
        [InlineData("123")]
        [InlineData("1234")]
        [InlineData("012")]
        [InlineData("000")]
        public void Validate_WithValidCvv_ReturnsNoErrors(string cvv)
        {
            // Arrange
            var request = CreateValidRequest(cvv: cvv);

            // Act
            var result = _validator.Validate(request);

            // Assert
            Assert.Empty(result);
        }

        [Fact]
        public void Validate_WithMultipleInvalidFields_ReturnsAllErrors()
        {
            // Arrange
            var request = CreateValidRequest(
                cardNumber: "",
                expiryMonth: 13,
                currency: "TRY",
                amount: 0,
                cvv: "");

            // Act
            var result = _validator.Validate(request);

            // Assert
            Assert.Equal(5, result.Count);

            Assert.Contains(nameof(PostPaymentRequest.CardNumber), result.Keys);
            Assert.Contains(nameof(PostPaymentRequest.ExpiryMonth), result.Keys);
            Assert.Contains(nameof(PostPaymentRequest.Currency), result.Keys);
            Assert.Contains(nameof(PostPaymentRequest.Amount), result.Keys);
            Assert.Contains(nameof(PostPaymentRequest.Cvv), result.Keys);
        }
    }
}
