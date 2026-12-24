using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using SkyApi.Repository;
using SkyApi.Repository.Contracts;
using SkyApi.Service;
using SkyApi.Service.Contracts;
using SkyApi.Worker;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers().AddNewtonsoftJson();
builder.Services.AddCors();
builder.Services.AddSingleton<ICorsPolicyProvider, SameHostCorsPolicyProvider>();
// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c => {
    // Titulo (Dise�o)
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "SKYApi", Version = "v2" });

    //Boton Autorize (Swagger)
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Description = "Jwt Authorization",
        Name = "Authorization",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.ApiKey,
        Scheme = "Bearer"
    });

    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
       {
           new OpenApiSecurityScheme
           {
               Reference = new OpenApiReference
               {
                   Type = ReferenceType.SecurityScheme,
                   Id = "Bearer"
               }
           },
           new string[] {}
       }
    });
});

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
{
    options.TokenValidationParameters = new Microsoft.IdentityModel.Tokens.TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer = builder.Configuration["Jwt:Issuer"],
        ValidAudience = builder.Configuration["Jwt:Audience"],
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(builder.Configuration["Jwt:Key"]))
    };
});

builder.Services.AddScoped<IJWTService, JWTService>();
builder.Services.AddScoped<IWSSiesaService, WSSiesaService>();
builder.Services.AddScoped<IPlaneBuilderService, PlaneBuilderService>();
builder.Services.AddScoped<IIntegrationService, IntegrationService>();
builder.Services.AddScoped<IConectorStructRepository, ConectorStructRepository>();
builder.Services.AddScoped<ApiMonitorRepository>();
builder.Services.AddScoped<IApiMonitorRepository>(provider => provider.GetRequiredService<ApiMonitorRepository>());
builder.Services.AddScoped<IApiMonitorProcessingRepository>(provider => provider.GetRequiredService<ApiMonitorRepository>());
builder.Services.AddScoped<IApiMonitorQueryRepository>(provider => provider.GetRequiredService<ApiMonitorRepository>());

builder.Services.AddOptions<FailureMonitoringOptions>()
    .Bind(builder.Configuration.GetSection(FailureMonitoringOptions.SectionName))
    .Validate(options => options.RetryDelaysMinutes is { Length: > 0 } delays && delays.All(delay => delay > 0),
        "FailureMonitoring:RetryDelaysMinutes must contain positive values.")
    .Validate(options => options.PollingIntervalSeconds > 0,
        "FailureMonitoring:PollingIntervalSeconds must be positive.")
    .Validate(options => options.StaleProcessingTimeoutMinutes > 0,
        "FailureMonitoring:StaleProcessingTimeoutMinutes must be positive.")
    .Validate(options => options.WindowStartTime >= TimeSpan.Zero
        && options.WindowStartTime < TimeSpan.FromDays(1)
        && options.WindowEndTime >= TimeSpan.Zero
        && options.WindowEndTime < TimeSpan.FromDays(1)
        && options.WindowStartTime != options.WindowEndTime,
        "FailureMonitoring window times must be valid and different.")
    .Validate(options =>
    {
        if (string.IsNullOrWhiteSpace(options.TimeZoneId))
        {
            return false;
        }

        try
        {
            _ = TimeZoneInfo.FindSystemTimeZoneById(options.TimeZoneId);
            return true;
        }
        catch (TimeZoneNotFoundException)
        {
            return false;
        }
        catch (InvalidTimeZoneException)
        {
            return false;
        }
    }, "FailureMonitoring:TimeZoneId must identify a valid timezone.")
    .ValidateOnStart();

builder.Services.AddHostedService<ApiMonitorWorker>();



var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseCors(SameHostCorsPolicyProvider.PolicyName);
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();
