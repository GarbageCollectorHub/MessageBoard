using MessageBoard.Api.Configuration;
using MessageBoard.Application;
using MessageBoard.Infrastructure;



var builder = WebApplication.CreateBuilder(args);

// Logging
builder.Services.AddApiLogging(builder.Configuration);

// API services
builder.Services.AddControllers();
builder.Services.AddApiDocumentation();
builder.Services.AddApiErrorHandling();
builder.Services.AddApiRateLimiting(builder.Configuration);

// Application services
builder.Services.AddApplication();

// Infrastructure services
builder.Services.AddInfrastructure(builder.Configuration);

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

app.UseHttpsRedirection();
app.UseApiDocumentation();

app.UseRouting();
app.UseRateLimiter();
app.UseAuthorization();

app.MapControllers();


app.Run();