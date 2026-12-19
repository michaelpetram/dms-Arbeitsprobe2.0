using Core.Entities;
using Entities.Account;
using Microsoft.EntityFrameworkCore;


namespace Service
{
    // ---------------------------------------------------------------
    // DbContext
    // ---------------------------------------------------------------

    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }
        public DbSet<FileEntry> Files => Set<FileEntry>();
        public DbSet<FileVersion> FileVersions => Set<FileVersion>();
        public DbSet<Folder> Folders => Set<Folder>();
        public DbSet<DocumentPageText> DocumentPageTexts => Set<DocumentPageText>();

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            if(!optionsBuilder.IsConfigured)
            optionsBuilder.UseSqlServer(
                @"Server=localhost,32768;Database=dms;Persist Security Info=True; User ID=admin;Password=admin;Encrypt=True;Trust Server Certificate=True");

        }
        public static readonly Guid RootFolderId = new("503c3f6c-f014-4d74-8366-9ddf8b8e3dde");


        protected override void OnModelCreating(ModelBuilder b)
        {
            b.Entity<Folder>().HasData(new Folder
            {
                Id = RootFolderId,
                Author = "System",
                Description = "Root Folder",
                Name = "Root",
                Path = ""
            });

            b.Entity<FileEntry>(e =>
            {
                e.HasKey(x => x.Id);
                e.Property(x => x.FolderId).IsRequired();
                e.Property(x => x.Name).IsRequired().HasMaxLength(260);
                e.HasQueryFilter(x => !x.IsDeleted);
                // One-to-one-ish pointer to the current version (no cascade to avoid cycles)
                e.HasOne(x => x.CurrentVersion)
                 .WithMany()
                 .HasForeignKey(x => x.CurrentVersionId)
                 .OnDelete(DeleteBehavior.NoAction);
            });

            b.Entity<FileVersion>(e =>
            {
                e.HasKey(x => x.Id);
                e.Property(x => x.Hash).IsRequired().HasMaxLength(64);
                e.Property(x => x.CreatedBy).IsRequired().HasMaxLength(200);
                e.Property(x => x.Comment).HasMaxLength(1000);
                e.Property(x => x.ContentType).HasMaxLength(200);
                // Version numbers are unique per file
                e.HasIndex(x => new { x.FileEntryId, x.VersionNumber }).IsUnique();
            });

            b.Entity<Folder>(e =>
            {
                e.HasKey(x => x.Id);
                e.Property(x => x.Name).IsRequired().HasMaxLength(64);
                e.Property(x => x.Description).HasMaxLength(200);
            });
        }

    }

}
