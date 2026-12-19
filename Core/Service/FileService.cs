using Core.Entities;

using Microsoft.EntityFrameworkCore;
using Service;
using System.Security.Cryptography;


namespace Core.Service
{
    public partial class FileService : IFileService
    {
        // ================================ SERVICE ===================================================

        private readonly IFileStorage _storage;   // add to the constructor next to IDbContextFactory<AppDbContext>
        private readonly IDbContextFactory<AppDbContext> _factory;

        public FileService(IDbContextFactory<AppDbContext> factory, IFileStorage storage)
        {
            _factory = factory;
            _storage = storage;
        } 
        public async Task<FileEntry> CreateAsync(string name, Stream content, Guid folderId, string? contentType = null,
                                                 string? user = null, CancellationToken ct = default)
        {
            // 1) Bytes to disk first (streamed, hashed, atomic).
            var stored = await _storage.SaveAsync(content, ct);

            try
            {
                // 2) Metadata to the database.
                await using var db = await _factory.CreateDbContextAsync(ct);
                await using var tx = await db.Database.BeginTransactionAsync(ct);

                string effectiveUser = string.IsNullOrWhiteSpace(user) ? "" : user;

                await _storage.SaveAsync(content, ct);

                var file = new FileEntry { Name = name, FolderId = folderId };
                var version = NewVersion(file, 1, stored,contentType, "Initial version", effectiveUser);

                file.CurrentVersion = version;
                db.Files.Add(file);
                await db.SaveChangesAsync(ct);           // insert file + version

                file.CurrentVersionId = version.Id;      // set the pointer
                await db.SaveChangesAsync(ct);

                await tx.CommitAsync(ct);
                return file;
            }
            catch
            {
                // The database failed or the request was cancelled: remove the file so no orphan stays.
                // CancellationToken.None: the cleanup must run even if `ct` is already cancelled.
                await _storage.DeleteAsync(stored.Key, CancellationToken.None);
                throw;
            }
        }

        // NewVersion now takes the StoredFile instead of byte[]:
        private static FileVersion NewVersion(FileEntry file, int number, StoredFile stored, string? contentType,
                                              string? comment, string user="") => new()
                                              {
                                                  FileEntryId = file.Id,
                                                  VersionNumber = number,
                                                  StorageKey = stored.Key,
                                                  Size = stored.Size,
                                                  Sha256 = stored.Sha256,
                                                  ContentType = contentType,
                                                  Content=new byte[] { }, // Content is not stored in the database, only the StorageKey points to the actual content.
                                                  Hash = stored.Sha256,
                                                  Comment = comment,
                                                  CreatedBy = user,
                                                  CreatedAt = DateTime.UtcNow
                                              };

        // Small projection: no content is loaded, only what the download needs.
        public async Task<FileDownloadInfo?> GetDownloadInfoAsync(Guid id, CancellationToken ct = default)
        {
            await using var db = await _factory.CreateDbContextAsync(ct);

            return await db.Files
                .AsNoTracking()
                .Where(f => f.Id == id)
                .Select(f => new FileDownloadInfo(f.Name, f.CurrentVersion!.ContentType, f.CurrentVersion.StorageKey))
                .FirstOrDefaultAsync(ct);
        }




        public async Task<FileEntry> CreateAsync(string name, byte[] content, Guid folderId, string? contentType = null,
                                         string? user = null, CancellationToken ct = default)
        {

            var _db = await _factory.CreateDbContextAsync(ct);

            await using var tx = await _db.Database.BeginTransactionAsync(ct);

            var file = new FileEntry { Name = name, FolderId = folderId };
            file.CurrentVersion = NewVersion(file, 1, content, contentType, "Initial version", user);



            _db.Files.Add(file);
            await _db.SaveChangesAsync(ct);        // 1) insert file + version (CurrentVersionId stays null)

            // 2) now set the pointer (use the Id, not the navigation)
            await _db.SaveChangesAsync(ct);

            await tx.CommitAsync(ct);
            return file;
        }

