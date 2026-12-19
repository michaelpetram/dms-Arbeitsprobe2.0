using System;
using System.Collections.Generic;
using System.Text;

namespace Contracts.Entities
{
    public class FolderDto
    {
        public Guid Id;
        public string Description;
        public string Name;
        public UserDto Author;
        public string Path;
        public FolderDto Parent;
    }
}
