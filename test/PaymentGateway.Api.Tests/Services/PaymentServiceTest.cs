using Microsoft.Extensions.Logging.Abstractions;

using Moq;

using PaymentGateway.Api.Bank;
using PaymentGateway.Api.Bank.Models;
using PaymentGateway.Api.Exceptions;
using PaymentGateway.Api.Models;
using PaymentGateway.Api.Models.Domain;
using PaymentGateway.Api.Models.Requests;
using PaymentGateway.Api.Observability;
using PaymentGateway.Api.Services;
using PaymentGateway.Api.Validation;
using System.Diagnostics.Metrics;
using Microsoft.Extensions.DependencyInjection;

using Xunit;

namespace PaymentGateway.Api.Tests.Services;

public class PaymentServiceTests : IDisposable
{
    private readonly Mock<IPaymentRepository> _repositoryMock;
    private readonly Mock<IBankClient> _bankClientMock;
    private readonly ServiceProvider _serviceProvider;
    private readonly PaymentService _service;

    private static readonly DateTimeOffset FixedTime =
        new(2026, 6, 15, 12, 0, 0, TimeSpan.Zero);

    private static PostPaymentRequest CreateValidRequest(string currency = "GBP", int expiryMonth = 12)
    {
        return new PostPaymentRequest
        {
            CardNumber = "2222405343248877",
            ExpiryMonth = expiryMonth,
            ExpiryYear = 2027,
            Currency = currency,
            Amount = 1000,
            Cvv = "123"
        };
    }

    public PaymentServiceTests()
    {
        _repositoryMock = new Mock<IPaymentRepository>();
        _bankClientMock = new Mock<IBankClient>();
        var timeProviderMock = new Mock<TimeProvider>();

        timeProviderMock
            .Setup(x => x.GetUtcNow())
            .Returns(FixedTime);

        var validator = new PaymentRequestValidator(
            timeProviderMock.Object);

        _serviceProvider = new ServiceCollection().AddMetrics().BuildServiceProvider();

        var meterFactory = _serviceProvider
            .GetRequiredService<IMeterFactory>();

        var metrics = new PaymentMetrics(meterFactory);

        _service = new PaymentService(
            _repositoryMock.Object,
            _bankClientMock.Object,
            validator,
            timeProviderMock.Object,
            NullLogger<PaymentService>.Instance,
            metrics);
    }

