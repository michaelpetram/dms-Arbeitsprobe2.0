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


//HTTP Method

//Description

//Example

//GET

//Retrieves a resource or collection of resources.

//GET /products/101

//POST

//Submits data for processing, commonly to create a resource.

//POST /products

//PUT

//Creates or replaces the state of a resource at the specified URI.

//PUT /products/101

//PATCH

//Applies partial modifications to a resource.

//PATCH /products/101

//DELETE

//Removes the association of a resource with its URI.

//DELETE /products/101

//HEAD

//Retrieves response headers without a response body.

//HEAD /products/101

//OPTIONS

//Retrieves available communication options for a resource.

//OPTIONS /products


using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Service;


// ================================ CONTROLLER ================================================
[Authorize]
[ApiController]
[Route("api/folders")]
public class FolderController : ControllerBase
{
    private const long MaxFileBytes = 200L * 1024 * 1024; // keep in sync with FileStorage:MaxFileBytes

    private readonly IFolderService _service;
    private readonly ILogger<FolderController> _log;

    public FolderController(IFolderService service, ILogger<FolderController> log)
    {
        _service = service;
        _log = log;
    }

    //  https://localhost:7267/api/folders
    [HttpPost]
    [Consumes("multipart/form-data")]
    public async Task<IActionResult> Create([FromForm] string folderName, [FromForm] Guid parentId, [FromForm] string author, string description, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(folderName))
            return BadRequest(new { error = "Invalid folder name." });

        if (parentId == Guid.Empty)
            return BadRequest(new { error = "Invalid parent folder ID." });

        if (string.IsNullOrEmpty(author))
            return BadRequest(new { error = "Invalid author ID." });

        try
        {
            var parentFolder = await _service.GetFolder(parentId, ct);

            if (parentFolder == null)
                return BadRequest(new { error = "Parent folder not found." });

            var entry = await _service.CreateAsync(folderName, parentId, author, description, ct);

            // Return a small DTO, never the entity.
            return CreatedAtAction(nameof(GetFolder), new { id = entry.Id },
                new { entry.Id, entry.Name, entry.Path, entry.Author, entry.Description, entry.ParentId });
        }
        catch (OperationCanceledException)
        {
            return StatusCode(499);       // client went away; the service already cleaned up
        }
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetFolder(Guid id, CancellationToken ct)
    {
        try
        {
            var folder = await _service.GetFolder(id, ct);
            if (folder == null)
                return StatusCode(404, new { error = "Folder not found." });

            // Return a small DTO, never the entity.
            return CreatedAtAction(nameof(GetFolder), new { id = folder.Id },
                new { folder.Id, folder.Name, folder.Path });
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Error occurred while fetching folder {Id}.", id);
            return StatusCode(500, new { error = "An error occurred while fetching the folder." });
        }
    }

    [HttpGet("{id:guid}/properties/")]
    public async Task<IActionResult> GetFolderProperties(Guid id, CancellationToken ct)
    {
        try
        {
            var folder = await _service.GetFolder(id, ct);
            if (folder == null)
                return StatusCode(404, new { error = "Folder not found." });

            // Return a small DTO, never the entity.
            return CreatedAtAction(nameof(GetFolderProperties), new { id = folder.Id },
                new { folder.Id, folder.Name, folder.Path, folder.Description, folder.Author, folder.ParentId });
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Error occurred while fetching folder {Id}.", id);
            return StatusCode(500, new { error = "An error occurred while fetching the folder." });
        }
    }

    [HttpPatch("{id:guid}/properties/update")]
    public async Task<IActionResult> UpdateFolder(Guid id, [FromBody] string name, CancellationToken ct)
    {
        try
        {
            var existingFolder = await _service.GetFolder(id, ct);
            if (existingFolder == null)
                return StatusCode(404, new { error = "Folder not found." });

            // Update the folder properties
            existingFolder.Name = name;
            // Update other properties as needed

            await _service.UpdateFolder(existingFolder, ct);

            return Ok(new { message = "Folder updated successfully." });
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Error occurred while updating folder {Id}.", id);
            return StatusCode(500, new { error = "An error occurred while updating the folder." });
        }
    }

    [HttpDelete("{id:guid}/delete")]
    public async Task<IActionResult> DeleteFolder(Guid id, CancellationToken ct)
    {
        try
        {
            var existingFolder = await _service.GetFolder(id, ct);
            if (existingFolder == null)
                return StatusCode(404, new { error = "Folder not found." });

            await _service.DeleteFolder(existingFolder, ct);

            return Ok(new { message = "Folder deleted successfully." });
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Error occurred while deleting folder {Id}.", id);
            return StatusCode(500, new { error = "An error occurred while deleting the folder." });
        }
    }
}




