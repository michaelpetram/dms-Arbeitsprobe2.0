using System;
using System.Collections.Generic;
using System.Text;

namespace Core.Entities
{
    /// <summary>Logical file. Holds metadata and points to the current version.</summary>
    public class FileEntry
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public string Name { get; set; } = default!;
        

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public bool IsDeleted { get; set; }                 // soft delete

        public Guid? CurrentVersionId { get; set; }
        public FileVersion? CurrentVersion { get; set; }

        public Guid FolderId { get; set; }

        

        
    }
}