    [Fact]
    public async Task ProcessPaymentAsync_WhenBankAuthorizes_ReturnsAuthorizedPayment()
    {
        // Arrange
        var request = CreateValidRequest();

        _bankClientMock
            .Setup(x => x.ProcessPaymentAsync(
                It.IsAny<BankPaymentRequest>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new BankPaymentResponse
            {
                Authorized = true,
                AuthorizationCode = "AUTH-123"
            });

        _repositoryMock
            .Setup(x => x.AddAsync(
                It.IsAny<Payment>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        // Act
        var result = await _service.ProcessPaymentAsync(request);

        // Assert
        Assert.NotNull(result);
        Assert.NotEqual(Guid.Empty, result.Id);
        Assert.Equal(PaymentStatus.Authorized, result.Status);
        Assert.Equal(request.Amount, result.Amount);
        Assert.Equal(request.Currency, result.Currency);
        Assert.Equal("8877", result.CardNumberLastFour);
        Assert.Equal(request.ExpiryMonth, result.ExpiryMonth);
        Assert.Equal(request.ExpiryYear, result.ExpiryYear);

        _bankClientMock.Verify(x => x.ProcessPaymentAsync(
            It.IsAny<BankPaymentRequest>(),
            It.IsAny<CancellationToken>()),
            Times.Once);

        _repositoryMock.Verify(x => x.AddAsync(
            It.IsAny<Payment>(),
            CancellationToken.None),
            Times.Once);
    }

    [Fact]
    public async Task ProcessPaymentAsync_WhenBankDeclines_ReturnsDeclinedPayment()
    {
        // Arrange
        var request = CreateValidRequest();

        _bankClientMock
            .Setup(x => x.ProcessPaymentAsync(
                It.IsAny<BankPaymentRequest>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new BankPaymentResponse
            {
                Authorized = false
            });

        _repositoryMock
            .Setup(x => x.AddAsync(
                It.IsAny<Payment>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        // Act
        var result = await _service.ProcessPaymentAsync(request);

        // Assert
        Assert.NotNull(result);
        Assert.NotEqual(Guid.Empty, result.Id);
        Assert.Equal(PaymentStatus.Declined, result.Status);

        _bankClientMock.Verify(x => x.ProcessPaymentAsync(
            It.IsAny<BankPaymentRequest>(),
            It.IsAny<CancellationToken>()),
            Times.Once);

        _repositoryMock.Verify(x => x.AddAsync(
            It.Is<Payment>(p =>
                p.Id == result.Id &&
                p.Status == PaymentStatus.Declined),
            CancellationToken.None),
            Times.Once);
    }

    [Fact]
    public async Task ProcessPaymentAsync_WithInvalidRequest_ThrowsValidationException()
    {
        // Arrange
        var request = new PostPaymentRequest
        {
            CardNumber = "123",
            ExpiryMonth = 12,
            ExpiryYear = 2027,
            Currency = "GBP",
            Amount = 1000,
            Cvv = "123"
        };

        // Act
        await Assert.ThrowsAsync<PaymentValidationException>(
            () => _service.ProcessPaymentAsync(request));

        // Assert
        _bankClientMock.Verify(x => x.ProcessPaymentAsync(
            It.IsAny<BankPaymentRequest>(),
            It.IsAny<CancellationToken>()),
            Times.Never);

        _repositoryMock.Verify(x => x.AddAsync(
            It.IsAny<Payment>(),
            It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task ProcessPaymentAsync_WithValidRequest_SendsCorrectBankRequest()
    {
        // Arrange
        var request = CreateValidRequest(
            currency: "gbp",
            expiryMonth: 4);

        _bankClientMock
            .Setup(x => x.ProcessPaymentAsync(
                It.IsAny<BankPaymentRequest>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new BankPaymentResponse
            {
                Authorized = true,
                AuthorizationCode = "AUTH-123"
            });

        _repositoryMock
            .Setup(x => x.AddAsync(
                It.IsAny<Payment>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        // Act
        var result = await _service.ProcessPaymentAsync(request);

        // Assert
        _bankClientMock.Verify(x => x.ProcessPaymentAsync(
            It.Is<BankPaymentRequest>(r =>
                r.CardNumber == request.CardNumber &&
                r.Amount == request.Amount &&
                r.Currency == "GBP" &&
                r.Cvv == request.Cvv &&
                r.ExpiryDate == "04/2027"),
            It.IsAny<CancellationToken>()),
            Times.Once);

        Assert.Equal("GBP", result.Currency);
    }

    [Fact]
    public async Task ProcessPaymentAsync_WhenBankAuthorizes_PersistsCorrectPayment()
    {
        // Arrange
        var request = CreateValidRequest(currency: "gbp");
        const string authorizationCode = "AUTH-123";

        _bankClientMock
            .Setup(x => x.ProcessPaymentAsync(
                It.IsAny<BankPaymentRequest>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new BankPaymentResponse
            {
                Authorized = true,
                AuthorizationCode = authorizationCode
            });

        _repositoryMock
            .Setup(x => x.AddAsync(
                It.IsAny<Payment>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        // Act
        var result = await _service.ProcessPaymentAsync(request);

        // Assert
        _repositoryMock.Verify(x => x.AddAsync(
            It.Is<Payment>(p =>
                p.Id != Guid.Empty &&
                p.Id == result.Id &&
                p.Amount == request.Amount &&
                p.Currency == "GBP" &&
                p.CardNumberLastFour == "8877" &&
                p.ExpiryMonth == request.ExpiryMonth &&
                p.ExpiryYear == request.ExpiryYear &&
                p.AuthorizationCode == authorizationCode &&
                p.Status == PaymentStatus.Authorized &&
                p.CreatedAtUTC == FixedTime),
            CancellationToken.None),
            Times.Once);
    }

    public static IEnumerable<object[]> BankExceptions =>
     new List<object[]>
     {
        new object[]
        {
            new BankUnavailableException("Bank unavailable.")
        },
        new object[]
        {
            new BankTimeoutException(
                "Bank timed out.", new TimeoutException())
        },
        new object[]
        {
            new InvalidBankResponseException("Invalid bank response.")
        }
     };

    [Theory]
    [MemberData(nameof(BankExceptions))]
    public async Task ProcessPaymentAsync_WhenBankFails_ThrowsExceptionWithoutPersisting(Exception exception)
    {
        // Arrange
        var request = CreateValidRequest();

        _bankClientMock
            .Setup(x => x.ProcessPaymentAsync(
                It.IsAny<BankPaymentRequest>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(exception);

        // Act
        var result = await Assert.ThrowsAsync(
            exception.GetType(),
            () => _service.ProcessPaymentAsync(request));

        // Assert
        Assert.Same(exception, result);

        _bankClientMock.Verify(x => x.ProcessPaymentAsync(
            It.IsAny<BankPaymentRequest>(),
            It.IsAny<CancellationToken>()),
            Times.Once);

        _repositoryMock.Verify(x => x.AddAsync(
            It.IsAny<Payment>(),
            It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task ProcessPaymentAsync_WithCancellationToken_ForwardsTokenToBank()
    {
        // Arrange
        var request = CreateValidRequest();

        using var cts = new CancellationTokenSource();

        _bankClientMock
            .Setup(x => x.ProcessPaymentAsync(
                It.IsAny<BankPaymentRequest>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new BankPaymentResponse
            {
                Authorized = true,
                AuthorizationCode = "AUTH-123"
            });

        _repositoryMock
            .Setup(x => x.AddAsync(
                It.IsAny<Payment>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        // Act
        await _service.ProcessPaymentAsync(request, cts.Token);

        // Assert
        _bankClientMock.Verify(x => x.ProcessPaymentAsync(
            It.IsAny<BankPaymentRequest>(),
            cts.Token),
            Times.Once);

        _repositoryMock.Verify(x => x.AddAsync(
            It.IsAny<Payment>(),
            CancellationToken.None),
            Times.Once);
    }

    [Fact]
    public async Task ProcessPaymentAsync_WhenBankRequestIsCancelled_DoesNotPersist()
    {
        // Arrange
        var request = CreateValidRequest();

        using var cts = new CancellationTokenSource();
        cts.Cancel();

        _bankClientMock
            .Setup(x => x.ProcessPaymentAsync(
                It.IsAny<BankPaymentRequest>(),
                cts.Token))
            .Returns(Task.FromCanceled<BankPaymentResponse>(
                cts.Token));

        // Act
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _service.ProcessPaymentAsync(request, cts.Token));

        // Assert
        _repositoryMock.Verify(x => x.AddAsync(
            It.IsAny<Payment>(),
            It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task ProcessPaymentAsync_WhenCancelledAfterAuthorization_StillPersistsPayment()
    {
        // Arrange
        var request = CreateValidRequest();

        using var cts = new CancellationTokenSource();

        _bankClientMock
            .Setup(x => x.ProcessPaymentAsync(
                It.IsAny<BankPaymentRequest>(),
                cts.Token))
            .ReturnsAsync(() =>
            {
                cts.Cancel();

                return new BankPaymentResponse
                {
                    Authorized = true,
                    AuthorizationCode = "AUTH-123"
                };
            });

        _repositoryMock
            .Setup(x => x.AddAsync(
                It.IsAny<Payment>(),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        // Act
        var result = await _service.ProcessPaymentAsync(
            request, cts.Token);

        // Assert
        Assert.True(cts.IsCancellationRequested);
        Assert.Equal(PaymentStatus.Authorized, result.Status);

        _repositoryMock.Verify(x => x.AddAsync(
            It.Is<Payment>(p =>
                p.Id == result.Id &&
                p.Status == PaymentStatus.Authorized),
            CancellationToken.None),
            Times.Once);
    }

    [Fact]
    public async Task GetPaymentAsync_WhenPaymentExists_ReturnsPaymentResponse()
    {
        // Arrange
        var payment = CreatePayment();

        _repositoryMock
            .Setup(x => x.GetByIdAsync(
                payment.Id,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(payment);

        // Act
        var result = await _service.GetPaymentAsync(payment.Id);

        // Assert
        Assert.NotNull(result);
        Assert.Equal(payment.Id, result!.Id);
        Assert.Equal(payment.Amount, result.Amount);
        Assert.Equal(payment.Currency, result.Currency);
        Assert.Equal(payment.Status, result.Status);
        Assert.Equal(payment.CardNumberLastFour, result.CardNumberLastFour);
        Assert.Equal(payment.ExpiryMonth, result.ExpiryMonth);
        Assert.Equal(payment.ExpiryYear, result.ExpiryYear);

        _repositoryMock.Verify(x => x.GetByIdAsync(
            payment.Id,
            It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task GetPaymentAsync_WhenPaymentDoesNotExist_ReturnsNull()
    {
        // Arrange
        var paymentId = Guid.NewGuid();

        _repositoryMock
            .Setup(x => x.GetByIdAsync(
                paymentId,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((Payment?)null);

        // Act
        var result = await _service.GetPaymentAsync(paymentId);

        // Assert
        Assert.Null(result);

        _repositoryMock.Verify(x => x.GetByIdAsync(
            paymentId,
            It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task GetPaymentsAsync_WhenPaymentsExist_ReturnsAllPayments()
    {
        // Arrange
        var firstPayment = CreatePayment();
        var secondPayment = CreatePayment();

        var payments = new List<Payment>
    {
        firstPayment,
        secondPayment
    };

        _repositoryMock
            .Setup(x => x.GetAllAsync(
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(payments);

        // Act
        var result = await _service.GetPaymentsAsync();

        // Assert
        Assert.Equal(2, result.Count);

        Assert.Contains(result, p => p.Id == firstPayment.Id);
        Assert.Contains(result, p => p.Id == secondPayment.Id);

        _repositoryMock.Verify(x => x.GetAllAsync(
            It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task GetPaymentsAsync_WhenNoPaymentsExist_ReturnsEmptyList()
    {
        // Arrange
        _repositoryMock
            .Setup(x => x.GetAllAsync(
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Payment>());

        // Act
        var result = await _service.GetPaymentsAsync();

        // Assert
        Assert.Empty(result);

        _repositoryMock.Verify(x => x.GetAllAsync(
            It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task GetPaymentAsync_WithCancellationToken_ForwardsTokenToRepository()
    {
        // Arrange
        var payment = CreatePayment();

        using var cts = new CancellationTokenSource();

        _repositoryMock
            .Setup(x => x.GetByIdAsync(payment.Id, cts.Token))
            .ReturnsAsync(payment);

        // Act
        await _service.GetPaymentAsync(payment.Id, cts.Token);

        // Assert
        _repositoryMock.Verify(x => x.GetByIdAsync(
            payment.Id, cts.Token),
            Times.Once);
    }

    [Fact]
    public async Task GetPaymentsAsync_WithCancellationToken_ForwardsTokenToRepository()
    {
        // Arrange
        using var cts = new CancellationTokenSource();

        _repositoryMock
            .Setup(x => x.GetAllAsync(cts.Token))
            .ReturnsAsync(new List<Payment>());

        // Act
        await _service.GetPaymentsAsync(cts.Token);

        // Assert
        _repositoryMock.Verify(x => x.GetAllAsync(cts.Token),
            Times.Once);
    }

    private static Payment CreatePayment()
    {
        return new Payment
        {
            Id = Guid.NewGuid(),
            Amount = 1000,
            Currency = "GBP",
            CardNumberLastFour = "8877",
            ExpiryMonth = 12,
            ExpiryYear = 2027,
            AuthorizationCode = "AUTH-123",
            Status = PaymentStatus.Authorized,
            CreatedAtUTC = FixedTime
        };
    }

    public void Dispose()
    {
        _serviceProvider.Dispose();
    }
}