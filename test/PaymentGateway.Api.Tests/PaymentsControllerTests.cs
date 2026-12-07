using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.VisualStudio.TestPlatform.TestHost;

using Moq;

using PaymentGateway.Api.Bank;
using PaymentGateway.Api.Bank.Models;
using PaymentGateway.Api.Controllers;
using PaymentGateway.Api.Exceptions;
using PaymentGateway.Api.Models;
using PaymentGateway.Api.Models.Domain;
using PaymentGateway.Api.Models.Requests;
using PaymentGateway.Api.Models.Responses;

using Xunit;

namespace PaymentGateway.Api.Tests;

public class PaymentsControllerTests : IClassFixture<WebApplicationFactory<PaymentsController>>,IDisposable
{
    private readonly WebApplicationFactory<PaymentsController> _factory;
    private readonly Mock<IBankClient> _bankClientMock;
    private readonly HttpClient _client;

    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web)
        {
            Converters = { new JsonStringEnumConverter() }
        };

    public PaymentsControllerTests(WebApplicationFactory<PaymentsController> factory)
    {
        _bankClientMock = new Mock<IBankClient>();

        _factory = factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IBankClient>();

                services.AddSingleton<IBankClient>(
                    _bankClientMock.Object);
            });
        });

        _client = _factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost")
            });
    }

    private static PostPaymentRequest CreateValidRequest(
        string cardNumber = "2222405343248877")
    {
        return new PostPaymentRequest
        {
            CardNumber = cardNumber,
            ExpiryMonth = 12,
            ExpiryYear = DateTime.UtcNow.Year + 1,
            Currency = "GBP",
            Amount = 1000,
            Cvv = "123"
        };
    }

    [Theory]
    [InlineData(true, PaymentStatus.Authorized)]
    [InlineData(false, PaymentStatus.Declined)]
    public async Task PostPayment_WithValidRequest_ProcessesAndStoresPayment(
        bool authorized, PaymentStatus expectedStatus)
    {
        // Arrange
        var request = CreateValidRequest();

        _bankClientMock
            .Setup(x => x.ProcessPaymentAsync(
                It.IsAny<BankPaymentRequest>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new BankPaymentResponse
            {
                Authorized = authorized,
                AuthorizationCode = authorized ? "AUTH-123" : null
            });

        // Act
        var response = await _client.PostAsJsonAsync(
            "/api/Payments", request);

        // Assert
        Assert.True(response.IsSuccessStatusCode);

        var payment = await response.Content
            .ReadFromJsonAsync<PaymentResponse>(JsonOptions);

        Assert.NotNull(payment);
        Assert.NotEqual(Guid.Empty, payment!.Id);
        Assert.Equal(expectedStatus, payment.Status);
        Assert.Equal(request.Amount, payment.Amount);
        Assert.Equal(request.Currency, payment.Currency);
        Assert.Equal("8877", payment.CardNumberLastFour);

        // Retrieve the persisted payment
        var getResponse = await _client.GetAsync(
            $"/api/Payments/{payment.Id}");

        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);

        var storedPayment = await getResponse.Content
            .ReadFromJsonAsync<PaymentResponse>(JsonOptions);

        Assert.NotNull(storedPayment);
        Assert.Equal(payment.Id, storedPayment!.Id);
        Assert.Equal(payment.Status, storedPayment.Status);
        Assert.Equal(payment.Amount, storedPayment.Amount);
        Assert.Equal(payment.Currency, storedPayment.Currency);
        Assert.Equal(payment.CardNumberLastFour,
            storedPayment.CardNumberLastFour);
    }

    [Fact]
    public async Task PostPayment_WithInvalidRequest_ReturnsBadRequest()
    {
        // Arrange
        var request = CreateValidRequest(cardNumber: "123");

        // Act
        var response = await _client.PostAsJsonAsync(
            "/api/Payments", request);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        _bankClientMock.Verify(x => x.ProcessPaymentAsync(
            It.IsAny<BankPaymentRequest>(),
            It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task GetPayment_WhenPaymentDoesNotExist_ReturnsNotFound()
    {
        // Act
        var response = await _client.GetAsync(
            $"/api/Payments/{Guid.NewGuid()}");

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task PostPayment_WhenBankIsUnavailable_ReturnsServiceUnavailable()
    {
        // Arrange
        _bankClientMock
            .Setup(x => x.ProcessPaymentAsync(
                It.IsAny<BankPaymentRequest>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new BankUnavailableException(
                "Bank unavailable."));

        // Act
        var response = await _client.PostAsJsonAsync(
            "/api/Payments", CreateValidRequest());

        // Assert
        Assert.Equal(
            HttpStatusCode.ServiceUnavailable,
            response.StatusCode);
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }
}