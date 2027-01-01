using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Paramorph.Identity.Models;

namespace Paramorph.Identity.Repositories;

/// <summary>The tables of sign-in, in a schema of their own and with names in snake_case.</summary>
internal sealed class AccountDbContext(DbContextOptions<AccountDbContext> options)
    : IdentityUserContext<Account, Guid>(options), IDataProtectionKeyContext
{
    /// <summary>The schema that holds every table of this repo.</summary>
    internal const string SchemaName = "identity";

    private const string CreditsUsedRule = "credits_used BETWEEN 0 AND credits_granted";
    private const int EmailKindMaxLength = 32;

    /// <summary>The credits of each account.</summary>
    public DbSet<CreditAccount> CreditAccounts => Set<CreditAccount>();

    /// <summary>The requests that took a credit.</summary>
    public DbSet<CreditUseRecord> CreditUses => Set<CreditUseRecord>();

    /// <inheritdoc />
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    /// <summary>The counted emails.</summary>
    public DbSet<EmailSend> EmailSends => Set<EmailSend>();

    /// <inheritdoc />
    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.HasDefaultSchema(SchemaName);
        builder.Entity<Account>(MapAccount);
        builder.Entity<CreditAccount>(MapCreditAccount);
        builder.Entity<CreditUseRecord>(MapCreditUse);
        builder.Entity<DataProtectionKey>(MapDataProtectionKey);
        builder.Entity<EmailSend>(MapEmailSend);
        builder.Entity<IdentityUserClaim<Guid>>(MapClaim);
        builder.Entity<IdentityUserLogin<Guid>>(MapExternalLogin);
        builder.Entity<IdentityUserToken<Guid>>(MapToken);
    }

    private static void MapAccount(EntityTypeBuilder<Account> account)
    {
        account.ToTable("accounts");
        account.Ignore(row => row.PhoneNumber);
        account.Ignore(row => row.PhoneNumberConfirmed);
        account.Ignore(row => row.TwoFactorEnabled);
        account.Property(row => row.AccessFailedCount).HasColumnName("access_failed_count");
        account.Property(row => row.ConcurrencyStamp).HasColumnName("concurrency_stamp");
        account.Property(row => row.CreatedAt).HasColumnName("created_at");
        account.Property(row => row.Email).HasColumnName("email").IsRequired();
        account.Property(row => row.EmailConfirmed).HasColumnName("is_email_confirmed");
        account.Property(row => row.Id).HasColumnName("id").ValueGeneratedNever();
        account.Property(row => row.LockoutEnabled).HasColumnName("is_lockout_enabled");
        account.Property(row => row.LockoutEnd).HasColumnName("lockout_ends_at");
        account.Property(row => row.NormalizedEmail).HasColumnName("normalized_email").IsRequired();
        account.Property(row => row.NormalizedUserName).HasColumnName("normalized_user_name").IsRequired();
        account.Property(row => row.PasswordHash).HasColumnName("password_hash");
        account.Property(row => row.SecurityStamp).HasColumnName("security_stamp");
        account.Property(row => row.UserName).HasColumnName("user_name").IsRequired();
        account.HasIndex(row => row.NormalizedEmail).HasDatabaseName("IX_accounts_normalized_email").IsUnique();
        account.HasIndex(row => row.NormalizedUserName).HasDatabaseName("IX_accounts_normalized_user_name").IsUnique();
    }

    private static void MapClaim(EntityTypeBuilder<IdentityUserClaim<Guid>> claim)
    {
        claim.ToTable("account_claims");
        claim.Property(row => row.ClaimType).HasColumnName("claim_type");
        claim.Property(row => row.ClaimValue).HasColumnName("claim_value");
        claim.Property(row => row.Id).HasColumnName("id");
        claim.Property(row => row.UserId).HasColumnName("account_id");
    }

    private static void MapCreditAccount(EntityTypeBuilder<CreditAccount> credits)
    {
        credits.ToTable("credit_accounts", table => table.HasCheckConstraint("CK_credit_accounts_used", CreditsUsedRule));
        credits.HasKey(row => row.AccountId);
        credits.Property(row => row.AccountId).HasColumnName("account_id").ValueGeneratedNever();
        credits.Property(row => row.CreditsGranted).HasColumnName("credits_granted");
        credits.Property(row => row.CreditsUsed).HasColumnName("credits_used");
        credits.HasOne<Account>().WithOne().HasForeignKey<CreditAccount>(row => row.AccountId)
            .OnDelete(DeleteBehavior.Cascade);
    }

    private static void MapCreditUse(EntityTypeBuilder<CreditUseRecord> use)
    {
        use.ToTable("credit_uses");
        use.HasKey(row => row.RequestId);
        use.Property(row => row.AccountId).HasColumnName("account_id");
        use.Property(row => row.RequestId).HasColumnName("request_id").ValueGeneratedNever();
        use.Property(row => row.ReturnedAt).HasColumnName("returned_at");
        use.Property(row => row.UsedAt).HasColumnName("used_at");
        use.HasOne<Account>().WithMany().HasForeignKey(row => row.AccountId).OnDelete(DeleteBehavior.Cascade);
    }

    private static void MapDataProtectionKey(EntityTypeBuilder<DataProtectionKey> key)
    {
        key.ToTable("data_protection_keys");
        key.Property(row => row.FriendlyName).HasColumnName("friendly_name");
        key.Property(row => row.Id).HasColumnName("id");
        key.Property(row => row.Xml).HasColumnName("xml");
    }

    private static void MapEmailSend(EntityTypeBuilder<EmailSend> send)
    {
        send.ToTable("email_sends");
        send.Property(row => row.AccountId).HasColumnName("account_id");
        send.Property(row => row.Id).HasColumnName("id").ValueGeneratedNever();
        send.Property(row => row.Kind).HasColumnName("kind").HasConversion<string>().HasMaxLength(EmailKindMaxLength);
        send.Property(row => row.SentAt).HasColumnName("sent_at");
        send.HasIndex(row => row.SentAt);
        send.HasOne<Account>().WithMany().HasForeignKey(row => row.AccountId).OnDelete(DeleteBehavior.SetNull);
    }

    private static void MapExternalLogin(EntityTypeBuilder<IdentityUserLogin<Guid>> login)
    {
        login.ToTable("external_logins");
        login.Ignore(row => row.ProviderDisplayName);
        login.Property(row => row.LoginProvider).HasColumnName("provider");
        login.Property(row => row.ProviderKey).HasColumnName("provider_key");
        login.Property(row => row.UserId).HasColumnName("account_id");
    }

    private static void MapToken(EntityTypeBuilder<IdentityUserToken<Guid>> token)
    {
        token.ToTable("account_tokens");
        token.Property(row => row.LoginProvider).HasColumnName("provider");
        token.Property(row => row.Name).HasColumnName("name");
        token.Property(row => row.UserId).HasColumnName("account_id");
        token.Property(row => row.Value).HasColumnName("value");
    }
}
