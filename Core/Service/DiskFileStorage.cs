using System.Buffers;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using Service;

namespace Core.Service
{
    // Disk-based file storage: streams uploads to disk (no byte[] in memory), computes size + SHA-256
    // while writing, and publishes the file atomically (temp file, then rename).
    //
    // ---- appsettings.json -----------------------------------------------------------------------
    // "FileStorage": { "RootPath": "D:\\dms-files", "MaxFileBytes": 209715200 }
    //
    // ---- Program.cs -----------------------------------------------------------------------------
    // builder.Services.Configure<DiskStorageOptions>(builder.Configuration.GetSection("FileStorage"));
    // builder.Services.AddSingleton<IFileStorage, DiskFileStorage>();
    //
    // ---- Upload (in the controller / service) ---------------------------------------------------
    // await using var input = file.OpenReadStream();
    // var stored = await _storage.SaveAsync(input, ct);          // 1) bytes go to disk
    // try
    // {
    //     // 2) DB row stores only metadata: StorageKey, Size, Sha256, ContentType, Name, version ...
    //     version.StorageKey = stored.Key;
    //     version.Size       = stored.Size;
    //     version.Sha256     = stored.Sha256;
    //     await db.SaveChangesAsync(ct);
    // }
    // catch
    // {
    //     await _storage.DeleteAsync(stored.Key, ct);            // DB failed: do not leave an orphan file
    //     throw;
    // }
    //
    // ---- Download -------------------------------------------------------------------------------
    // var stream = await _storage.OpenReadAsync(version.StorageKey, ct);
    // return File(stream, version.ContentType ?? "application/octet-stream", name);   // disposes the stream
    // ----------------------------------------------------------------------------------------------



    public record StoredFile(string Key, long Size, string Sha256);

    

    public class DiskStorageOptions
    {
        /// <summary>Folder for the files. Keep it OUTSIDE wwwroot; serve files only through your API.</summary>
        public string RootPath { get; set; } = Path.Combine(AppContext.BaseDirectory, "storage");

        /// <summary>Upload limit enforced while streaming (default 200 MB).</summary>
        public long MaxFileBytes { get; set; } = 200L * 1024 * 1024;
    }

    public sealed partial class DiskFileStorage : IFileStorage
    {
        private const int BufferSize = 81920;

        private readonly string _root;
        private readonly long _maxBytes;

        public DiskFileStorage(IOptions<DiskStorageOptions> options)
        {
            _root = Path.GetFullPath(options.Value.RootPath);
            _maxBytes = options.Value.MaxFileBytes;
            Directory.CreateDirectory(_root);
        }

        public async Task<StoredFile> SaveAsync(Stream content, CancellationToken ct = default)
        {
            // The key is a random GUID: never the user's file name (no clashes, no path traversal).
            string key = Guid.NewGuid().ToString("N");
            string finalPath = ResolvePath(key);
            string tempPath = finalPath + ".tmp";

            Directory.CreateDirectory(Path.GetDirectoryName(finalPath)!);

            long size = 0;
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);

            try
            {
                await using (var fs = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write,
                                 FileShare.None, BufferSize, FileOptions.Asynchronous))
                {
                    byte[] buffer = ArrayPool<byte>.Shared.Rent(BufferSize);
                    try
                    {
                        int read;
                        while ((read = await content.ReadAsync(buffer.AsMemory(0, BufferSize), ct)) > 0)
                        {
                            size += read;
                            if (size > _maxBytes)
                                throw new InvalidDataException($"File exceeds the limit of {_maxBytes / 1024 / 1024} MB.");

                            hash.AppendData(buffer, 0, read);
                            await fs.WriteAsync(buffer.AsMemory(0, read), ct);
                        }
                    }
                    finally
                    {
                        ArrayPool<byte>.Shared.Return(buffer);
                    }

                    await fs.FlushAsync(ct);
                    fs.Flush(flushToDisk: true);   // really on disk before we publish the file
                }

                // Same folder = same volume, so the rename is atomic: readers never see a half-written file.
                File.Move(tempPath, finalPath);
            }
            catch
            {
                TryDelete(tempPath);
                throw;
            }

            return new StoredFile(key, size, Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant());
        }

        public Task<Stream> OpenReadAsync(string key, CancellationToken ct = default)
        {
            string path = ResolvePath(key);

            if (!File.Exists(path))
                throw new FileNotFoundException("Stored file not found.", key);

            Stream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read,
                BufferSize, FileOptions.Asynchronous | FileOptions.SequentialScan);

            return Task.FromResult(stream);
        }

        public Task DeleteAsync(string key, CancellationToken ct = default)
        {
            TryDelete(ResolvePath(key));
            return Task.CompletedTask;
        }

        // ab/cd/abcdef... : two levels of subfolders keep single folders small and fast.
        private string ResolvePath(string key)
        {
            if (!KeyPattern().IsMatch(key))
                throw new ArgumentException("Invalid storage key.", nameof(key));

            string path = Path.GetFullPath(Path.Combine(_root, key[..2], key.Substring(2, 2), key));

            // Defense in depth: the result must stay inside the root folder.
            if (!path.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
                throw new ArgumentException("Invalid storage key.", nameof(key));

            return path;
        }

        private static void TryDelete(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); }
            catch (IOException) { /* a cleanup job can remove leftovers */ }
        }

        [GeneratedRegex("^[0-9a-f]{32}$")]
        private static partial Regex KeyPattern();
    }
}
