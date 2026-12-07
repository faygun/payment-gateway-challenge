# Payment Gateway

A REST API built with .NET 8 for the Checkout.com engineering assessment. The application allows merchants to process card payments through a simulated acquiring bank and retrieve previously processed payments.

## Getting Started

### Prerequisites

- Docker and Docker Compose
- .NET 8 SDK (for local development and testing)

### Running with Docker

Run the following command from the solution root:

```bash
docker compose up --build -d
```

The following endpoints will be available:

| Service | URL |
|---|---|
| Swagger UI | http://localhost:5000/swagger |
| Payment API | http://localhost:5000/api/payments |
| Health Check | http://localhost:5000/health |
| Bank Simulator | http://localhost:8080/payments |

To stop the application:

```bash
docker compose down
```

### Running Locally

Start the bank simulator:

```bash
docker compose up -d bank_simulator
```

Run the API:

```bash
dotnet run --project src/PaymentGateway.Api
```

The bank API URL and timeout can be configured in `appsettings.json` or overridden using environment variables.

## API Endpoints

| Method | Endpoint | Description |
|---|---|---|
| POST | `/api/payments` | Process a payment |
| GET | `/api/payments/{id}` | Retrieve a payment by ID |
| GET | `/api/payments` | Retrieve all payments |
| GET | `/health` | Check application health |

### Process a Payment

`POST /api/payments`

Example request:

```json
{
  "cardNumber": "2222405343248877",
  "expiryMonth": 12,
  "expiryYear": 2030,
  "currency": "GBP",
  "amount": 1000,
  "cvv": "123"
}
```

Example response — `200 OK`:

```json
{
  "id": "c9d431eb-12f9-4fd7-a3a7-3a94aaed4621",
  "status": "Authorized",
  "cardNumberLastFour": "8877",
  "expiryMonth": 12,
  "expiryYear": 2030,
  "currency": "GBP",
  "amount": 1000
}
```

Both authorized and declined payments are stored and can be retrieved using their payment ID.

Invalid payment requests are rejected without calling the acquiring bank.

### Retrieve a Payment

`GET /api/payments/{id}`

Returns the details of a previously processed payment. If the payment does not exist, the API returns `404 Not Found`.

## Architecture

The application is divided into components with clear responsibilities.

```text
PaymentsController
        |
   PaymentService
        |
        |-- PaymentRequestValidator
        |-- IBankClient
        |       └── Acquiring Bank
        |
        └-- IPaymentRepository
                └── In-memory Storage
```

| Component | Responsibility |
|---|---|
| PaymentsController | Handles HTTP requests and responses |
| PaymentService | Manages the payment processing flow |
| PaymentRequestValidator | Validates payment requests |
| BankClient | Handles communication with the acquiring bank |
| PaymentRepository | Stores and retrieves payments |
| GlobalExceptionHandler | Handles exceptions and generates error responses |

Dependency injection is used to manage dependencies and support unit testing.

## Design Decisions

### Storage and Thread Safety

Payments are stored in a singleton in-memory repository using `ConcurrentDictionary`.

This provides thread-safe access across multiple requests. Payment entities use init-only properties to prevent accidental changes after creation.

### Validation

A custom validator is used to keep the validation rules simple and avoid unnecessary external dependencies.

Framework-level validation and payment business validation are handled separately. Business validation is performed before making any request to the acquiring bank.

### Bank Integration

A typed `HttpClient` is used to communicate with the acquiring bank. Its base URL and timeout are configurable, and configuration is validated at application startup.

Bank responses are validated before being processed. Missing or invalid authorization information is treated as an integration failure rather than a declined payment.

Automatic retries are not implemented because a failed or timed-out request does not guarantee that the bank has not processed the payment. Retrying could result in duplicate authorizations.

Once a valid bank response is received, the payment is stored even if the merchant cancels the original request.

### Security

Full card numbers and CVV values are not stored in the repository or included in API responses.

Sensitive payment information and raw request bodies are not intentionally logged.

## Validation Rules and Assumptions

| Field | Rule |
|---|---|
| Card number | 14–19 ASCII digits |
| Expiry month | Between 1 and 12 |
| Expiry year | The card must not be expired |
| Currency | GBP, USD or EUR |
| Amount | Positive integer in minor currency units |
| CVV | 3–4 ASCII digits |

Additional assumptions:

- Cards remain valid until the end of their expiry month.
- Expiry validation uses UTC.
- The maximum expiry year is 9999.
- Currency codes are accepted case-insensitively and converted to uppercase before processing.
- Amounts must be greater than zero. For example, 1000 GBP represents £10.00.
- Luhn validation is not included, as it is not required by the assessment.
- Rejected requests are not stored.

## Error Handling

Exceptions are handled centrally using the built-in .NET exception handling mechanism.

The API uses `ProblemDetails` and `ValidationProblemDetails` to provide structured error responses.

| HTTP Status | Description |
|---|---|
| 200 OK | Payment authorized or declined |
| 400 Bad Request | Invalid request |
| 404 Not Found | Payment does not exist |
| 502 Bad Gateway | Invalid or unexpected bank response |
| 503 Service Unavailable | Acquiring bank is unavailable |
| 504 Gateway Timeout | Acquiring bank request timed out |
| 500 Internal Server Error | Unexpected application error |

Example business validation response:

```json
{
  "title": "Payment request rejected.",
  "status": 400,
  "paymentStatus": "Rejected",
  "errors": {
    "Amount": [
      "Amount must be greater than zero."
    ]
  },
  "traceId": "00-..."
}
```

Malformed requests and model binding errors use the standard ASP.NET Core validation response.

Internal exception details are not returned to merchants.

## Testing

The solution includes automated unit and integration tests using xUnit.

The main areas covered by the tests are:

- Payment request validation and boundary conditions.
- Repository operations and duplicate payment handling.
- Bank integration and failure scenarios.
- Payment processing and retrieval.
- API responses and exception handling.

Run the tests from the solution root:

```bash
dotnet test
```

### Bank Simulator

The bank simulator returns different responses based on the last digit of the card number.

| Last digit | Expected outcome |
|---|---|
| 1, 3, 5, 7, 9 | Authorized |
| 2, 4, 6, 8 | Declined |
| 0 | Bank unavailable |

These values can be used to test different payment scenarios through Swagger.

## Observability

The application uses built-in .NET tools for logging, metrics and tracing.

### Logging

Structured logging is implemented using `ILogger`. Payment outcomes, validation failures and bank communication events are logged without including sensitive payment information.

Logs from the Docker container can be viewed using:

```bash
docker compose logs -f payment-gateway
```

### Metrics

Custom metrics are implemented using `System.Diagnostics.Metrics` to monitor payment outcomes and bank communication.

The metrics can be monitored locally using `dotnet-counters`.

```bash
dotnet tool install --global dotnet-counters
dotnet-counters ps
dotnet-counters monitor --process-id <PID> --counters PaymentGateway
```

### Tracing

Custom tracing is implemented using `ActivitySource` to provide additional information about payment processing operations.

Trace IDs are included in error responses to support troubleshooting.

### Health Check

The `/health` endpoint provides a basic application liveness check. It does not check the availability of the acquiring bank.

## Future Improvements

For a production payment gateway, the following improvements could be considered:

- Database integration for persistent payment storage.
- Idempotency keys to prevent duplicate payments.
- Reconciliation for unknown payment outcomes.
- Merchant authentication and authorization.
- Integration with a monitoring platform.
- Pagination and filtering for payment retrieval.
- Load and performance testing.

The current implementation focuses on meeting the assessment requirements while keeping the solution simple, maintainable and testable.