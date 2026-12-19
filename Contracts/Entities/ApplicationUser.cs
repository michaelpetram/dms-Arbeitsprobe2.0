using System;
using System.Collections.Generic;
using System.Text;

namespace Contracts.Entities
{
    public class ApplicationUser
    {
        public string UserName;
        public string Email;
        public bool EmailConfirmed;
        public string? Id;
        public string? NormalizedEmail;
        public string? NormalizedUserName;
        public string? PhoneNumber;
        public string? SecurityStamp;

        public DateTimeOffset? LockoutEnd { get; set; }
    }
}
