using Microsoft.EntityFrameworkCore;

namespace Chirp.Infrastructure;

/// <summary>
/// EF Core context for Chirp (Code First). The model mirrors
/// database/schema.sql table for table; schema changes are made here and
/// shipped as EF Core migrations under Migrations/, so the schema lives in
/// version control next to the code that uses it.
/// </summary>
public sealed class ChirpDbContext : DbContext
{
    public ChirpDbContext(DbContextOptions<ChirpDbContext> options)
        : base(options)
    {
    }

    public DbSet<UserRow> Users => Set<UserRow>();
    public DbSet<PostRow> Posts => Set<PostRow>();
    public DbSet<PostLikeRow> PostLikes => Set<PostLikeRow>();
    public DbSet<PostRepostRow> PostReposts => Set<PostRepostRow>();
    public DbSet<FollowRow> Follows => Set<FollowRow>();
    public DbSet<CommunityRow> Communities => Set<CommunityRow>();
    public DbSet<CommunityMemberRow> CommunityMembers => Set<CommunityMemberRow>();
    public DbSet<PageRow> Pages => Set<PageRow>();
    public DbSet<PageAdminRow> PageAdmins => Set<PageAdminRow>();
    public DbSet<PageFollowerRow> PageFollowers => Set<PageFollowerRow>();
    public DbSet<NotificationRow> Notifications => Set<NotificationRow>();
    public DbSet<TrendRow> Trends => Set<TrendRow>();
    public DbSet<PasswordResetTokenRow> PasswordResetTokens => Set<PasswordResetTokenRow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<UserRow>(entity =>
        {
            entity.ToTable("Users");
            entity.HasKey(u => u.Id);
            entity.Property(u => u.Id).HasMaxLength(64);
            entity.Property(u => u.Name).HasMaxLength(100);
            entity.Property(u => u.Handle).HasMaxLength(15);
            entity.Property(u => u.Email).HasMaxLength(256);
            entity.Property(u => u.PasswordHash).HasMaxLength(512);
            entity.Property(u => u.AvatarColor).HasMaxLength(9);
            // No max length: uploaded profile photos are stored as base64 data URLs.
            entity.Property(u => u.AvatarUrl);
            entity.Property(u => u.Bio).HasMaxLength(300);
            entity.Property(u => u.Location).HasMaxLength(100);
            entity.Property(u => u.Website).HasMaxLength(200);
            entity.HasIndex(u => u.Handle).IsUnique();
            entity.HasIndex(u => u.Email).IsUnique();
            entity.ToTable(t => t.HasCheckConstraint(
                "CK_Users_Handle_Length", "length(\"Handle\") BETWEEN 3 AND 15"));
        });

