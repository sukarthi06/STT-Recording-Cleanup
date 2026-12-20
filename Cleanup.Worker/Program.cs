using Cleanup.Infra;
using Cleanup.ServiceDefaults;
using Cleanup.Worker;
using Cleanup.Worker.Security;

var builder = Host.CreateApplicationBuilder(args);

builder.AddServiceDefaults();
builder.AddGrpcSecretFromKeyVault();

builder.Services.AddInfrastructure(builder.Configuration);
if (!builder.Environment.IsEnvironment("Local"))
{
    builder.Services.AddObservability(builder.Configuration);
}

builder.Services.AddHostInfrastructure(builder.Configuration, builder.Environment);

builder.Services.AddOptions<ChunkWavCleanupWaitOptions>()
    .Bind(builder.Configuration.GetSection(ChunkWavCleanupWaitOptions.SectionName))
    .Validate(o => o.PollIntervalSeconds >= 1,
        "ChunkWavCleanupWait:PollIntervalSeconds must be at least 1.")
    .Validate(o => o.MaxWaitMinutes is >= 1 and <= 25,
        "ChunkWavCleanupWait:MaxWaitMinutes must be between 1 and 25 (RabbitMQ acks time out at 30 minutes).")
    .ValidateOnStart();

builder.Services.AddHostedService<ChunkWavCleanupWorker>();
builder.Services.AddHostedService<RawChunkCleanupWorker>();
builder.Services.AddHostedService<RawAudioCleanupWorker>();
builder.Services.AddHostedService<ChunkTranscriptCleanupWorker>();
builder.Services.AddHostedService<ChunkDiarizationCleanupWorker>();

var host = builder.Build();
host.Run();