        public async Task<FileVersion> AddVersionAsync(Guid fileId, byte[] content, string contentType, string? comment = null,
                                                       string? user = null, CancellationToken ct = default)
        {
            var _db = await _factory.CreateDbContextAsync(ct);
            // Retry once if two writers pick the same version number (unique index will reject one)
            for (var attempt = 0; ; attempt++)
            {
                var file = await _db.Files
                    .Include(f => f.CurrentVersion)
                    .FirstOrDefaultAsync(f => f.Id == fileId, ct)
                    ?? throw new KeyNotFoundException($"File {fileId} not found.");

                var hash = Hash(content);

                // Nothing changed -> return the current version instead of creating a duplicate
                if (file.CurrentVersion?.Hash == hash)
                    return file.CurrentVersion;

                var next = await _db.FileVersions
                    .Where(v => v.FileEntryId == fileId)
                    .MaxAsync(v => (int?)v.VersionNumber, ct) ?? 0;

                var version = NewVersion(file, next + 1, content, contentType, comment, user);
                _db.FileVersions.Add(version);
                file.CurrentVersion = version;

                try
                {
                    await _db.SaveChangesAsync(ct);
                    return version;
                }
                catch (DbUpdateException) when (attempt < 2)
                {
                    _db.ChangeTracker.Clear();   // lost the race, reload and try again
                }
                catch (DbUpdateConcurrencyException) when (attempt < 2)
                {
                    _db.ChangeTracker.Clear();
                }
            }
        }

        public async Task<FileVersion?> GetVersionAsync(Guid fileId, int versionNumber, CancellationToken ct = default)
        {
            var _db = await _factory.CreateDbContextAsync(ct);
            return await _db.FileVersions.AsNoTracking()
                  .FirstOrDefaultAsync(v => v.FileEntryId == fileId && v.VersionNumber == versionNumber, ct);
        }


        public async Task<FileVersion?> GetVersionAsync1(Guid fileId, Guid? versionNumber, CancellationToken ct = default)
        {
            var _db = await _factory.CreateDbContextAsync(ct);
            return await _db.FileVersions.AsNoTracking()
                .FirstOrDefaultAsync(v => v.FileEntryId == fileId && v.Id == versionNumber, ct);
        }


        public async Task<List<FileVersion>> ListVersionsAsync(Guid fileId, CancellationToken ct = default)
        {
            var _db = await _factory.CreateDbContextAsync(ct);

            return await _db.FileVersions.AsNoTracking()
                 .Where(v => v.FileEntryId == fileId)
                 .OrderByDescending(v => v.VersionNumber)
                 .Select(v => new FileVersion   // skip loading the Content blob for listings
                 {
                     Id = v.Id,
                     FileEntryId = v.FileEntryId,
                     VersionNumber = v.VersionNumber,
                     Size = v.Size,
                     Hash = v.Hash,
                     Comment = v.Comment,
                     CreatedBy = v.CreatedBy,
                     CreatedAt = v.CreatedAt
                 })
                 .ToListAsync(ct);
        }


        /// <summary>Restoring never rewrites history: it copies an old version into a NEW version.</summary>
        public async Task<FileVersion> RestoreAsync(Guid fileId, int versionNumber, string? user = null,
                                                    CancellationToken ct = default)
        {
            var old = await GetVersionAsync(fileId, versionNumber, ct)
                      ?? throw new KeyNotFoundException($"Version {versionNumber} not found.");

            return await AddVersionAsync(fileId, old.Content, old.ContentType,
                                         $"Restored from version {versionNumber}", user, ct);
        }

        // -- helpers --------------------------------------------------------------

        private static FileVersion NewVersion(FileEntry file, int number, byte[] content, string contentType,
                                              string? comment, string? user) => new()
                                              {
                                                  FileEntryId = file.Id,
                                                  VersionNumber = number,
                                                  Content = content,
                                                  ContentType = contentType,
                                                  Size = content.LongLength,
                                                  Hash = Hash(content),
                                                  Comment = comment,
                                                  CreatedBy = user
                                              };

