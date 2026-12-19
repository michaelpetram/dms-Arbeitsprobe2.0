using Core.Entities;
using System;
using System.Collections.Generic;
using System.Text;

namespace Service
{
    public interface IFolderService
    {
        Task<Folder> CreateAsync(string name, Guid parentId, string author, string description, CancellationToken ct = default);
        Task<Folder> GetFolder(Guid folderId, CancellationToken ct = default);
        Task<List<Folder>> GetFolders(Guid parentId, CancellationToken ct = default);
        Task<List<Folder>> GetFolders(string name, CancellationToken ct = default);
        Task<Folder> GetRoot(CancellationToken ct = default);
        Task UpdateFolder(Folder folder, CancellationToken ct = default);
        Task DeleteFolder(Folder folder, CancellationToken ct = default);
    }

}
