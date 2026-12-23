using Cleanup.Infra.Grpc;
using Cleanup.Infra.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OpenTelemetry.Exporter;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Serilog;
using Serilog.Sinks.OpenTelemetry;

namespace Cleanup.Infra;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        #region Grpc

        services.AddOptions<GrpcAuthOptions>()
            .Bind(configuration.GetSection(GrpcAuthOptions.SectionName))
            .Validate(o => !string.IsNullOrWhiteSpace(o.Secret),
                "GrpcAuth:Secret is missing (Key Vault secret GrpcAuth--Secret).")
            .ValidateOnStart();
        services.AddTransient<GrpcSecretClientInterceptor>();

        var recordingServiceAddress = configuration["RecordingGrpcService:Address"];
        if (string.IsNullOrWhiteSpace(recordingServiceAddress))
            throw new InvalidOperationException("Configuration value 'RecordingGrpcService:Address' is missing.");

        services.AddGrpcClient<RecordingChunkService.RecordingChunkServiceClient>(o =>
        {
            o.Address = new Uri(recordingServiceAddress);
        })
        .AddInterceptor<GrpcSecretClientInterceptor>();
        services.AddScoped<IRecordingChunkGrpcClient, RecordingChunkGrpcClient>();

        services.AddGrpcClient<RecordingService.RecordingServiceClient>(o =>
        {
            o.Address = new Uri(recordingServiceAddress);
        })
        .AddInterceptor<GrpcSecretClientInterceptor>();
        services.AddScoped<IRecordingSessionGrpcClient, RecordingSessionGrpcClient>();

        #endregion

        #region RabbitMQ

        services.AddSingleton<IWavConversionCompletedConsumer>(sp =>
            RabbitMqWavConversionCompletedConsumer.CreateAsync(
                sp.GetRequiredService<IConfiguration>(),
                sp.GetRequiredService<ILogger<RabbitMqWavConversionCompletedConsumer>>()
            ).GetAwaiter().GetResult());

        services.AddSingleton<IRawChunkConversionCompletedConsumer>(sp =>
            RabbitMqRawChunkConversionCompletedConsumer.CreateAsync(
                sp.GetRequiredService<IConfiguration>(),
                sp.GetRequiredService<ILogger<RabbitMqRawChunkConversionCompletedConsumer>>()
            ).GetAwaiter().GetResult());

        services.AddSingleton<IRawAudioConversionCompletedConsumer>(sp =>
            RabbitMqRawAudioConversionCompletedConsumer.CreateAsync(
                sp.GetRequiredService<IConfiguration>(),
                sp.GetRequiredService<ILogger<RabbitMqRawAudioConversionCompletedConsumer>>()
            ).GetAwaiter().GetResult());

        services.AddSingleton<IChunkTranscriptCleanupConsumer>(sp =>
            RabbitMqChunkTranscriptCleanupConsumer.CreateAsync(
                sp.GetRequiredService<IConfiguration>(),
                sp.GetRequiredService<ILogger<RabbitMqChunkTranscriptCleanupConsumer>>()
            ).GetAwaiter().GetResult());

        services.AddSingleton<IChunkDiarizationCleanupConsumer>(sp =>
            RabbitMqChunkDiarizationCleanupConsumer.CreateAsync(
                sp.GetRequiredService<IConfiguration>(),
                sp.GetRequiredService<ILogger<RabbitMqChunkDiarizationCleanupConsumer>>()
            ).GetAwaiter().GetResult());

        #endregion

        #region Blob

        services.AddSingleton<BlobServiceClient>(sp =>
            new BlobServiceClient(configuration["Azure:StorageConnectionString"]));

        services.AddOptions<AzureBlobStorageOptions>()
            .Bind(configuration.GetSection(AzureBlobStorageOptions.SectionName))
            .Validate(o => !string.IsNullOrWhiteSpace(o.ChunkWavFolder),
                "Azure:ChunkWavFolder is missing.")
            .Validate(o => !string.IsNullOrWhiteSpace(o.RawChunkFolder),
                "Azure:RawChunkFolder is missing.")
            .Validate(o => !string.IsNullOrWhiteSpace(o.RawAudioFolder),
                "Azure:RawAudioFolder is missing.")
            .Validate(o => !string.IsNullOrWhiteSpace(o.WavContainer),
                "Azure:WavContainer is missing.")
            .Validate(o => !string.IsNullOrWhiteSpace(o.TranscriptContainer),
                "Azure:TranscriptContainer is missing.")
            .Validate(o => !string.IsNullOrWhiteSpace(o.ChunkTranscriptFolder),
                "Azure:ChunkTranscriptFolder is missing.")
            .Validate(o => !string.IsNullOrWhiteSpace(o.ChunkDiarizationFolder),
                "Azure:ChunkDiarizationFolder is missing.")
            .ValidateOnStart();

        services.AddSingleton<IChunkWavStorage, AzureChunkWavStorage>();
        services.AddSingleton<IRawChunkStorage, AzureRawChunkStorage>();
        services.AddSingleton<IRawAudioStorage, AzureRawAudioStorage>();
        services.AddSingleton<IChunkTranscriptStorage, AzureChunkTranscriptStorage>();
        services.AddSingleton<IChunkDiarizationStorage, AzureChunkDiarizationStorage>();

        #endregion

        services.AddSingleton<RecordingChunkMapper>();
        services.AddSingleton<RecordingSessionMapper>();

        services.AddSingleton<IOldFileFinder, AzureOldFileFinder>();
        services.AddSingleton<IOldFileDeleter, AzureOldFileDeleter>();
        services.AddScoped<IOldFileChecker, OldFileChecker>();

        return services;
    }

    public static IServiceCollection AddObservability(
    this IServiceCollection services,
    IConfiguration configuration)
    {
        var otlpEndpoint = GetRequiredOtlpEndpoint(configuration);
        var otlpProtocol = configuration["Otlp:Protocol"] ?? "grpc";
        var otlpHeaders = configuration["Otlp:Headers"];
        var serviceName = configuration["Serilog:Properties:Application"] ?? "CleanupService";
        var exportProtocol = otlpProtocol.Equals("http/protobuf", StringComparison.OrdinalIgnoreCase)
            ? OtlpExportProtocol.HttpProtobuf
            : OtlpExportProtocol.Grpc;

        var tracesEndpoint = new Uri(configuration["Otlp:TracesEndpoint"] ?? otlpEndpoint);
        var metricsEndpoint = new Uri(configuration["Otlp:MetricsEndpoint"] ?? otlpEndpoint);

        void ConfigureTraceExporter(OtlpExporterOptions otlp)
        {
            otlp.Endpoint = tracesEndpoint;
            otlp.Protocol = exportProtocol;
            if (!string.IsNullOrEmpty(otlpHeaders))
                otlp.Headers = otlpHeaders;
        }

        void ConfigureMetricExporter(OtlpExporterOptions otlp)
        {
            otlp.Endpoint = metricsEndpoint;
            otlp.Protocol = exportProtocol;
            if (!string.IsNullOrEmpty(otlpHeaders))
                otlp.Headers = otlpHeaders;
        }

        services.AddOpenTelemetry()
            .ConfigureResource(resource => resource
                .AddService(serviceName: serviceName))
            .WithTracing(tracing => tracing
                .AddHttpClientInstrumentation()
                .AddOtlpExporter(ConfigureTraceExporter))
            .WithMetrics(metrics => metrics
                .AddHttpClientInstrumentation()
                .AddRuntimeInstrumentation()
                .AddOtlpExporter(ConfigureMetricExporter));

        return services;
    }

    public static IServiceCollection AddHostInfrastructure(
    this IServiceCollection services,
    IConfiguration configuration,
    IHostEnvironment environment)
    {
        var otlpProtocol = configuration["Otlp:Protocol"] ?? "grpc";
        var otlpHeaders = configuration["Otlp:Headers"];
        var serviceName = configuration["Serilog:Properties:Application"] ?? "CleanupService";
        var serilogProtocol = otlpProtocol.Equals("http/protobuf", StringComparison.OrdinalIgnoreCase)
            ? OtlpProtocol.HttpProtobuf
            : OtlpProtocol.Grpc;

        services.AddSerilog((serviceProvider, loggerConfiguration) =>
        {
            loggerConfiguration
                .ReadFrom.Configuration(configuration)
                .ReadFrom.Services(serviceProvider);

            if (environment.IsEnvironment("Local"))
                return;

            var otlpEndpoint = GetRequiredOtlpEndpoint(configuration);

            loggerConfiguration.WriteTo.OpenTelemetry(options =>
            {
                options.Endpoint = otlpEndpoint;
                options.Protocol = serilogProtocol;
                options.ResourceAttributes = new Dictionary<string, object>
                {
                    ["service.name"] = serviceName
                };
                if (!string.IsNullOrEmpty(otlpHeaders))
                {
                    options.Headers = otlpHeaders
                        .Split(',', StringSplitOptions.RemoveEmptyEntries)
                        .Select(kv => kv.Split('=', 2))
                        .ToDictionary(parts => parts[0].Trim(), parts => Uri.UnescapeDataString(parts[1].Trim()));
                }
            });
        });

        return services;
    }

    private static string GetRequiredOtlpEndpoint(IConfiguration configuration)
    {
        var otlpEndpoint = configuration["Otlp:Endpoint"];
        if (string.IsNullOrWhiteSpace(otlpEndpoint))
            throw new InvalidOperationException("Configuration value 'Otlp:Endpoint' is missing.");

        return otlpEndpoint;
    }
}