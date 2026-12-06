
using System.Net;
using System.Text.Json;

using PaymentGateway.Api.Bank.Exceptions;
using PaymentGateway.Api.Bank.Models;

namespace PaymentGateway.Api.Bank
{
    public class BankClient : IBankClient
    {
        private readonly HttpClient _httpClient;
        public BankClient(HttpClient httpClient)
        {
            _httpClient = httpClient;
        }
        public async Task<BankPaymentResponse> ProcessPaymentAsync(BankPaymentRequest request, CancellationToken cancellationToken = default)
        {
            try
            {
                using var response = await _httpClient.PostAsJsonAsync("payments", request, cancellationToken);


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
        }
    }
}
