using System.Diagnostics.Metrics;

namespace PaymentGateway.Api.Observability
{
    public class PaymentMetrics
    {
        public const string MeterName = "PaymentGateway";

        private readonly Counter<long> _paymentAttempts;
        private readonly Counter<long> _bankRequests;
        private readonly Histogram<double> _bankRequestDuration;

        public PaymentMetrics(IMeterFactory meterFactory)
        {
            var meter = meterFactory.Create(MeterName);

            _paymentAttempts = meter.CreateCounter<long>("payment.attempts");

            _bankRequests = meter.CreateCounter<long>("bank.requests");

            _bankRequestDuration = meter.CreateHistogram<double>("bank.request.duration", unit: "ms");
        }

        public void RecordPaymentAttempt(string result)
        {
            _paymentAttempts.Add(1, new KeyValuePair<string, object?>("result", result));
        }

        public void RecordBankRequest(string result, double durationMs)
        {
            var tag = new KeyValuePair<string, object?>("result", result);

            _bankRequests.Add(1, tag);
            _bankRequestDuration.Record(durationMs, tag);
        }
    }
}
