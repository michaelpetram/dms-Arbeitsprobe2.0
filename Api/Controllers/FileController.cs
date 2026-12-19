// Upload/download that streams through IFileStorage (DiskFileStorage). No byte[] of the file in memory,
// and the database only stores metadata.
//
// Entity/property names (FileEntry, Versions, CurrentVersionId, StorageKey ...) are placeholders: adapt them.
//
// ---- Database change (new migration) --------------------------------------------------------
// FileVersion:  REMOVE  byte[] Content
//               ADD     string StorageKey   (max 32, required)
//                       long   Size
//                       string Sha256       (max 64)
//               keep    ContentType, Comment, CreatedBy, VersionNumber ...
// dotnet ef migrations add FilesOnDisk   (existing rows: copy old Content to disk first, then drop the column)
//
// ---- Program.cs -----------------------------------------------------------------------------
// builder.Services.Configure<DiskStorageOptions>(builder.Configuration.GetSection("FileStorage"));
// builder.Services.AddSingleton<IFileStorage, DiskFileStorage>();
// builder.Services.AddScoped<IFileService, FileService>();
// ----------------------------------------------------------------------------------------------


using Microsoft.AspNetCore.Mvc;
using Core.Service;
using Service;
using Microsoft.AspNetCore.Authorization;

// ================================ CONTROLLER ================================================
[Authorize]
[ApiController]
[Route("api/files")]
public class FilesController : ControllerBase
{
    private const long MaxFileBytes = 200L * 1024 * 1024; // keep in sync with FileStorage:MaxFileBytes

    private readonly IFileService _service;
    private readonly IFileStorage _storage;
    private readonly ILogger<FilesController> _log;

    public FilesController(IFileService service, IFileStorage storage, ILogger<FilesController> log)
    {
        _service = service;
        _storage = storage;
        _log = log;
    }

    // curl -F "file=@Rechnung.pdf" -F "folderId=<guid>" https://localhost:7267/api/files
    [HttpPost]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxFileBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxFileBytes)]   // default form limit is only 128 MB
    public async Task<IActionResult> Upload([FromForm] IFormFile file, [FromForm] Guid folderId, CancellationToken ct)
    {
        if (file is null || file.Length == 0)
            return BadRequest(new { error = "No file uploaded." });

        string safeName = Path.GetFileName(file.FileName);   // never trust the client's path

        try
        {
            // ASP.NET already spooled large uploads to a temp file, so this stream reads from disk
            // and the whole file is never held in memory.
            await using var input = file.OpenReadStream();

            var entry = await _service.CreateAsync(safeName, input, folderId, file.ContentType, User.Identity?.Name ?? null, ct);

            // Return a small DTO, never the entity.
            return CreatedAtAction(nameof(Download), new { id = entry.Id },
                new { entry.Id, entry.Name, entry.FolderId });
        }
        catch (InvalidDataException ex)   // thrown by DiskFileStorage when the size limit is exceeded
        {
            return StatusCode(StatusCodes.Status413PayloadTooLarge, new { error = ex.Message });
        }
        catch (OperationCanceledException)
        {
            return StatusCode(499);       // client went away; the service already cleaned up
        }
    }

    [HttpGet("{id:guid}/content")]
    public async Task<IActionResult> Download(Guid id, CancellationToken ct)
    {
        var info = await _service.GetDownloadInfoAsync(id, ct);
        if (info is null) return NotFound();

        try
        {
            var stream = await _storage.OpenReadAsync(info.StorageKey, ct);

            // ASP.NET disposes the stream. Range support allows resume and video/PDF seeking.
            return File(stream, info.ContentType ?? "application/octet-stream", info.Name, enableRangeProcessing: true);
        }
        catch (FileNotFoundException)
        {
            // DB row exists but the file is gone: data inconsistency, worth an alert.
            _log.LogError("File {Id} has storage key {Key} but the file is missing on disk.", id, info.StorageKey);
            return NotFound();
        }
    }

    // GET /api/files?search=rechnung&page=1&pageSize=20   (all parameters are optional)
    [HttpGet(Name = "GetFiles")]
    public async Task<IActionResult> GetFiles([FromQuery] int page = 1, CancellationToken ct = default)
    {
        try
        {
            var files = await _service.GetFiles(page,ct);
            return Ok(files);
        }
        catch (OperationCanceledException)
        {
            // Client closed the connection; nothing to return.
            return StatusCode(499);
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "GetFiles failed");
            return Problem("Could not load the files.");
        }
    }


    //// GET /api/files?search=rechnung&page=1&pageSize=20   (all parameters are optional)
    //[HttpGet(Name = "GetFiles")]
    //public async Task<IActionResult> GetFiles(
    //    [FromQuery] string? search,
    //    [FromQuery] int page = 1,
    //    [FromQuery] int pageSize = 20,
    //    CancellationToken ct = default)
    //{
    //    if (page < 1 || pageSize is < 1 or > 100)
    //        return BadRequest(new { error = "page must be >= 1 and pageSize must be between 1 and 100." });

    //    try
    //    {
    //        var files = await _service.GetFiles(search, page, pageSize, ct);
    //        return Ok(files);
    //    }
    //    catch (OperationCanceledException)
    //    {
    //        // Client closed the connection; nothing to return.
    //        return StatusCode(499);
    //    }
    //    catch (Exception ex)
    //    {
    //        _logger.LogError(ex, "GetFiles failed");
    //        return Problem("Could not load the files.");
    //    }
    //}

}