        modelBuilder.Entity<CommunityRow>(entity =>
        {
            entity.ToTable("Communities");
            entity.HasKey(c => c.Id);
            entity.Property(c => c.Id).HasMaxLength(64);
            entity.Property(c => c.Name).HasMaxLength(100);
            entity.Property(c => c.Purpose).HasMaxLength(500);
            entity.Property(c => c.Rules).HasMaxLength(1000);
            entity.Property(c => c.Category).HasMaxLength(50);
            entity.Property(c => c.AvatarColor).HasMaxLength(9);
            entity.HasOne<UserRow>()
                .WithMany()
                .HasForeignKey(c => c.OwnerId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<CommunityMemberRow>(entity =>
        {
            entity.ToTable("CommunityMembers");
            entity.HasKey(m => new { m.CommunityId, m.UserId });
            entity.Property(m => m.Role).HasMaxLength(20);
            entity.HasIndex(m => m.UserId);
            entity.HasOne<CommunityRow>()
                .WithMany()
                .HasForeignKey(m => m.CommunityId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<UserRow>()
                .WithMany()
                .HasForeignKey(m => m.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.ToTable(t => t.HasCheckConstraint(
                "CK_CommunityMembers_Role",
                "\"Role\" IN ('Admin', 'Moderator', 'Member')"));
        });

        modelBuilder.Entity<PageRow>(entity =>
        {
            entity.ToTable("Pages");
            entity.HasKey(p => p.Id);
            entity.Property(p => p.Id).HasMaxLength(64);
            entity.Property(p => p.Name).HasMaxLength(100);
            entity.Property(p => p.Handle).HasMaxLength(30);
            entity.Property(p => p.Category).HasMaxLength(50);
            entity.Property(p => p.Bio).HasMaxLength(300);
            entity.Property(p => p.AvatarColor).HasMaxLength(9);
            entity.HasIndex(p => p.Handle).IsUnique();
            entity.HasOne<UserRow>()
                .WithMany()
                .HasForeignKey(p => p.OwnerId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PageAdminRow>(entity =>
        {
            entity.ToTable("PageAdmins");
            entity.HasKey(a => new { a.PageId, a.UserId });
            entity.HasOne<PageRow>()
                .WithMany()
                .HasForeignKey(a => a.PageId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<UserRow>()
                .WithMany()
                .HasForeignKey(a => a.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PageFollowerRow>(entity =>
        {
            entity.ToTable("PageFollowers");
            entity.HasKey(f => new { f.PageId, f.UserId });
            entity.HasIndex(f => f.UserId);
            entity.HasOne<PageRow>()
                .WithMany()
                .HasForeignKey(f => f.PageId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<UserRow>()
                .WithMany()
                .HasForeignKey(f => f.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PostRow>(entity =>
        {
            entity.ToTable("Posts");
            entity.HasKey(p => p.Id);
            entity.Property(p => p.Id).HasMaxLength(64);
            entity.Property(p => p.Text).HasMaxLength(280);
            entity.HasIndex(p => p.CreatedAt).IsDescending();
            entity.HasIndex(p => new { p.AuthorId, p.CreatedAt }).IsDescending(false, true);
            entity.HasIndex(p => new { p.ReplyToId, p.CreatedAt });
            entity.HasIndex(p => new { p.CommunityId, p.CreatedAt }).IsDescending(false, true);
            entity.HasIndex(p => new { p.PageId, p.CreatedAt }).IsDescending(false, true);
            entity.HasOne<UserRow>()
                .WithMany()
                .HasForeignKey(p => p.AuthorId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<PostRow>()
                .WithMany()
                .HasForeignKey(p => p.ReplyToId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<CommunityRow>()
                .WithMany()
                .HasForeignKey(p => p.CommunityId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<PageRow>()
                .WithMany()
                .HasForeignKey(p => p.PageId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.ToTable(t =>
            {
                t.HasCheckConstraint(
                    "CK_Posts_Text_Length", "length(\"Text\") BETWEEN 1 AND 280");
                t.HasCheckConstraint(
                    "CK_Posts_OneAudience",
                    "\"CommunityId\" IS NULL OR \"PageId\" IS NULL");
            });
        });

        modelBuilder.Entity<PostLikeRow>(entity =>
        {
            entity.ToTable("PostLikes");
            entity.HasKey(l => new { l.PostId, l.UserId });
            entity.HasOne<PostRow>()
                .WithMany()
                .HasForeignKey(l => l.PostId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<UserRow>()
                .WithMany()
                .HasForeignKey(l => l.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PostRepostRow>(entity =>
        {
            entity.ToTable("PostReposts");
            entity.HasKey(r => new { r.PostId, r.UserId });
            entity.HasOne<PostRow>()
                .WithMany()
                .HasForeignKey(r => r.PostId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<UserRow>()
                .WithMany()
                .HasForeignKey(r => r.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<FollowRow>(entity =>
        {
            entity.ToTable("Follows");
            entity.HasKey(f => new { f.FollowerId, f.FolloweeId });
            entity.HasIndex(f => f.FolloweeId);
            entity.HasOne<UserRow>()
                .WithMany()
                .HasForeignKey(f => f.FollowerId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<UserRow>()
                .WithMany()
                .HasForeignKey(f => f.FolloweeId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.ToTable(t => t.HasCheckConstraint(
                "CK_Follows_NotSelf", "\"FollowerId\" <> \"FolloweeId\""));
        });

        modelBuilder.Entity<NotificationRow>(entity =>
        {
            entity.ToTable("Notifications");
            entity.HasKey(n => n.Id);
            entity.Property(n => n.Id).HasMaxLength(64);
            entity.Property(n => n.Text).HasMaxLength(500);
            entity.HasIndex(n => new { n.UserId, n.CreatedAt }).IsDescending(false, true);
            entity.HasOne<UserRow>()
                .WithMany()
                .HasForeignKey(n => n.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<UserRow>()
                .WithMany()
                .HasForeignKey(n => n.ActorId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<TrendRow>(entity =>
        {
            entity.ToTable("Trends");
            entity.HasKey(t => t.Tag);
            entity.Property(t => t.Tag).HasMaxLength(100);
        });

        modelBuilder.Entity<PasswordResetTokenRow>(entity =>
        {
            entity.ToTable("PasswordResetTokens");
            entity.HasKey(t => t.Id);
            entity.Property(t => t.TokenHash).HasMaxLength(512);
            entity.HasIndex(t => t.TokenHash).IsUnique();
            entity.HasIndex(t => t.UserId);
            entity.HasOne<UserRow>()
                .WithMany()
                .HasForeignKey(t => t.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
