using SporTotoFomApp.Api.Data;
using SporTotoFomApp.Api.Database;
using SporTotoFomApp.Api.Services;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers();
builder.Services.AddSingleton<IDbConnectionFactory, DbConnectionFactory>();
builder.Services.AddScoped<HistoricalResultRepository>();
builder.Services.AddScoped<PredictionRepository>();
builder.Services.AddScoped<PredictionInsightRepository>();
builder.Services.AddScoped<MatchModelFeatureRepository>();
builder.Services.AddScoped<NesineProgramRepository>();
builder.Services.AddScoped<NesineHeadToHeadRepository>();
builder.Services.AddScoped<AutopsyRepository>();
builder.Services.AddScoped<CouponExportRepository>();
builder.Services.AddScoped<UserAccountRepository>();
builder.Services.AddScoped<PredictionInsightQueryService>();
builder.Services.AddSingleton<AuthTokenService>();
builder.Services.AddSingleton<PasswordHashService>();
builder.Services.AddScoped<SubscriptionAccessService>();
builder.Services.AddScoped<CoverageGenerationService>();
builder.Services.AddScoped<PortfolioOptimizationService>();
builder.Services.AddScoped<CouponExportService>();
builder.Services.AddHttpContextAccessor();
builder.Services.Configure<TeamLogoOptions>(
    builder.Configuration.GetSection(TeamLogoOptions.SectionName));
builder.Services.AddHttpClient<HistoricalResultsUpdateService>();
builder.Services.AddHttpClient<NesineProgramService>();
builder.Services.AddHttpClient<NesineHeadToHeadService>();
builder.Services.AddHttpClient<NesineResultService>();
builder.Services.AddHttpClient<TeamLogoService>();
// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();
var teamLogoOptions = app.Services.GetRequiredService<IOptions<TeamLogoOptions>>().Value;
var teamLogoCacheDirectory = Path.GetFullPath(
    Path.Combine(app.Environment.ContentRootPath, teamLogoOptions.CacheDirectory));
Directory.CreateDirectory(teamLogoCacheDirectory);

if (!teamLogoOptions.LicenseConfirmed ||
    string.IsNullOrWhiteSpace(teamLogoOptions.SourceUrlTemplate))
{
    app.Logger.LogWarning(
        "Team logos are disabled. Configure TeamLogos:SourceUrlTemplate and set TeamLogos:LicenseConfirmed=true, or add cached files named by provider team ID to {CacheDirectory}.",
        teamLogoCacheDirectory);
}

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(teamLogoCacheDirectory),
    RequestPath = teamLogoOptions.RequestPath
});

app.UseAuthorization();

app.MapControllers();

app.Run();
