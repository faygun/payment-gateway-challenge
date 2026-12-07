using System.Diagnostics.Metrics;
using System.Net;
using System.Net.Http.Json;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

using Moq;
using Moq.Protected;

using PaymentGateway.Api.Bank;
using PaymentGateway.Api.Bank.Models;
using PaymentGateway.Api.Exceptions;
using PaymentGateway.Api.Observability;

using Xunit;

namespace PaymentGateway.Api.Tests.Bank;

public class BankClientTests : IDisposable
{
    private readonly Mock<HttpMessageHandler> _handlerMock;
    private readonly HttpClient _httpClient;
    private readonly BankClient _bankClient;
    private readonly ServiceProvider _serviceProvider;

    public BankClientTests()
    {
        _handlerMock = new Mock<HttpMessageHandler>();

        _httpClient = new HttpClient(_handlerMock.Object)
        {
            BaseAddress = new Uri("http://localhost:8080/")
        };

        _serviceProvider = new ServiceCollection()
            .AddMetrics()
            .BuildServiceProvider();

        var meterFactory = _serviceProvider
            .GetRequiredService<IMeterFactory>();

        var metrics = new PaymentMetrics(meterFactory);

        _bankClient = new BankClient(
            _httpClient,
            NullLogger<BankClient>.Instance,
            metrics);
    }

    private static BankPaymentRequest CreateValidRequest()
    {
        return new BankPaymentRequest
        {
            CardNumber = "2222405343248877",
            ExpiryDate = "12/2027",
            Currency = "GBP",
            Amount = 1000,
            Cvv = "123"
        };
    }

    [Theory]
    [InlineData(true, "AUTH-123")]
    [InlineData(false, null)]
    public async Task ProcessPaymentAsync_WithValidBankResponse_ReturnsResult(bool authorized, string? authorizationCode)
    {
        // Arrange
        _handlerMock
            .Protected()
            .Setup<Task<HttpResponseMessage>>(
                "SendAsync",
                ItExpr.IsAny<HttpRequestMessage>(),
                ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new
                {
                    authorized,
                    authorization_code = authorizationCode
                })
            });

        // Act
        var result = await _bankClient.ProcessPaymentAsync(
            CreateValidRequest());

        // Assert
        Assert.Equal(authorized, result.Authorized);
        Assert.Equal(authorizationCode, result.AuthorizationCode);
    }

    [Fact]
    public async Task ProcessPaymentAsync_WhenBankReturns503_ThrowsBankUnavailableException()
    {
        // Arrange
        _handlerMock
            .Protected()
            .Setup<Task<HttpResponseMessage>>(
                "SendAsync",
                ItExpr.IsAny<HttpRequestMessage>(),
                ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(
                new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));

        // Act & Assert
        await Assert.ThrowsAsync<BankUnavailableException>(
            () => _bankClient.ProcessPaymentAsync(CreateValidRequest()));
    }

    [Theory]
    [InlineData("invalid-json")]
    [InlineData("{}")]
    [InlineData("{\"authorized\":true}")]
    public async Task ProcessPaymentAsync_WithInvalidResponse_ThrowsInvalidBankResponseException(
    string json)
    {
        // Arrange
        _handlerMock
            .Protected()
            .Setup<Task<HttpResponseMessage>>(
                "SendAsync",
                ItExpr.IsAny<HttpRequestMessage>(),
                ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    json,
                    System.Text.Encoding.UTF8,
                    "application/json")
            });

        // Act & Assert
        await Assert.ThrowsAsync<InvalidBankResponseException>(
            () => _bankClient.ProcessPaymentAsync(CreateValidRequest()));
    }

    [Fact]
    public async Task ProcessPaymentAsync_WhenBankTimesOut_ThrowsBankTimeoutException()
    {
        // Arrange
        _handlerMock
            .Protected()
            .Setup<Task<HttpResponseMessage>>(
                "SendAsync",
                ItExpr.IsAny<HttpRequestMessage>(),
                ItExpr.IsAny<CancellationToken>())
            .ThrowsAsync(new TaskCanceledException());

        // Act & Assert
        await Assert.ThrowsAsync<BankTimeoutException>(
            () => _bankClient.ProcessPaymentAsync(CreateValidRequest()));
    }

    public void Dispose()
    {
        _httpClient.Dispose();
        _serviceProvider.Dispose();
    }
}