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
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using PulseOps.Domain.Entities;
using PulseOps.Api.Authentication;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers().AddJsonOptions(options =>
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
var jwtKey = builder.Configuration["Jwt:SigningKey"];
if (string.IsNullOrWhiteSpace(jwtKey) || Encoding.UTF8.GetByteCount(jwtKey) < 32)
    throw new InvalidOperationException("Jwt:SigningKey must contain at least 32 bytes.");
var jwtIssuer = builder.Configuration["Jwt:Issuer"] ?? JwtConfigurationDefaults.Issuer;
var jwtAudience = builder.Configuration["Jwt:Audience"] ?? JwtConfigurationDefaults.Audience;
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true, ValidIssuer = jwtIssuer,
        ValidateAudience = true, ValidAudience = jwtAudience,
        ValidateIssuerSigningKey = true, IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
        ValidateLifetime = true, ClockSkew = TimeSpan.FromSeconds(30)
    };
});
builder.Services.AddAuthorization();
builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
var frontendOrigin = builder.Configuration["Frontend:Origin"] ?? "http://localhost:3000";
builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy
    .WithOrigins(frontendOrigin)
    .AllowAnyHeader()
    .AllowAnyMethod()
    .AllowCredentials()));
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
builder.Services.AddScoped<IUserRepository, PostgresUserRepository>();

builder.Services.AddScoped<ProjectService>();
builder.Services.AddScoped<EventService>();
builder.Services.AddScoped<IEventPublisher, RedisEventPublisher>();
if (builder.Configuration.GetValue<bool>("Worker:Enabled"))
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

app.UseForwardedHeaders();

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
app.UseAuthentication();
app.UseRateLimiter();

app.UseAuthorization();

app.MapControllers();
Func<AppDbContext, RedisConnection, Task<IResult>> healthCheck = async (AppDbContext db, RedisConnection redis) =>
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
};
app.MapGet("/health", healthCheck);
app.MapGet("/api/status", healthCheck);

app.Run();
