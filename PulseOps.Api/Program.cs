using PulseOps.Application.Interfaces;
using PulseOps.Application.Services;
using PulseOps.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using PulseOps.Infrastructure.Data;
using PulseOps.Api.Middleware;
using PulseOps.Infrastructure.Redis;
using PulseOps.API.BackgroundServices;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
// builder.Services.AddOpenApi();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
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

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(
        builder.Configuration.GetConnectionString("DefaultConnection")
    ));

var app = builder.Build();

app.UseMiddleware<ApiKeyAuthenticationMiddleware>();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
    // app.MapOpenApi();
}

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.Run();
