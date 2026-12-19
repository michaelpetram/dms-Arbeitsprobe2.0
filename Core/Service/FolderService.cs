using Core.Entities;
using Core;
using Microsoft.EntityFrameworkCore;


namespace Service
{
    public class FolderService : IFolderService
    {
        private readonly AppDbContext _db;
        private readonly AppDbUserContext _dbUser;

        public FolderService(AppDbContext db) => _db = db;

        public async Task<Folder> CreateAsync(string name, Guid parentId, string authorId, string description, CancellationToken ct = default)
        {
            var parentFolder = await _db.Folders.FirstOrDefaultAsync(f => f.Id == parentId, ct);
            if(parentFolder == null)
            {
                throw new ArgumentException("Parent folder not found.", nameof(parentId));
            }
            var author= await _dbUser.Users.FirstOrDefaultAsync(u => u.Id == authorId, ct);
            if(author == null)
            {
                throw new ArgumentException("Author not found.", nameof(authorId));
            }   
            var folder = new Folder { Name = name, ParentId = parentId, Author = authorId, Description = description, Path = $"{parentFolder.Path}/{name}" };
            _db.Folders.Add(folder);
            await _db.SaveChangesAsync(ct);
            return folder;
        }

        public async Task<Folder> GetFolder(Guid folderId, CancellationToken ct = default)
        {
            return await _db.Folders.Where(f => f.Id == folderId).FirstOrDefaultAsync(ct)??throw new ArgumentException("Folder not found.", nameof(folderId));
        }

        public async Task<List<Folder>> GetFolders(Guid parentId, CancellationToken ct = default)
        {
            return await _db.Folders.Where(f => f.ParentId == parentId).ToListAsync(ct);
        }

        public async Task<List<Folder>> GetFolders(string name, CancellationToken ct = default)
        {
            return await _db.Folders.Where(f => f.Name == name).ToListAsync(ct);
        }

        public async Task<Folder> GetRoot(CancellationToken ct = default)
        {
            return await _db.Folders.Where(f => f.ParentId == null).FirstOrDefaultAsync(ct);
        }

        public async Task UpdateFolder(Folder folder, CancellationToken ct = default)
        {
            _db.Folders.Update(folder);
            await _db.SaveChangesAsync(ct);
        }

        public async Task DeleteFolder(Folder folder, CancellationToken ct = default)
        {

            if (_db.Folders.Any(f => f.Id == folder.Id))
            {
                _db.Folders.Remove(folder);
               await _db.SaveChangesAsync(ct);
            }


        }




    }
}
