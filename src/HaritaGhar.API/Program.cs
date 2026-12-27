using HaritaGhar.API.Infrastructure;
using HaritaGhar.Application;
using HaritaGhar.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();

// Layers register themselves; the API only composes them and never references EF Core types directly.
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddApi(builder.Configuration);

var app = builder.Build();

// Runs migrations (when enabled) and seeds the first admin before we accept traffic.
await app.Services.InitialiseDatabaseAsync();

app.UseForwardedHeaders();
app.UseMiddleware<CorrelationIdMiddleware>();
app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}
else
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

// Before the limiter, so a website can read a 429 like any other answer.
app.UseCors();
app.UseAuthentication();

// After authentication, because signed-in users get a limit of their own instead of sharing one per address.
app.UseRateLimiter();
app.UseAuthorization();

app.MapControllers();
// Load balancers ask often, and a refused check would take a healthy instance out of rotation.
app.MapHealthChecks("/health").DisableRateLimiting();

app.Run();

// Exposed so integration tests can host the API with WebApplicationFactory<Program>.
public partial class Program;
