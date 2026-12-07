
using System.ComponentModel.DataAnnotations;
using System.Diagnostics;

using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

using PaymentGateway.Api.Models;

namespace PaymentGateway.Api.Exceptions
{
    public class GlobalExceptionHandler : IExceptionHandler
    {
        public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
        {
            var (statusCode, title) = exception switch
            {
                PaymentValidationException => (StatusCodes.Status400BadRequest, "Payment request rejected."),
                BankUnavailableException => (StatusCodes.Status503ServiceUnavailable, "Bank API is unavailable."),
                BankTimeoutException => (StatusCodes.Status504GatewayTimeout, "Bank API request timed out."),
                InvalidBankResponseException => (StatusCodes.Status502BadGateway, "Invalid Bank response."),
                _ => (StatusCodes.Status500InternalServerError, "An uxpected error occurred.")
            };

            ProblemDetails problemDetails;

            if (exception is PaymentValidationException validationException) { 
                
                problemDetails = new ValidationProblemDetails(validationException.Errors)
                {
                    Status = statusCode,
                    Title = "Payment request rejected."
                };

                problemDetails.Extensions["paymentStatus"] = PaymentStatus.Rejected.ToString();
                
            }
            else
            {
                problemDetails = new ProblemDetails
                {
                    Status = statusCode,
                    Title = title
                };
            }

            problemDetails.Extensions["traceId"] = Activity.Current?.Id ?? httpContext.TraceIdentifier;

            httpContext.Response.StatusCode = statusCode;

            await httpContext.Response.WriteAsJsonAsync(
                problemDetails, 
                type: problemDetails.GetType(), 
                options: null, 
                contentType: "application/problem+json", 
                cancellationToken: cancellationToken);

            return true;
        }
    }
}
