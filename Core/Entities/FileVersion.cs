using System;
using System.Collections.Generic;
using System.Text;

namespace Core.Entities
{
    /// <summary>Immutable snapshot of a file's content.</summary>
    public class FileVersion
    {
        public Guid Id { get; set; } = Guid.NewGuid();

        public Guid FileEntryId { get; set; }
        
        public int VersionNumber { get; set; }              // 1, 2, 3, ...
        public byte[] Content { get; set; } = default!;     // or store a blob/S3 path instead
        public long Size { get; set; }
        public string Hash { get; set; } = default!;        // SHA-256 hex, used to skip duplicate uploads

        public string? ContentType { get; set; }
        public string? Comment { get; set; }
        public string CreatedBy { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public byte[]? SearchablePdf { get; set; }
        public string Sha256 { get; internal set; }
        public string StorageKey { get; internal set; }
    }
}
