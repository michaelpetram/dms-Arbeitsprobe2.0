using System;
using System.Collections.Generic;
using System.Text;

namespace Contracts.Entities
{
    public class FileEntryDto
    {
        public string Name;
        public Guid Id;
        public FileVersionDto CurrentVersion;
        public string? Comment;
        public string? ContentType;
        public string? CreatedAt;
        public string? CreatedBy;
        public string? FileEntryId;
        public string? VersionNumber;
        public object CurrentVersionId;
    }
}
