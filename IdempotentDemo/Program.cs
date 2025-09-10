using IdempotentDemo;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddDbContext<AppDb>(o => o.UseInMemoryDatabase("demo"));

// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseMiddleware<IdempotencyMiddleware>();

app.UseHttpsRedirection();



app.MapPost("/payments", async (HttpRequest req, AppDb db) =>
{
    var body = await req.ReadFromJsonAsync<CreatePaymentDto>()
               ?? throw new BadHttpRequestException("Invalid JSON body");

    var merchantId = Guid.Parse(req.Headers["Merchant-Id"]!);

    var p = new Payment
    {
        MerchantId = merchantId,
        AmountCents = body.AmountCents,
        Currency = string.IsNullOrWhiteSpace(body.Currency) ? "INR" : body.Currency!,
        Status = "created"
    };

    db.Payments.Add(p);
    await db.SaveChangesAsync();

    return Results.Created($"/payments/{p.Id}", new
    {
        p.Id,
        p.Status,
        p.AmountCents,
        p.Currency,
        p.CreatedAt
    });
});

app.MapGet("/", () => Results.Ok(new { ok = true, service = "IdempotentDemo" }));

app.Run();