        private static string Hash(byte[] data) => Convert.ToHexString(SHA256.HashData(data));

        /// <summary>
        /// File
        /// </summary>
        /// <param name="folderId"></param>
        /// <returns></returns>
        public async Task<List<FileEntry>> GetAllFilesWithFolderId(Guid folderId, CancellationToken ct = default)
        {
            var _db = await _factory.CreateDbContextAsync(ct);

            return await _db.Files
                 .Select(v => new FileEntry   // skip loading the Content blob for listings
                 {
                     IsDeleted = v.IsDeleted,
                     FolderId = v.FolderId,
                     Id = v.Id,
                     CreatedAt = v.CreatedAt,
                     Name = v.Name,
                     CurrentVersionId = v.CurrentVersionId,
                 })
                .ToListAsync();
        }

        public async Task<List<FileEntry>> GetFiles(string name, CancellationToken ct = default)
        {
            var _db = await _factory.CreateDbContextAsync(ct);

            return await _db.Files.Where(f => f.Name == name)
                .Select(v => new FileEntry   // skip loading the Content blob for listings
                {
                    IsDeleted = v.IsDeleted,
                    FolderId = v.FolderId,
                    Id = v.Id,
                    CreatedAt = v.CreatedAt,
                    Name = v.Name,
                    CurrentVersionId = v.CurrentVersionId
                }).ToListAsync();
        }


        public async void SaveFiles(FileEntry file, int folderId = 0, CancellationToken ct = default)
        {
            var _db = await _factory.CreateDbContextAsync(ct);
            _db.Files.Add(file);
            await _db.SaveChangesAsync(ct);
        }

        public async void DeleteFile(FileEntry file, CancellationToken ct = default)
        {

            var _db = await _factory.CreateDbContextAsync(ct);

            if (_db.Files.Any(f => f.Id == file.Id))
            {
                _db.Files.Remove(file);
                await _db.SaveChangesAsync(ct);
            }


        }


        public async void UpdateFile(FileEntry file, CancellationToken ct = default)
        {
            var _db = await _factory.CreateDbContextAsync(ct);
            _db.Files.Update(file);
            await _db.SaveChangesAsync(ct);
        }

        public async Task<List<FileEntry>> GetFiles(int page, CancellationToken ct = default)
        {
            var pagesize = 10;
            var _db = await _factory.CreateDbContextAsync(ct);

            return await _db.Files.Skip((page - 1) * pagesize).Take(pagesize).ToListAsync();
        }

        // Only the content of ONE file is loaded, and only when it is actually downloaded.
        public async Task<FileContentDto?> GetContentAsync(Guid id, CancellationToken ct = default)
        {
            await using var db = await _factory.CreateDbContextAsync(ct);

            return await db.Files
                .AsNoTracking()
                .Where(f => f.Id == id)
                .Select(f => new FileContentDto(f.Name, f.CurrentVersion!.ContentType, f.CurrentVersion.Content))
                .FirstOrDefaultAsync(ct);
        }

        // The LIST endpoint must NOT load Content. Project only the small columns:
        //
        // .Select(f => new { f.Id, f.Name, f.FolderId, Size = f.CurrentVersion!.Size })
        //
        // Store Size (and optionally a SHA-256 hash) as its own column when you save the version.

        
    }

    public record FileDownloadInfo(string Name, string? ContentType, string StorageKey);
    // IFileService must be updated to match:
    //   Task<FileEntry> CreateAsync(string name, Stream content, Guid folderId, string? contentType = null,
    //                               string? user = null, CancellationToken ct = default);
    //   Task<FileDownloadInfo?> GetDownloadInfoAsync(Guid id, CancellationToken ct = default);
    public record FileContentDto(string Name, string? ContentType, byte[] Content);

}

