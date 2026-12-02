using Reconmap.Api.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Reconmap.Api.Infrastructure.Persistence;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users { get; set; }

    public DbSet<Contact> Contacts { get; set; }

    public DbSet<AuditEntry> AuditEntries { get; set; }
    public DbSet<CommandSchedule> CommandSchedules { get; set; }
    public DbSet<ScanRun> ScanRuns { get; set; }
    public DbSet<ScanRunTask> ScanRunTasks { get; set; }
    public DbSet<Project> Projects { get; set; }
    public DbSet<ProjectTask> Tasks { get; set; }
    public DbSet<Finding> Findings { get; set; }
    public DbSet<FindingCategory> FindingCategories { get; set; }
    public DbSet<Notification> Notifications { get; set; }

    public DbSet<Runner> Runners { get; set; }

    public DbSet<Report> Reports { get; set; }

    public DbSet<Organisation> Organisations { get; set; }

    public DbSet<Attachment> Attachments { get; set; }

    public DbSet<Secret> Secrets { get; set; }
    
    public DbSet<MailSettings> MailSettings { get; set; }

    public DbSet<AiSettings> AiSettings { get; set; }
    public DbSet<AiProviderSetting> AiProviderSettings { get; set; }
    public DbSet<AiUsage> AiUsages { get; set; }

    public DbSet<CustomField> CustomFields { get; set; }

    public DbSet<ProjectCategory> ProjectCategories { get; set; }

    public DbSet<ProjectMember> ProjectMembers { get; set; }

    public DbSet<Asset> Assets { get; set; }
    public DbSet<ProjectRepository> ProjectRepositories { get; set; }

    public DbSet<Comment> Comments { get; set; }
    public DbSet<Webhook> Webhooks { get; set; }
    public DbSet<JiraIntegration> JiraIntegrations { get; set; }
    public DbSet<AzureDevopsIntegration> AzureDevopsIntegrations { get; set; }

    public DbSet<UserApiToken> UserApiTokens { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}
