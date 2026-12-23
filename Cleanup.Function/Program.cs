using Cleanup.Function.Common;
using Cleanup.Infra;
using Cleanup.Infra.Security;
using Cleanup.ServiceDefaults;
using Microsoft.Azure.Functions.Worker.Builder;

var builder = FunctionsApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddGrpcSecretFromKeyVault();

builder.Services.AddInfrastructure(builder.Configuration);
if (!builder.Environment.IsEnvironment("Local"))
{
    builder.Services.AddObservability(builder.Configuration);
}

builder.Services.AddHostInfrastructure(builder.Configuration, builder.Environment);

builder.Services.AddOptions<OldFileCleanupOptions>()
    .Bind(builder.Configuration.GetSection(OldFileCleanupOptions.SectionName))
    .Validate(o => o.MinimumAgeDays >= 1, "Cleanup:MinimumAgeDays must be at least 1.")
    .ValidateOnStart();

builder.Build().Run();