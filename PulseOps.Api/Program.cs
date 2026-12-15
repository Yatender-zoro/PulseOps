using PulseOps.Application.Interfaces;
using PulseOps.Application.Services;
using PulseOps.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using PulseOps.Infrastructure.Data;
using PulseOps.Api.Middleware;
using PulseOps.Infrastructure.Redis;
using PulseOps.API.BackgroundServices;
using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;
using System.Text.Json.Serialization;
using Microsoft.OpenApi;
using PulseOps.Api.Swagger;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers().AddJsonOptions(options =>
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy
    .WithOrigins(builder.Configuration["Frontend:Origin"] ?? "http://localhost:3000")
    .AllowAnyHeader()
    .AllowAnyMethod()));
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("event-ingestion", context =>
    {
        var projectId = context.Items["ProjectId"]?.ToString() ?? "unauthenticated";
        return RateLimitPartition.GetFixedWindowLimiter(projectId, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = builder.Configuration.GetValue("RateLimit:EventsPerMinute", 60),
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
            AutoReplenishment = true
        });
    });
});
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
// builder.Services.AddOpenApi();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition("AdminApiKey", new OpenApiSecurityScheme
    {
        Description = "Management API key from Admin:ApiKey.",
        Name = "X-Admin-Key",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.ApiKey
    });
    options.AddSecurityDefinition("ProjectApiKey", new OpenApiSecurityScheme
    {
        Description = "Project ingestion key returned once when a project is created or its key is rotated.",
        Name = "X-API-Key",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.ApiKey
    });
    options.OperationFilter<ApiKeyHeaderOperationFilter>();
});
builder.Services.AddScoped<IProjectRepository,PostgresProjectRepository>();
builder.Services.AddScoped<IEventRepository,PostgresEventRepository>();

builder.Services.AddScoped<ProjectService>();
builder.Services.AddScoped<EventService>();
builder.Services.AddScoped<IEventPublisher, RedisEventPublisher>();
builder.Services.AddHostedService<EventConsumerService>();

builder.Services.AddSingleton<RedisConnection>(sp =>
{
    var configuration = sp.GetRequiredService<IConfiguration>();

    var connectionString = configuration["Redis:ConnectionString"];

    return new RedisConnection(connectionString!);
});
builder.Services.AddSingleton<RedisResponseCache>();

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(
        builder.Configuration.GetConnectionString("DefaultConnection")
    ));

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await dbContext.Database.MigrateAsync();
}

// Configure the HTTP request pipeline.
app.UseSwagger();
app.UseSwaggerUI();

app.UseHttpsRedirection();

app.UseRouting();
app.UseCors();
app.UseMiddleware<ApiKeyAuthenticationMiddleware>();
app.UseMiddleware<AdminApiKeyMiddleware>();
app.UseRateLimiter();

app.UseAuthorization();

app.MapControllers();
app.MapGet("/health", async (AppDbContext db, RedisConnection redis) =>
{
    try
    {
        if (!await db.Database.CanConnectAsync())
            return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
        await redis.Database.PingAsync();
        return Results.Ok(new { status = "healthy" });
    }
    catch
    {
        return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
    }
});

app.Run();
