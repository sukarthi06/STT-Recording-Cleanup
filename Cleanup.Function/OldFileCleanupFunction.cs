using Cleanup.Application.Interfaces;
using Cleanup.Function.Common;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Options;

namespace Cleanup.Function;

public class OldFileCleanupFunction(
    IOldFileFinder finder,
    IOldFileChecker checker,
    IOldFileDeleter deleter,
    IOptions<OldFileCleanupOptions> options,
    ILogger<OldFileCleanupFunction> logger)
{
    [Function(nameof(OldFileCleanupFunction))]
    public async Task RunAsync([TimerTrigger("%CleanupSchedule%")] TimerInfo timer, CancellationToken ct)
    {
        var createdBefore = DateTimeOffset.UtcNow.AddDays(-options.Value.MinimumAgeDays);
        int found = 0, deleted = 0, skipped = 0, failed = 0;

        logger.LogInformation("Old file cleanup started for files created before {CreatedBefore:O}", createdBefore);

        await foreach (var file in finder.FindAsync(createdBefore, ct))
        {
            found++;
            try
            {
                if (!await checker.IsChunkAsync(file, ct))
                {
                    skipped++;
                    continue;
                }

                if (await deleter.DeleteAsync(file, ct))
                    deleted++;
                else
                    skipped++;
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                // One failure does not stop the others. The file is tried again on the next run.
                failed++;
                logger.LogError(ex, "Failed to clean up old file, Container: {Container}, Path: {Path}",
                    file.Container, file.Path);
            }
        }

        logger.LogInformation(
            "Old file cleanup completed. Found: {Found}, Deleted: {Deleted}, Skipped: {Skipped}, Failed: {Failed}",
            found, deleted, skipped, failed);
    }
}