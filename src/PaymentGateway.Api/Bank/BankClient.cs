
using System.Diagnostics;
using System.Net;
using System.Text.Json;
using PaymentGateway.Api.Bank.Models;
using PaymentGateway.Api.Exceptions;
using PaymentGateway.Api.Observability;

namespace PaymentGateway.Api.Bank
{
    public class BankClient : IBankClient
    {
        private readonly HttpClient _httpClient;
        private readonly ILogger<BankClient> _logger;
        private readonly PaymentMetrics _metrics;
        public BankClient(HttpClient httpClient, ILogger<BankClient> logger, PaymentMetrics metrics)
        {
            _httpClient = httpClient;
            _logger = logger;
            _metrics = metrics;
        }
        public async Task<BankPaymentResponse> ProcessPaymentAsync(BankPaymentRequest request, CancellationToken cancellationToken = default)
        {
            var stopwatch = Stopwatch.StartNew();
            var outcome = "Failed";

            try
            {
                _logger.LogDebug("Sending payment request to the Bank API");

                using var response = await _httpClient.PostAsJsonAsync("payments", request, cancellationToken);

                _logger.LogInformation("Bank API returned HTTP status {httpStatus}.", (int)response.StatusCode);

                if (response.StatusCode == HttpStatusCode.ServiceUnavailable)
                {
                    throw new BankUnavailableException("Bank API returned a service unavailable response.");
                }

                if (response.StatusCode != HttpStatusCode.OK)
                {
                    throw new InvalidBankResponseException($"Bank API returned an unexpected status code : {response.StatusCode}.");
                }

                var result = await response.Content.ReadFromJsonAsync<BankPaymentResponse>(cancellationToken: cancellationToken);

                if (result == null || !result.Authorized.HasValue || (result.Authorized.GetValueOrDefault() && string.IsNullOrWhiteSpace(result.AuthorizationCode)))
                {
                    throw new InvalidBankResponseException("Bank API returned an invalid response.");
                }

                outcome = "Success";

                return result;
            }
            catch (HttpRequestException ex)
            {
                throw new BankUnavailableException("Bank API is unavailable.", ex);
            }
            catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
            {
                throw new BankTimeoutException("Bank API request timed out.", ex);
            }
            catch (JsonException ex)
            {
                throw new InvalidBankResponseException("Bank API returned invalid JSON.", ex);
            }
            finally
            {
                _metrics.RecordBankRequest(outcome, stopwatch.Elapsed.TotalMicroseconds);
            }
        }
    }
}
