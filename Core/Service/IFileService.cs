using Core.Entities;

namespace Core.Service
{
    public interface IFileService
    {
        Task<FileEntry> CreateAsync(string name, Stream content, Guid folderId, string? contentType = null,
                                    string? user = null, CancellationToken ct = default);
        Task<FileDownloadInfo?> GetDownloadInfoAsync(Guid id, CancellationToken ct = default);

        Task<FileVersion> AddVersionAsync(Guid fileId, byte[] content, string contentType, string? comment = null,
                                          string? user = null, CancellationToken ct = default);
        Task<FileVersion?> GetVersionAsync(Guid fileId, int versionNumber, CancellationToken ct = default);
        Task<FileVersion?> GetVersionAsync1(Guid fileId, Guid? versionNumber, CancellationToken ct = default);
        Task<List<FileVersion>> ListVersionsAsync(Guid fileId, CancellationToken ct = default);
        Task<FileVersion> RestoreAsync(Guid fileId, int versionNumber, string? user = null, CancellationToken ct = default);
        Task<List<FileEntry>> GetAllFilesWithFolderId(Guid folderId, CancellationToken ct = default);
        Task<List<FileEntry>> GetFiles(string name, CancellationToken ct = default);
        Task<List<FileEntry>> GetFiles(int page, CancellationToken ct = default);
        void SaveFiles(FileEntry file, int folderId = 0, CancellationToken ct = default);
        void DeleteFile(FileEntry file, CancellationToken ct = default);
        void UpdateFile(FileEntry file, CancellationToken ct = default);
        Task<FileContentDto?> GetContentAsync(Guid id, CancellationToken ct = default);
        
    }
}
