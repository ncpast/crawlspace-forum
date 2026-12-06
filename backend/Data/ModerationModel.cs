using Backend.Models;
using Microsoft.EntityFrameworkCore;

namespace Backend.Data;

public static class ModerationModel
{
    public static void ConfigureModeration(this ModelBuilder b)
    {
        b.Entity<Account>(e =>
        {
            e.Property(x => x.Role).HasConversion<string>();
            e.Property(x => x.CreatedAt).HasColumnType("timestamptz");
            e.Property(x => x.DeletedAt).HasColumnType("timestamptz");
            e.HasIndex(x => x.NormalizedUsername).IsUnique();
        });

        b.Entity<Session>(e =>
        {
            e.Property(x => x.CreatedAt).HasColumnType("timestamptz");
            e.Property(x => x.ExpiresAt).HasColumnType("timestamptz");
            e.HasIndex(x => x.TokenHash).IsUnique();
            e.HasIndex(x => x.AccountId);
            e.HasOne(x => x.Account).WithMany().HasForeignKey(x => x.AccountId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Ban>(e =>
        {
            e.Property(x => x.CreatedAt).HasColumnType("timestamptz");
            e.Property(x => x.ExpiresAt).HasColumnType("timestamptz");
            e.Property(x => x.RevokedAt).HasColumnType("timestamptz");
            e.HasIndex(x => x.AccountId);
            e.HasOne(x => x.Account).WithMany().HasForeignKey(x => x.AccountId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Moderator).WithMany().HasForeignKey(x => x.ModeratorId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.RevokedByAccount).WithMany().HasForeignKey(x => x.RevokedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Report>(e =>
        {
            e.Property(x => x.Status).HasConversion<string>();
            e.Property(x => x.CreatedAt).HasColumnType("timestamptz");
            e.Property(x => x.ResolvedAt).HasColumnType("timestamptz");
            e.ToTable(t => t.HasCheckConstraint(
                "CK_Reports_ExactlyOneTarget",
                "num_nonnulls(\"PostId\", \"ReplyId\") = 1"));
            e.HasOne(x => x.Post).WithMany().HasForeignKey(x => x.PostId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Reply).WithMany().HasForeignKey(x => x.ReplyId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Reporter).WithMany().HasForeignKey(x => x.ReporterId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.ResolvedByAccount).WithMany().HasForeignKey(x => x.ResolvedBy)
                .OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<ModerationLog>(e =>
        {
            e.Property(x => x.Action).HasConversion<string>();
            e.Property(x => x.CreatedAt).HasColumnType("timestamptz");
            e.ToTable(t => t.HasCheckConstraint(
                "CK_ModerationLogs_ExactlyOneTarget",
                "num_nonnulls(\"PostId\", \"ReplyId\", \"TargetAccountId\") = 1"));
            e.HasOne(x => x.Moderator).WithMany().HasForeignKey(x => x.ModeratorId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Post).WithMany().HasForeignKey(x => x.PostId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Reply).WithMany().HasForeignKey(x => x.ReplyId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.TargetAccount).WithMany().HasForeignKey(x => x.TargetAccountId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Attachment>(e =>
        {
            e.Property(x => x.CreatedAt).HasColumnType("timestamptz");
            e.HasIndex(x => new { x.PostId, x.Position }).IsUnique();
            e.HasOne(x => x.Post).WithMany(x => x.Attachments).HasForeignKey(x => x.PostId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Post>(e =>
        {
            e.Property(x => x.DeletedBy).HasConversion<string>();
            e.Property(x => x.DeletedAt).HasColumnType("timestamptz");
            e.HasIndex(x => x.AccountId);
            e.HasOne(x => x.Account).WithMany().HasForeignKey(x => x.AccountId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Reply>(e =>
        {
            e.Property(x => x.DeletedBy).HasConversion<string>();
            e.Property(x => x.DeletedAt).HasColumnType("timestamptz");
            e.HasIndex(x => x.AccountId);
            e.HasOne(x => x.Account).WithMany().HasForeignKey(x => x.AccountId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}