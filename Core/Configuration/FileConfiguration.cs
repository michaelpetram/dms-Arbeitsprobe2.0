using Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace Configuration
{
    public class FileConfiguration : IEntityTypeConfiguration<FileEntry>
    {
        public void Configure(Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder<FileEntry> builder)
        {
            builder.HasKey(f => f.Id);
            builder.Property(f => f.Name)
                .IsRequired()
                .HasMaxLength(200);
        }

    }
}
