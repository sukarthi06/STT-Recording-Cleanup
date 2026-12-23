using Azure.Identity;
using Azure.Security.KeyVault.Secrets;
using Microsoft.Extensions.Hosting;

namespace Cleanup.Infra.Security;

public static class GrpcSecretKeyVaultExtensions
{
    // Reads only the gRPC secret, so this service's identity needs access to that
    // one secret and never has to list the vault.
    public static IHostApplicationBuilder AddGrpcSecretFromKeyVault(this IHostApplicationBuilder builder)
    {
        var vaultUri = builder.Configuration["KeyVault:Uri"];
        if (string.IsNullOrWhiteSpace(vaultUri))
            throw new InvalidOperationException("Configuration value 'KeyVault:Uri' is missing.");

        var client = new SecretClient(new Uri(vaultUri), new DefaultAzureCredential());

        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["GrpcAuth:Secret"] = client.GetSecret("GrpcAuth--Secret").Value.Value
        });

        return builder;
    }
}