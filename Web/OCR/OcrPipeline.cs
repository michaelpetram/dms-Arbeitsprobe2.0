using Contracts.Entities;
using Microsoft.EntityFrameworkCore;
using System.Collections.Concurrent;
using System.Threading.Channels;

namespace Ocr;

// ------------------------------------------------------------------
// One file, one set of classes. Delete every older OCR queue/worker class
// (OcrQueue, OcrQueue1, OcrWorker, OcrWorker1, old OcrJob) before adding this.
// PdfOcrService.cs and DocumentPageText.cs stay as they are.
// ------------------------------------------------------------------

public sealed record OcrJob(Guid DocumentId, byte[] FileContent);

public enum OcrJobState { Queued, Processing, Done, Failed }

public sealed record OcrJobStatus(
    Guid DocumentId, OcrJobState State, DateTime EnqueuedUtc,
    DateTime? StartedUtc = null, DateTime? FinishedUtc = null, string? Error = null);

/// <summary>Writes to C:\temp\ocr-trace.txt so you can follow the pipeline without any logging setup.</summary>
public static class OcrTrace
{
    private static readonly object Gate = new();

    public static void Write(string message)
    {
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(@"C:\temp");
                File.AppendAllText(@"C:\temp\ocr-trace.txt",
                    $"{DateTime.Now:HH:mm:ss.fff}  {message}{Environment.NewLine}");
            }
        }
        catch { /* tracing must never break the app */ }
    }
}

public sealed class OcrQueue
{
    // Jobs carry the file bytes, so keep the capacity small to limit memory use.
    private readonly Channel<OcrJob> channel = Channel.CreateBounded<OcrJob>(
        new BoundedChannelOptions(10) { FullMode = BoundedChannelFullMode.Wait });

    private readonly ConcurrentDictionary<Guid, OcrJobStatus> jobs = new();

    public async ValueTask EnqueueAsync(OcrJob job, CancellationToken ct = default)
    {
        OcrTrace.Write($"enqueue requested {job.DocumentId} ({job.FileContent.Length:N0} bytes), queue instance {Id}");
        jobs[job.DocumentId] = new OcrJobStatus(job.DocumentId, OcrJobState.Queued, DateTime.UtcNow);
        await channel.Writer.WriteAsync(job, ct);
        OcrTrace.Write($"enqueue done {job.DocumentId}");
    }

    public IAsyncEnumerable<OcrJob> ReadAllAsync(CancellationToken ct) => channel.Reader.ReadAllAsync(ct);

    /// <summary>Identifies this queue object. If the worker and the upload show different numbers, there are two queues.</summary>
    public int Id => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(this);

    public void MarkStarted(Guid id) =>
        Update(id, s => s with { State = OcrJobState.Processing, StartedUtc = DateTime.UtcNow });

    public void MarkDone(Guid id) =>
        Update(id, s => s with { State = OcrJobState.Done, FinishedUtc = DateTime.UtcNow, Error = null });

    public void MarkFailed(Guid id, string error) =>
        Update(id, s => s with { State = OcrJobState.Failed, FinishedUtc = DateTime.UtcNow, Error = error });

    private void Update(Guid id, Func<OcrJobStatus, OcrJobStatus> change)
    {
        if (jobs.TryGetValue(id, out var current)) jobs[id] = change(current);

        var cutoff = DateTime.UtcNow.AddHours(-1);
        foreach (var (key, s) in jobs)
            if (s.FinishedUtc is { } done && done < cutoff) jobs.TryRemove(key, out _);
    }

    public object Snapshot()
    {
        var all = jobs.Values.OrderBy(j => j.EnqueuedUtc).ToList();
        return new
        {
            queueId = Id,
            queued = all.Count(j => j.State == OcrJobState.Queued),
            processing = all.Count(j => j.State == OcrJobState.Processing),
            done = all.Count(j => j.State == OcrJobState.Done),
            failed = all.Count(j => j.State == OcrJobState.Failed),
            jobs = all.Select(j => new
            {
                j.DocumentId,
                state = j.State.ToString(),
                j.EnqueuedUtc,
                j.StartedUtc,
                j.FinishedUtc,
                runningSeconds = j.State == OcrJobState.Processing && j.StartedUtc is { } s
                    ? (int)(DateTime.UtcNow - s).TotalSeconds : (int?)null,
                j.Error
            })
        };
    }
}

public sealed class OcrWorker(
    OcrQueue queue,
    IServiceScopeFactory scopes,
    PdfOcrService ocr,
    SearchablePdfService searchablePdf,
    ILogger<OcrWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield(); // never block application startup
        OcrTrace.Write($"worker started, queue instance {queue.Id}");

        try
        {
            await foreach (var job in queue.ReadAllAsync(stoppingToken))
            {
                queue.MarkStarted(job.DocumentId);
                OcrTrace.Write($"job received {job.DocumentId}");

                try
                {
                    //todo extract text from the file content using the ocr service
                    //var pages = await Task.Run(() =>
                    //{
                    //    using var file = new MemoryStream(job.FileContent);
                    //    return ocr.Extract(file, stoppingToken);
                    //}, stoppingToken);

                    //using var scope = scopes.CreateScope();
                    //var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

                    //await db.DocumentPageTexts
                    //    .Where(p => p.DocumentId == job.DocumentId)
                    //    .ExecuteDeleteAsync(stoppingToken);

                    //db.DocumentPageTexts.AddRange(pages.Select(p => new DocumentPageText
                    //{
                    //    DocumentId = job.DocumentId,
                    //    PageNumber = p.PageNumber,
                    //    Text = p.Text,
                    //    Confidence = p.Confidence,
                    //    UsedOcr = p.UsedOcr,
                    //    ProcessedAtUtc = DateTime.UtcNow
                    //}));

                    //await db.SaveChangesAsync(stoppingToken);

                    //// Only scanned pages need a text layer; purely digital PDFs are searchable already.
                    //if (pages.Any(p => p.UsedOcr))
                    //{
                    //    var searchable = await Task.Run(
                    //        () => searchablePdf.Create(job.FileContent, job.DocumentId.ToString(), stoppingToken),
                    //        stoppingToken);

                    //    // Default: write next to the app. To keep it in the database instead, add a
                    //    // byte[]? property to FileVersion and set it here (see the note in the chat).
                    //    var folder = Path.Combine(Directory.GetCurrentDirectory(), "App_Data", "searchable");
                    //    Directory.CreateDirectory(folder);
                    //    await File.WriteAllBytesAsync(Path.Combine(folder, $"{job.DocumentId}.pdf"), searchable, stoppingToken);

                    //    OcrTrace.Write($"searchable pdf written for {job.DocumentId} ({searchable.Length:N0} bytes)");


                    //    var version = await db.FileVersions.Where(v => v.FileEntryId == job.DocumentId).FirstOrDefaultAsync(stoppingToken); // load the FileVersion row
                    //    if (version is not null)
                    //    {
                    //        version.SearchablePdf = searchable;    // put the new PDF bytes into the new column
                    //        await db.SaveChangesAsync(stoppingToken); // write it to the database
                    //    }
                //}

                //    queue.MarkDone(job.DocumentId);
                //    OcrTrace.Write($"job finished {job.DocumentId}: {pages.Count} pages");
                }
                catch (Exception ex)
                {
                    queue.MarkFailed(job.DocumentId, ex.Message);
                    OcrTrace.Write($"job FAILED {job.DocumentId}: {ex}");
                    logger.LogError(ex, "OCR failed for document {Id}", job.DocumentId);
                }
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            OcrTrace.Write($"WORKER CRASHED: {ex}");
            throw;
        }
    }
}