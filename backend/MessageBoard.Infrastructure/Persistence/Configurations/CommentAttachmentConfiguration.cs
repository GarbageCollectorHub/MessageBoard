using MessageBoard.Domain.Constants;
using MessageBoard.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace MessageBoard.Infrastructure.Persistence.Configurations;

public sealed class CommentAttachmentConfiguration : IEntityTypeConfiguration<CommentAttachment>
{
    public void Configure(EntityTypeBuilder<CommentAttachment> builder)
    {
        builder.ToTable("CommentAttachments");
        builder.HasKey(attachment => attachment.CommentId);

        builder.Property(attachment => attachment.StorageKey)
            .HasMaxLength(128)
            .IsRequired();

        builder.Property(attachment => attachment.FileName)
            .HasMaxLength(AttachmentLimits.MaxFileNameLength)
            .IsRequired();

        builder.Property(attachment => attachment.ContentType)
            .HasMaxLength(32)
            .IsRequired();

        builder.HasIndex(attachment => attachment.StorageKey)
            .IsUnique();

        builder.HasOne<Comment>()
            .WithOne(comment => comment.Attachment)
            .HasForeignKey<CommentAttachment>(attachment => attachment.CommentId)
            .OnDelete(DeleteBehavior.ClientNoAction);
    }
}