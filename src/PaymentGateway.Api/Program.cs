using System.Text.Json.Serialization;

using Microsoft.Extensions.Options;

using PaymentGateway.Api.Bank;
using PaymentGateway.Api.Services;
using PaymentGateway.Api.Validation;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(
            new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: false));
    });

// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// this is singleton since it is in-memory,
// needs to be changed to scoped or transient in production when using a real database.
builder.Services.AddSingleton<IPaymentRepository, PaymentRepository>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<PaymentRequestValidator>();
builder.Services.AddScoped<IPaymentService, PaymentService>();

builder.Services.AddOptions<BankOptions>()
    .BindConfiguration(BankOptions.SectionName);

builder.Services.AddHttpClient<IBankClient, BankClient>(
    (serviceProvider, client) =>
    {
        var bankOptions = serviceProvider
            .GetRequiredService<IOptions<BankOptions>>()
            .Value;

        client.BaseAddress = new Uri(bankOptions.BaseUrl);
        client.Timeout = TimeSpan.FromSeconds(
            bankOptions.TimeoutInSeconds);
    });

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.Run();
