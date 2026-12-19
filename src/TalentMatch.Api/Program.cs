using TalentMatch.Api;
using TalentMatch.Application;
using TalentMatch.Application.Abstractions;
using TalentMatch.Application.Accounts;
using TalentMatch.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration, builder.Environment.ContentRootPath);

builder.Services.AddAuth();
builder.Services.AddControllers().AddJsonOptions(o => AppJson.Configure(o.JsonSerializerOptions));
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ErrorHandler>();

builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
    policy.WithOrigins(builder.Configuration["Client:Origin"]!).AllowAnyHeader().AllowAnyMethod().AllowCredentials()));

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
}

app.UseExceptionHandler();
app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

// Opens the database now, so a failed upgrade stops the start instead of the first visitor.
if (!await app.Services.GetRequiredService<IUserRepository>().AnyAsync(default))
    app.Logger.LogWarning(
        "No accounts yet. To create the admin account, open the app and enter this setup code: {SetupCode}",
        app.Services.GetRequiredService<SetupCode>().Value);

app.Run();

// Lets the integration tests start the app.
public partial class Program;
