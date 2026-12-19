using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace Core.Entities
{

    [Index(nameof(DocumentId), nameof(PageNumber), IsUnique = true)]
    public class DocumentPageText
    {
        public int Id { get; set; }

        /// <summary>Key of your document entity. Add a real foreign key if you have one.</summary>
        public Guid DocumentId { get; set; }

        public int PageNumber { get; set; }

        public string Text { get; set; } = "";

        /// <summary>Mean OCR confidence from 0 to 1. Null when the page already had embedded text.</summary>
        public float? Confidence { get; set; }

        public bool UsedOcr { get; set; }

        public DateTime ProcessedAtUtc { get; set; }
    }
}

/* Add to ApplicationDbContext:

    public DbSet<DocumentPageText> DocumentPageTexts => Set<DocumentPageText>();

   Then:
    dotnet ef migrations add AddDocumentPageText
    dotnet ef database update
*/
