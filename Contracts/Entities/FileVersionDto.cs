using System;
using System.Collections.Generic;
using System.Text;

namespace Contracts.Entities
{
    public class FileVersionDto
    {
        public byte[] Content;
        public object FileEntryId;
        public object VersionNumber;
        public object Id;

        public string? CreatedAt;
        public string? CreatedBy;
        public string? Comment;
        public string? ContentType; 
    }
}
