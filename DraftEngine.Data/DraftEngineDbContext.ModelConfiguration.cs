using DraftEngine.Core.Models;
using DraftEngine.Core.Models.ContractTypes;
using Microsoft.EntityFrameworkCore;

namespace DraftEngine.Data;

/// <summary>
/// Fluent configuration (relationships, max lengths, indexes and seed data)
/// for <see cref="DraftEngineDbContext"/>, kept in a partial class so the
/// context itself stays readable.
/// </summary>
public partial class DraftEngineDbContext
{
    private static void ConfigureRelationships(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>(entity =>
        {
            entity.ToTable("Users");
            entity.HasKey(user => user.Id);

            entity.Property(user => user.Email).HasMaxLength(256).IsRequired();
            entity.Property(user => user.DisplayName).HasMaxLength(200).IsRequired();
            entity.Property(user => user.OpenAiApiKeyEncrypted).HasMaxLength(1024).IsRequired();
            entity.Property(user => user.SubscriptionTier).HasMaxLength(50).IsRequired();

            entity.HasIndex(user => user.Email).IsUnique();

            // Never cascade from Users: deleting (or replacing) the single local user row
            // must not silently delete every contract they own. User data is preserved and
            // a user deletion is blocked while contracts still reference it.
            entity.HasMany(user => user.Contracts)
                .WithOne(contract => contract.User)
                .HasForeignKey(contract => contract.UserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Contract>(entity =>
        {
            entity.ToTable("Contracts");
            entity.HasKey(contract => contract.Id);

            entity.Property(contract => contract.Title).HasMaxLength(300).IsRequired();
            entity.Property(contract => contract.ContractType).HasMaxLength(100).IsRequired();
            entity.Property(contract => contract.ClientName).HasMaxLength(200).IsRequired();
            entity.Property(contract => contract.ClientEmail).HasMaxLength(256).IsRequired();
            entity.Property(contract => contract.GoverningLaw).HasMaxLength(200).IsRequired();
            entity.Property(contract => contract.GoverningLawCountry).HasMaxLength(2).IsRequired();
            entity.Property(contract => contract.GoverningLawSubdivision).HasMaxLength(200).IsRequired();
            entity.Property(contract => contract.VenueCountry).HasMaxLength(2).IsRequired();
            entity.Property(contract => contract.VenueCity).HasMaxLength(200).IsRequired();
            entity.Property(contract => contract.FinalFilePath).HasMaxLength(1024).IsRequired();
            entity.Property(contract => contract.PartiesJson).IsRequired();
            entity.Property(contract => contract.AssembledText).IsRequired();
            entity.Property(contract => contract.IsDeleted).HasDefaultValue(false);
            entity.Property(contract => contract.IsArchived).HasDefaultValue(false);
            // PartiesJson, AssembledText: unbounded JSON/free text, deliberately no max length.

            entity.HasIndex(contract => contract.Title);
            entity.HasIndex(contract => contract.ContractType);
            entity.HasIndex(contract => contract.CreatedAt);
            entity.HasIndex(contract => contract.IsDeleted);
            // Serves the Contracts List query exactly: filter on owner and archive flag,
            // then order by creation date, without a table scan.
            entity.HasIndex(contract => new { contract.UserId, contract.IsArchived, contract.CreatedAt });

            // Dependent owned data is removed with the contract.
            entity.HasMany(contract => contract.ContractClauses)
                .WithOne(clause => clause.Contract)
                .HasForeignKey(clause => clause.ContractId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasMany(contract => contract.ContractFields)
                .WithOne(field => field.Contract)
                .HasForeignKey(field => field.ContractId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasMany(contract => contract.ChatMessages)
                .WithOne(message => message.Contract)
                .HasForeignKey(message => message.ContractId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasMany(contract => contract.GeneratedDocuments)
                .WithOne(document => document.Contract)
                .HasForeignKey(document => document.ContractId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Clause>(entity =>
        {
            entity.ToTable("Clauses");
            entity.HasKey(clause => clause.Id);

            entity.Property(clause => clause.ContractType).HasMaxLength(100).IsRequired();
            entity.Property(clause => clause.LanguageCode).HasMaxLength(10).IsRequired().HasDefaultValue("en");
            entity.Property(clause => clause.Category).HasMaxLength(150).IsRequired();
            entity.Property(clause => clause.Title).HasMaxLength(300).IsRequired();
            entity.Property(clause => clause.BodyTemplate).IsRequired();
            entity.Property(clause => clause.Source).HasMaxLength(50).IsRequired();
            entity.Property(clause => clause.NeedsLegalReview).HasDefaultValue(false);
            entity.Property(clause => clause.IsArchived).HasDefaultValue(false);
            entity.Property(clause => clause.IsUserDefined).HasDefaultValue(false);
            // BodyTemplate: unbounded template text, deliberately no max length.

            entity.HasIndex(clause => clause.ContractType);
            entity.HasIndex(clause => clause.LanguageCode);
            entity.HasIndex(clause => clause.SortOrder);
            entity.HasIndex(clause => clause.OwnerUserId);

            entity.HasOne(clause => clause.OwnerUser)
                .WithMany()
                .HasForeignKey(clause => clause.OwnerUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ContractClause>(entity =>
        {
            entity.ToTable("ContractClauses");
            entity.HasKey(clause => clause.Id);

            entity.Property(clause => clause.CustomBodyOverride).IsRequired();
            // CustomBodyOverride: unbounded override text, deliberately no max length.

            entity.HasIndex(clause => clause.ContractId);
            // Reverse lookup: which contracts use a template (used when a template changes).
            entity.HasIndex(clause => clause.ClauseId);

            // Restrict rather than Cascade: clause templates are shared reference data
            // (seeded), while ContractClause rows are the historical record of what was
            // selected for each contract. Deleting a template must not silently rewrite
            // existing contracts, so the referenced clause cannot be deleted while in use.
            entity.HasOne(clause => clause.Clause)
                .WithMany(template => template.ContractClauses)
                .HasForeignKey(clause => clause.ClauseId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ContractField>(entity =>
        {
            entity.ToTable("ContractFields");
            entity.HasKey(field => field.Id);

            entity.Property(field => field.Key).HasMaxLength(150).IsRequired();
            entity.Property(field => field.Value).IsRequired();
            // Value: unbounded answer text, deliberately no max length.

            // Explicit index for the per-contract load and delete paths. EF Core creates one
            // for the foreign key anyway, but naming it here keeps the migration and the
            // query plan visible in review.
            entity.HasIndex(field => field.ContractId);
        });

        modelBuilder.Entity<ChatMessage>(entity =>
        {
            entity.ToTable("ChatMessages");
            entity.HasKey(message => message.Id);

            entity.Property(message => message.Content).IsRequired();
            // Content: unbounded message text, deliberately no max length.

            entity.HasIndex(message => message.ContractId);
        });

        modelBuilder.Entity<GeneratedDocument>(entity =>
        {
            entity.ToTable("GeneratedDocuments");
            entity.HasKey(document => document.Id);

            entity.Property(document => document.FilePath).HasMaxLength(1024).IsRequired();

            // Explicit index for the export history of one contract and for the cascade delete.
            entity.HasIndex(document => document.ContractId);
        });

        modelBuilder.Entity<ContractVersion>(entity =>
        {
            entity.ToTable("ContractVersions");
            entity.HasKey(version => version.Id);

            entity.Property(version => version.Reason).HasMaxLength(100).IsRequired();
            entity.Property(version => version.Text).IsRequired();
            // Text: unbounded snapshot text, deliberately no max length.

            entity.HasIndex(version => version.ContractId);
            entity.HasIndex(version => new { version.ContractId, version.VersionNumber }).IsUnique();

            // Snapshots are owned history: removing the contract removes them too.
            entity.HasOne(version => version.Contract)
                .WithMany(contract => contract.Versions)
                .HasForeignKey(version => version.ContractId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ContractAnalysis>(entity =>
        {
            entity.ToTable("ContractAnalyses");
            entity.HasKey(analysis => analysis.Id);

            entity.HasIndex(analysis => analysis.ContractId);

            // A saved review belongs to the contract it was run for; removing the contract
            // removes its analyses instead of leaving them behind (or blocking the delete
            // with a foreign-key violation). Standalone imports keep a null ContractId.
            entity.HasOne(analysis => analysis.Contract)
                .WithMany()
                .HasForeignKey(analysis => analysis.ContractId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<WizardDraft>(entity =>
        {
            entity.ToTable("WizardDrafts");
            entity.HasKey(draft => draft.DraftKey);

            entity.Property(draft => draft.DraftKey).HasMaxLength(256).IsRequired();
            entity.Property(draft => draft.EncryptedPayload).IsRequired();
            entity.Property(draft => draft.UpdatedAt).IsRequired();
        });
    }

    private static void SeedClauses(ModelBuilder modelBuilder)
    {
        // Seed Mutual NDA clauses.
        modelBuilder.Entity<Clause>().HasData(
            new Clause
            {
                Id = 1,
                ContractType = ContractTypeRegistry.MutualNdaId,
                LanguageCode = "en",
                Category = "Confidentiality",
                Title = "Confidentiality",
                BodyTemplate = "The parties agree to keep all {{ConfidentialInformation}} confidential and not disclose it to third parties except as permitted by this Agreement.",
                IsOptional = false,
                IsDefaultSelected = true,
                SortOrder = 1
            },
            new Clause
            {
                Id = 2,
                ContractType = ContractTypeRegistry.MutualNdaId,
                LanguageCode = "en",
                Category = "Definitions",
                Title = "Definition of Confidential Information",
                BodyTemplate = "Confidential Information means any non-public information disclosed by {{Party1}} or {{Party2}} that is marked confidential or would reasonably be considered confidential.",
                IsOptional = false,
                IsDefaultSelected = true,
                SortOrder = 2
            },
            new Clause
            {
                Id = 3,
                ContractType = ContractTypeRegistry.MutualNdaId,
                LanguageCode = "en",
                Category = "Exclusions",
                Title = "Exclusions",
                BodyTemplate = "Confidential Information does not include information that is public, already known, independently developed, or rightfully received from third parties.",
                IsOptional = false,
                IsDefaultSelected = true,
                SortOrder = 3
            },
            new Clause
            {
                Id = 4,
                ContractType = ContractTypeRegistry.MutualNdaId,
                LanguageCode = "en",
                Category = "Term",
                Title = "Term",
                BodyTemplate = "This Agreement shall remain in effect for {{TermMonths}} months from the Effective Date ({{EffectiveDate}}).",
                IsOptional = false,
                IsDefaultSelected = true,
                SortOrder = 4
            },
            new Clause
            {
                Id = 5,
                ContractType = ContractTypeRegistry.MutualNdaId,
                LanguageCode = "en",
                Category = "Governing Law",
                Title = "Governing Law",
                BodyTemplate = "This Agreement is governed by the laws of the following jurisdiction: {{GoverningLaw}}.",
                NeedsLegalReview = true,
                IsOptional = false,
                IsDefaultSelected = true,
                SortOrder = 5
            },
            new Clause
            {
                Id = 6,
                ContractType = ContractTypeRegistry.MutualNdaId,
                LanguageCode = "en",
                Category = "Miscellaneous",
                Title = "Entire Agreement",
                BodyTemplate = "This Agreement constitutes the entire agreement between the parties with respect to the subject matter hereof.",
                IsOptional = false,
                IsDefaultSelected = true,
                SortOrder = 6
            },
            new Clause
            {
                Id = 7,
                ContractType = ContractTypeRegistry.MutualNdaId,
                LanguageCode = "en",
                Category = "Intellectual Property",
                Title = "No License",
                BodyTemplate = "Nothing in this Agreement grants any license or rights to the other party's intellectual property.",
                IsOptional = false,
                IsDefaultSelected = true,
                SortOrder = 7
            },
            new Clause
            {
                Id = 8,
                ContractType = ContractTypeRegistry.MutualNdaId,
                LanguageCode = "en",
                Category = "Return of Materials",
                Title = "Return of Materials",
                BodyTemplate = "Upon termination, each party shall return or destroy all Confidential Information received from the other party.",
                IsOptional = false,
                IsDefaultSelected = true,
                SortOrder = 8
            },
            new Clause
            {
                Id = 9,
                ContractType = ContractTypeRegistry.MutualNdaId,
                LanguageCode = "en",
                Category = "Remedies",
                Title = "Remedies",
                BodyTemplate = "Each party acknowledges that breach may cause irreparable harm and monetary damages may be inadequate.",
                IsOptional = false,
                IsDefaultSelected = true,
                SortOrder = 9
            },
            new Clause
            {
                Id = 10,
                ContractType = ContractTypeRegistry.MutualNdaId,
                LanguageCode = "en",
                Category = "Assignment",
                Title = "Assignment",
                BodyTemplate = "Neither party may assign this Agreement without the prior written consent of the other party.",
                IsOptional = true,
                IsDefaultSelected = true,
                SortOrder = 10
            },
            new Clause
            {
                Id = 11,
                ContractType = ContractTypeRegistry.MutualNdaId,
                LanguageCode = "en",
                Category = "Miscellaneous",
                Title = "Severability",
                BodyTemplate = "If any provision is found invalid, the remainder shall remain in full force and effect.",
                IsOptional = true,
                IsDefaultSelected = true,
                SortOrder = 11
            },
            new Clause
            {
                Id = 12,
                ContractType = ContractTypeRegistry.MutualNdaId,
                LanguageCode = "en",
                Category = "Miscellaneous",
                Title = "Counterparts",
                BodyTemplate = "This Agreement may be executed in counterparts, each of which shall be deemed an original.",
                IsOptional = true,
                IsDefaultSelected = true,
                SortOrder = 12
            },

            // Seed Non-Disclosure Agreement (One-Way) clauses.
            new Clause
            {
                Id = 13,
                ContractType = ContractTypeRegistry.OneWayNdaId,
                LanguageCode = "en",
                Category = "Confidentiality",
                Title = "Confidentiality",
                BodyTemplate = "The Receiving Party agrees to keep all {{ConfidentialInformation}} confidential and not disclose it to third parties except as permitted by this Agreement.",
                IsOptional = false,
                IsDefaultSelected = true,
                SortOrder = 1
            },
            new Clause
            {
                Id = 14,
                ContractType = ContractTypeRegistry.OneWayNdaId,
                LanguageCode = "en",
                Category = "Definitions",
                Title = "Definition of Confidential Information",
                BodyTemplate = "Confidential Information means any non-public information disclosed by the Disclosing Party that is marked confidential or would reasonably be considered confidential.",
                IsOptional = false,
                IsDefaultSelected = true,
                SortOrder = 2
            },
            new Clause
            {
                Id = 15,
                ContractType = ContractTypeRegistry.OneWayNdaId,
                LanguageCode = "en",
                Category = "Exclusions",
                Title = "Exclusions",
                BodyTemplate = "Confidential Information does not include information that is public, already known, independently developed, or rightfully received from third parties.",
                IsOptional = false,
                IsDefaultSelected = true,
                SortOrder = 3
            },
            new Clause
            {
                Id = 16,
                ContractType = ContractTypeRegistry.OneWayNdaId,
                LanguageCode = "en",
                Category = "Obligations",
                Title = "Obligations of Receiving Party",
                BodyTemplate = "The Receiving Party shall use {{ConfidentialInformation}} solely for the purpose of evaluating the relationship between {{Party1}} and {{Party2}} and shall take reasonable precautions to protect it.",
                IsOptional = false,
                IsDefaultSelected = true,
                SortOrder = 4
            },
            new Clause
            {
                Id = 17,
                ContractType = ContractTypeRegistry.OneWayNdaId,
                LanguageCode = "en",
                Category = "Term",
                Title = "Term / Duration",
                BodyTemplate = "This Agreement shall remain in effect for {{TermMonths}} months from the Effective Date ({{EffectiveDate}}). The obligations of confidentiality shall survive termination.",
                IsOptional = false,
                IsDefaultSelected = true,
                SortOrder = 5
            },
            new Clause
            {
                Id = 18,
                ContractType = ContractTypeRegistry.OneWayNdaId,
                LanguageCode = "en",
                Category = "Return of Materials",
                Title = "Return or Destruction of Information",
                BodyTemplate = "Upon request or termination, the Receiving Party shall return or destroy all Confidential Information received from the Disclosing Party.",
                IsOptional = false,
                IsDefaultSelected = true,
                SortOrder = 6
            },
            new Clause
            {
                Id = 19,
                ContractType = ContractTypeRegistry.OneWayNdaId,
                LanguageCode = "en",
                Category = "Governing Law",
                Title = "Governing Law",
                BodyTemplate = "This Agreement is governed by the laws of the following jurisdiction: {{GoverningLaw}}.",
                NeedsLegalReview = true,
                IsOptional = false,
                IsDefaultSelected = true,
                SortOrder = 7
            },
            new Clause
            {
                Id = 20,
                ContractType = ContractTypeRegistry.OneWayNdaId,
                LanguageCode = "en",
                Category = "Remedies",
                Title = "Remedies",
                BodyTemplate = "The Disclosing Party acknowledges that breach may cause irreparable harm and monetary damages may be inadequate.",
                IsOptional = false,
                IsDefaultSelected = true,
                SortOrder = 8
            },
            new Clause
            {
                Id = 21,
                ContractType = ContractTypeRegistry.OneWayNdaId,
                LanguageCode = "en",
                Category = "Miscellaneous",
                Title = "Entire Agreement",
                BodyTemplate = "This Agreement constitutes the entire agreement between the parties with respect to the subject matter hereof.",
                IsOptional = false,
                IsDefaultSelected = true,
                SortOrder = 9
            },
            new Clause
            {
                Id = 22,
                ContractType = ContractTypeRegistry.OneWayNdaId,
                LanguageCode = "en",
                Category = "Miscellaneous",
                Title = "Severability",
                BodyTemplate = "If any provision is found invalid, the remainder shall remain in full force and effect.",
                IsOptional = true,
                IsDefaultSelected = true,
                SortOrder = 10
            },

            // Seed Independent Contractor Agreement clauses.
            new Clause
            {
                Id = 23,
                ContractType = ContractTypeRegistry.ContractorAgreementId,
                LanguageCode = "en",
                Category = "Engagement",
                Title = "Engagement / Scope of Work",
                BodyTemplate = "{{ClientName}} engages {{ContractorName}} as an independent contractor to perform the services described under the scope of {{Purpose}}.",
                IsOptional = false,
                IsDefaultSelected = true,
                SortOrder = 1
            },
            new Clause
            {
                Id = 24,
                ContractType = ContractTypeRegistry.ContractorAgreementId,
                LanguageCode = "en",
                Category = "Status",
                Title = "Independent Contractor Status",
                BodyTemplate = "{{ContractorName}} is an independent contractor and not an employee of {{ClientName}}. {{ContractorName}} shall be responsible for taxes, insurance, and benefits.",
                IsOptional = false,
                IsDefaultSelected = true,
                SortOrder = 2
            },
            new Clause
            {
                Id = 25,
                ContractType = ContractTypeRegistry.ContractorAgreementId,
                LanguageCode = "en",
                Category = "Compensation",
                Title = "Fees and Payment",
                BodyTemplate = "{{ClientName}} shall pay {{ContractorName}} for services rendered as agreed. Payment terms shall be as specified in the engagement details.",
                IsOptional = false,
                IsDefaultSelected = true,
                SortOrder = 3
            },
            new Clause
            {
                Id = 26,
                ContractType = ContractTypeRegistry.ContractorAgreementId,
                LanguageCode = "en",
                Category = "Term",
                Title = "Term and Termination",
                BodyTemplate = "This Agreement shall commence on {{EffectiveDate}} and continue for {{TermMonths}} months unless terminated earlier by either party with written notice.",
                IsOptional = false,
                IsDefaultSelected = true,
                SortOrder = 4
            },
            new Clause
            {
                Id = 27,
                ContractType = ContractTypeRegistry.ContractorAgreementId,
                LanguageCode = "en",
                Category = "Intellectual Property",
                Title = "Intellectual Property Rights",
                BodyTemplate = "All work product created by {{ContractorName}} under this Agreement shall be assigned to {{ClientName}} unless otherwise agreed in writing.",
                IsOptional = false,
                IsDefaultSelected = true,
                SortOrder = 5
            },
            new Clause
            {
                Id = 28,
                ContractType = ContractTypeRegistry.ContractorAgreementId,
                LanguageCode = "en",
                Category = "Confidentiality",
                Title = "Confidentiality",
                BodyTemplate = "{{ContractorName}} agrees to keep all {{ConfidentialInformation}} of {{ClientName}} confidential and not disclose it to third parties.",
                IsOptional = false,
                IsDefaultSelected = true,
                SortOrder = 6
            },
            new Clause
            {
                Id = 29,
                ContractType = ContractTypeRegistry.ContractorAgreementId,
                LanguageCode = "en",
                Category = "Liability",
                Title = "Limitation of Liability",
                BodyTemplate = "Neither party shall be liable for indirect, incidental, or consequential damages arising out of this Agreement.",
                IsOptional = false,
                IsDefaultSelected = true,
                SortOrder = 7
            },
            new Clause
            {
                Id = 30,
                ContractType = ContractTypeRegistry.ContractorAgreementId,
                LanguageCode = "en",
                Category = "Indemnification",
                Title = "Indemnification",
                BodyTemplate = "{{ContractorName}} agrees to indemnify and hold harmless {{ClientName}} from claims arising from {{ContractorName}}'s negligence or willful misconduct.",
                IsOptional = false,
                IsDefaultSelected = true,
                SortOrder = 8
            },
            new Clause
            {
                Id = 31,
                ContractType = ContractTypeRegistry.ContractorAgreementId,
                LanguageCode = "en",
                Category = "Governing Law",
                Title = "Governing Law",
                BodyTemplate = "This Agreement is governed by the laws of the following jurisdiction: {{GoverningLaw}}.",
                NeedsLegalReview = true,
                IsOptional = false,
                IsDefaultSelected = true,
                SortOrder = 9
            },
            new Clause
            {
                Id = 32,
                ContractType = ContractTypeRegistry.ContractorAgreementId,
                LanguageCode = "en",
                Category = "Miscellaneous",
                Title = "Entire Agreement / Severability",
                BodyTemplate = "This Agreement constitutes the entire agreement between the parties. If any provision is found invalid, the remainder shall remain in full force and effect.",
                IsOptional = false,
                IsDefaultSelected = true,
                SortOrder = 10
            },

            // Seed Consulting Agreement clauses.
            new Clause
            {
                Id = 33,
                ContractType = ContractTypeRegistry.ConsultingAgreementId,
                LanguageCode = "en",
                Category = "Services",
                Title = "Services",
                BodyTemplate = "{{ConsultantName}} agrees to provide consulting services to {{ClientName}} in connection with {{Purpose}} as described herein.",
                IsOptional = false,
                IsDefaultSelected = true,
                SortOrder = 1
            },
            new Clause
            {
                Id = 34,
                ContractType = ContractTypeRegistry.ConsultingAgreementId,
                LanguageCode = "en",
                Category = "Compensation",
                Title = "Fees and Expenses",
                BodyTemplate = "{{ClientName}} shall pay {{ConsultantName}} consulting fees as agreed. Reasonable expenses may be reimbursed with prior approval.",
                IsOptional = false,
                IsDefaultSelected = true,
                SortOrder = 2
            },
            new Clause
            {
                Id = 35,
                ContractType = ContractTypeRegistry.ConsultingAgreementId,
                LanguageCode = "en",
                Category = "Term",
                Title = "Term and Termination",
                BodyTemplate = "This Agreement shall commence on {{EffectiveDate}} and continue for {{TermMonths}} months unless terminated earlier by either party with written notice.",
                IsOptional = false,
                IsDefaultSelected = true,
                SortOrder = 3
            },
            new Clause
            {
                Id = 36,
                ContractType = ContractTypeRegistry.ConsultingAgreementId,
                LanguageCode = "en",
                Category = "Status",
                Title = "Independent Contractor Relationship",
                BodyTemplate = "{{ConsultantName}} is an independent contractor and not an employee of {{ClientName}}. {{ConsultantName}} shall have no authority to bind {{ClientName}}.",
                IsOptional = false,
                IsDefaultSelected = true,
                SortOrder = 4
            },
            new Clause
            {
                Id = 37,
                ContractType = ContractTypeRegistry.ConsultingAgreementId,
                LanguageCode = "en",
                Category = "Confidentiality",
                Title = "Confidentiality",
                BodyTemplate = "{{ConsultantName}} agrees to keep all {{ConfidentialInformation}} of {{ClientName}} confidential and not disclose it to third parties except as required by law.",
                IsOptional = false,
                IsDefaultSelected = true,
                SortOrder = 5
            },
            new Clause
            {
                Id = 38,
                ContractType = ContractTypeRegistry.ConsultingAgreementId,
                LanguageCode = "en",
                Category = "Intellectual Property",
                Title = "Intellectual Property",
                BodyTemplate = "All deliverables and work product created by {{ConsultantName}} under this Agreement shall be owned by {{ClientName}} upon full payment.",
                IsOptional = false,
                IsDefaultSelected = true,
                SortOrder = 6
            },
            new Clause
            {
                Id = 39,
                ContractType = ContractTypeRegistry.ConsultingAgreementId,
                LanguageCode = "en",
                Category = "Non-Solicitation",
                Title = "Non-Solicitation",
                BodyTemplate = "During the term and for one year thereafter, {{ConsultantName}} shall not solicit {{ClientName}}'s employees or clients.",
                IsOptional = true,
                IsDefaultSelected = false,
                SortOrder = 7
            },
            new Clause
            {
                Id = 40,
                ContractType = ContractTypeRegistry.ConsultingAgreementId,
                LanguageCode = "en",
                Category = "Liability",
                Title = "Limitation of Liability",
                BodyTemplate = "Neither party shall be liable for indirect, incidental, or consequential damages arising out of this Agreement.",
                IsOptional = false,
                IsDefaultSelected = true,
                SortOrder = 8
            },
            new Clause
            {
                Id = 41,
                ContractType = ContractTypeRegistry.ConsultingAgreementId,
                LanguageCode = "en",
                Category = "Governing Law",
                Title = "Governing Law",
                BodyTemplate = "This Agreement is governed by the laws of the following jurisdiction: {{GoverningLaw}}.",
                NeedsLegalReview = true,
                IsOptional = false,
                IsDefaultSelected = true,
                SortOrder = 9
            },
            new Clause
            {
                Id = 42,
                ContractType = ContractTypeRegistry.ConsultingAgreementId,
                LanguageCode = "en",
                Category = "Miscellaneous",
                Title = "Miscellaneous",
                BodyTemplate = "This Agreement constitutes the entire agreement between the parties. Any amendments must be in writing and signed by both parties.",
                IsOptional = false,
                IsDefaultSelected = true,
                SortOrder = 10
            },

            // Seed Arabic Mutual NDA clauses.
            new Clause
            {
                Id = 43,
                ContractType = ContractTypeRegistry.MutualNdaId,
                LanguageCode = "ar",
                Category = "Confidentiality",
                Title = "السرية",
                BodyTemplate = "يوافق الطرفان على الحفاظ على سرية جميع المعلومات غير العامة التي يتم الإفصاح عنها من قبل أي من الطرفين بموجب هذه الاتفاقية وعدم الإفصاح عنها لأطراف ثالثة باستثناء ما هو مسموح به بموجب هذه الاتفاقية.",
                IsOptional = false,
                IsDefaultSelected = true,
                SortOrder = 1
            },
            new Clause
            {
                Id = 44,
                ContractType = ContractTypeRegistry.MutualNdaId,
                LanguageCode = "ar",
                Category = "Definitions",
                Title = "تعريف المعلومات السرية",
                BodyTemplate = "تعني المعلومات السرية أي معلومات غير عامة يفصح عنها {{Party1}} أو {{Party2}} وتكون موسومة بأنها سرية أو يُعدّها الشخص المعقول سرية بطبيعتها.",
                IsOptional = false,
                IsDefaultSelected = true,
                SortOrder = 2
            },
            new Clause
            {
                Id = 45,
                ContractType = ContractTypeRegistry.MutualNdaId,
                LanguageCode = "ar",
                Category = "Exclusions",
                Title = "الاستثناءات",
                BodyTemplate = "لا تشمل المعلومات السرية المعلومات المتاحة للجمهور، أو المعروفة مسبقاً، أو المطوّرة بشكل مستقل، أو المستلمة بصورة مشروعة من أطراف ثالثة.",
                IsOptional = false,
                IsDefaultSelected = true,
                SortOrder = 3
            },
            new Clause
            {
                Id = 46,
                ContractType = ContractTypeRegistry.MutualNdaId,
                LanguageCode = "ar",
                Category = "Term",
                Title = "المدة",
                BodyTemplate = "تظل هذه الاتفاقية سارية المفعول لمدة {{TermMonths}} شهراً اعتباراً من تاريخ النفاذ ({{EffectiveDate}}).",
                IsOptional = false,
                IsDefaultSelected = true,
                SortOrder = 4
            },
            new Clause
            {
                Id = 47,
                ContractType = ContractTypeRegistry.MutualNdaId,
                LanguageCode = "ar",
                Category = "Governing Law",
                Title = "القانون الحاكم",
                BodyTemplate = "تخضع هذه الاتفاقية وتُفسّر وفقاً لقوانين الاختصاص القضائي التالي: {{GoverningLaw}}.",
                NeedsLegalReview = true,
                IsOptional = false,
                IsDefaultSelected = true,
                SortOrder = 5
            },
            new Clause
            {
                Id = 48,
                ContractType = ContractTypeRegistry.MutualNdaId,
                LanguageCode = "ar",
                Category = "Miscellaneous",
                Title = "الاتفاقية الكاملة",
                BodyTemplate = "تشكل هذه الاتفاقية مجمل الاتفاق بين الطرفين فيما يتعلق بموضوعها وتلغي ما عداها من تفاهمات سابقة.",
                IsOptional = false,
                IsDefaultSelected = true,
                SortOrder = 6
            },
            new Clause
            {
                Id = 49,
                ContractType = ContractTypeRegistry.MutualNdaId,
                LanguageCode = "ar",
                Category = "Intellectual Property",
                Title = "عدم منح ترخيص",
                BodyTemplate = "لا يمنح أي نص في هذه الاتفاقية أي ترخيص أو حقوق في الملكية الفكرية للطرف الآخر.",
                IsOptional = false,
                IsDefaultSelected = true,
                SortOrder = 7
            },
            new Clause
            {
                Id = 50,
                ContractType = ContractTypeRegistry.MutualNdaId,
                LanguageCode = "ar",
                Category = "Return of Materials",
                Title = "إعادة المواد",
                BodyTemplate = "عند إنهاء هذه الاتفاقية، يلتزم كل طرف بإعادة أو إتلاف جميع المعلومات السرية المستلمة من الطرف الآخر.",
                IsOptional = false,
                IsDefaultSelected = true,
                SortOrder = 8
            },
            new Clause
            {
                Id = 51,
                ContractType = ContractTypeRegistry.MutualNdaId,
                LanguageCode = "ar",
                Category = "Remedies",
                Title = "سبل الانتصاف",
                BodyTemplate = "يقر كل طرف بأن الإخلال بهذه الاتفاقية قد يُلحق ضرراً لا يمكن جبره، وأن التعويضات المالية وحدها قد لا تكون كافية.",
                IsOptional = false,
                IsDefaultSelected = true,
                SortOrder = 9
            },
            new Clause
            {
                Id = 52,
                ContractType = ContractTypeRegistry.MutualNdaId,
                LanguageCode = "ar",
                Category = "Assignment",
                Title = "التنازل",
                BodyTemplate = "لا يجوز لأي من الطرفين التنازل عن هذه الاتفاقية أو أي من حقوقه أو التزاماته بموجبها دون موافقة خطية مسبقة من الطرف الآخر.",
                IsOptional = true,
                IsDefaultSelected = true,
                SortOrder = 10
            },
            new Clause
            {
                Id = 53,
                ContractType = ContractTypeRegistry.MutualNdaId,
                LanguageCode = "ar",
                Category = "Miscellaneous",
                Title = "قابلية الفصل",
                BodyTemplate = "إذا تبيّن بطلان أي حكم من أحكام هذه الاتفاقية أو عدم قابليته للتنفيذ، تبقى سائر الأحكام سارية المفعول بكامل أثرها.",
                IsOptional = true,
                IsDefaultSelected = true,
                SortOrder = 11
            },
            new Clause
            {
                Id = 54,
                ContractType = ContractTypeRegistry.MutualNdaId,
                LanguageCode = "ar",
                Category = "Miscellaneous",
                Title = "النسخ المتعددة",
                BodyTemplate = "يجوز توقيع هذه الاتفاقية في عدة نسخ متطابقة، وتُعد كل نسخة منها أصلاً قائماً بذاته.",
                IsOptional = true,
                IsDefaultSelected = true,
                SortOrder = 12
            },

            // Seed Arabic clauses for One-Way NDA, Independent Contractor and Consulting agreements.
            new Clause
            {
                Id = 55,
                ContractType = ContractTypeRegistry.OneWayNdaId,
                LanguageCode = "ar",
                Category = "Confidentiality",
                Title = "السرية",
                BodyTemplate = "يوافق الطرف المتلقي على الحفاظ على سرية جميع {{ConfidentialInformation}} وعدم الإفصاح عنها لأطراف ثالثة باستثناء ما هو مسموح به بموجب هذه الاتفاقية.",
                IsOptional = false,
                IsDefaultSelected = true,
                IsArchived = false,
                SortOrder = 1
            },
            new Clause
            {
                Id = 56,
                ContractType = ContractTypeRegistry.OneWayNdaId,
                LanguageCode = "ar",
                Category = "Definitions",
                Title = "تعريف المعلومات السرية",
                BodyTemplate = "تعني المعلومات السرية أي معلومات غير عامة يفصح عنها الطرف المفصح وتكون موسومة بأنها سرية أو يُعدّها الشخص المعقول سرية بطبيعتها.",
                IsOptional = false,
                IsDefaultSelected = true,
                IsArchived = false,
                SortOrder = 2
            },
            new Clause
            {
                Id = 57,
                ContractType = ContractTypeRegistry.OneWayNdaId,
                LanguageCode = "ar",
                Category = "Exclusions",
                Title = "الاستثناءات",
                BodyTemplate = "لا تشمل المعلومات السرية المعلومات العامة أو المعروفة مسبقاً أو المطورة بشكل مستقل أو المستلمة بشكل مشروع من أطراف ثالثة.",
                IsOptional = false,
                IsDefaultSelected = true,
                IsArchived = false,
                SortOrder = 3
            },
            new Clause
            {
                Id = 58,
                ContractType = ContractTypeRegistry.OneWayNdaId,
                LanguageCode = "ar",
                Category = "Obligations",
                Title = "التزامات الطرف المتلقي",
                BodyTemplate = "يستخدم الطرف المتلقي {{ConfidentialInformation}} فقط لغرض تقييم العلاقة بين {{Party1}} و{{Party2}} ويتخذ احتياطات معقولة لحمايتها.",
                IsOptional = false,
                IsDefaultSelected = true,
                IsArchived = false,
                SortOrder = 4
            },
            new Clause
            {
                Id = 59,
                ContractType = ContractTypeRegistry.OneWayNdaId,
                LanguageCode = "ar",
                Category = "Term",
                Title = "المدة",
                BodyTemplate = "تسري هذه الاتفاقية لمدة {{TermMonths}} شهراً من تاريخ النفاذ ({{EffectiveDate}}). وتستمر التزامات السرية بعد انتهائها.",
                IsOptional = false,
                IsDefaultSelected = true,
                IsArchived = false,
                SortOrder = 5
            },
            new Clause
            {
                Id = 60,
                ContractType = ContractTypeRegistry.OneWayNdaId,
                LanguageCode = "ar",
                Category = "Return of Materials",
                Title = "إعادة المعلومات أو إتلافها",
                BodyTemplate = "عند الطلب أو عند الانتهاء، يعيد الطرف المتلقي جميع المعلومات السرية المستلمة من الطرف المفصح أو يتلفها.",
                IsOptional = false,
                IsDefaultSelected = true,
                IsArchived = false,
                SortOrder = 6
            },
            new Clause
            {
                Id = 61,
                ContractType = ContractTypeRegistry.OneWayNdaId,
                LanguageCode = "ar",
                Category = "Governing Law",
                Title = "القانون الواجب التطبيق",
                BodyTemplate = "تخضع هذه الاتفاقية لقوانين الاختصاص القضائي التالي: {{GoverningLaw}}.",
                NeedsLegalReview = true,
                IsOptional = false,
                IsDefaultSelected = true,
                IsArchived = false,
                SortOrder = 7
            },
            new Clause
            {
                Id = 62,
                ContractType = ContractTypeRegistry.OneWayNdaId,
                LanguageCode = "ar",
                Category = "Remedies",
                Title = "سبل الانتصاف",
                BodyTemplate = "يقر الطرف المفصح بأن الإخلال قد يسبب ضرراً لا يمكن إصلاحه وأن التعويضات المالية قد لا تكون كافية.",
                IsOptional = false,
                IsDefaultSelected = true,
                IsArchived = false,
                SortOrder = 8
            },
            new Clause
            {
                Id = 63,
                ContractType = ContractTypeRegistry.OneWayNdaId,
                LanguageCode = "ar",
                Category = "Miscellaneous",
                Title = "الاتفاقية الكاملة",
                BodyTemplate = "تشكل هذه الاتفاقية الاتفاق الكامل بين الطرفين فيما يتعلق بموضوعها.",
                IsOptional = false,
                IsDefaultSelected = true,
                IsArchived = false,
                SortOrder = 9
            },
            new Clause
            {
                Id = 64,
                ContractType = ContractTypeRegistry.OneWayNdaId,
                LanguageCode = "ar",
                Category = "Miscellaneous",
                Title = "قابلية الفصل",
                BodyTemplate = "إذا تبين أن أي بند غير صالح، يظل باقي الاتفاقية ساري المفعول بالكامل.",
                IsOptional = true,
                IsDefaultSelected = true,
                IsArchived = false,
                SortOrder = 10
            },
            new Clause
            {
                Id = 65,
                ContractType = ContractTypeRegistry.ContractorAgreementId,
                LanguageCode = "ar",
                Category = "Engagement",
                Title = "التعاقد / نطاق العمل",
                BodyTemplate = "يوكل {{ClientName}} إلى {{ContractorName}} بصفته متعاقداً مستقلاً لأداء الخدمات الموصوفة في نطاق {{Purpose}}.",
                IsOptional = false,
                IsDefaultSelected = true,
                IsArchived = false,
                SortOrder = 1
            },
            new Clause
            {
                Id = 66,
                ContractType = ContractTypeRegistry.ContractorAgreementId,
                LanguageCode = "ar",
                Category = "Status",
                Title = "صفة المتعاقد المستقل",
                BodyTemplate = "{{ContractorName}} متعاقد مستقل وليس موظفاً لدى {{ClientName}}. ويتحمل {{ContractorName}} مسؤولية الضرائب والتأمين والمزايا.",
                IsOptional = false,
                IsDefaultSelected = true,
                IsArchived = false,
                SortOrder = 2
            },
            new Clause
            {
                Id = 67,
                ContractType = ContractTypeRegistry.ContractorAgreementId,
                LanguageCode = "ar",
                Category = "Compensation",
                Title = "الأتعاب والدفع",
                BodyTemplate = "يدفع {{ClientName}} إلى {{ContractorName}} مقابل الخدمات المقدمة حسب الاتفاق. وتكون شروط الدفع كما هو محدد في تفاصيل التعاقد.",
                IsOptional = false,
                IsDefaultSelected = true,
                IsArchived = false,
                SortOrder = 3
            },
            new Clause
            {
                Id = 68,
                ContractType = ContractTypeRegistry.ContractorAgreementId,
                LanguageCode = "ar",
                Category = "Term",
                Title = "المدة والإنهاء",
                BodyTemplate = "تبدأ هذه الاتفاقية في {{EffectiveDate}} وتستمر لمدة {{TermMonths}} شهراً ما لم يتم إنهاؤها مبكراً من قبل أي من الطرفين بإشعار كتابي.",
                IsOptional = false,
                IsDefaultSelected = true,
                IsArchived = false,
                SortOrder = 4
            },
            new Clause
            {
                Id = 69,
                ContractType = ContractTypeRegistry.ContractorAgreementId,
                LanguageCode = "ar",
                Category = "Intellectual Property",
                Title = "حقوق الملكية الفكرية",
                BodyTemplate = "يُتنازل عن جميع الأعمال التي ينشئها {{ContractorName}} بموجب هذه الاتفاقية إلى {{ClientName}} ما لم يتم الاتفاق على خلاف ذلك كتابياً.",
                IsOptional = false,
                IsDefaultSelected = true,
                IsArchived = false,
                SortOrder = 5
            },
            new Clause
            {
                Id = 70,
                ContractType = ContractTypeRegistry.ContractorAgreementId,
                LanguageCode = "ar",
                Category = "Confidentiality",
                Title = "السرية",
                BodyTemplate = "يوافق {{ContractorName}} على الحفاظ على سرية جميع {{ConfidentialInformation}} الخاصة بـ {{ClientName}} وعدم الإفصاح عنها لأطراف ثالثة.",
                IsOptional = false,
                IsDefaultSelected = true,
                IsArchived = false,
                SortOrder = 6
            },
            new Clause
            {
                Id = 71,
                ContractType = ContractTypeRegistry.ContractorAgreementId,
                LanguageCode = "ar",
                Category = "Liability",
                Title = "تحديد المسؤولية",
                BodyTemplate = "لا يتحمل أي من الطرفين مسؤولية الأضرار غير المباشرة أو العرضية أو التبعية الناشئة عن هذه الاتفاقية.",
                IsOptional = false,
                IsDefaultSelected = true,
                IsArchived = false,
                SortOrder = 7
            },
            new Clause
            {
                Id = 72,
                ContractType = ContractTypeRegistry.ContractorAgreementId,
                LanguageCode = "ar",
                Category = "Indemnification",
                Title = "التعويض",
                BodyTemplate = "يوافق {{ContractorName}} على تعويض {{ClientName}} وحمايتها من المطالبات الناشئة عن إهمال {{ContractorName}} أو سوء سلوكه المتعمد.",
                IsOptional = false,
                IsDefaultSelected = true,
                IsArchived = false,
                SortOrder = 8
            },
            new Clause
            {
                Id = 73,
                ContractType = ContractTypeRegistry.ContractorAgreementId,
                LanguageCode = "ar",
                Category = "Governing Law",
                Title = "القانون الواجب التطبيق",
                BodyTemplate = "تخضع هذه الاتفاقية لقوانين الاختصاص القضائي التالي: {{GoverningLaw}}.",
                NeedsLegalReview = true,
                IsOptional = false,
                IsDefaultSelected = true,
                IsArchived = false,
                SortOrder = 9
            },
            new Clause
            {
                Id = 74,
                ContractType = ContractTypeRegistry.ContractorAgreementId,
                LanguageCode = "ar",
                Category = "Miscellaneous",
                Title = "الاتفاقية الكاملة / قابلية الفصل",
                BodyTemplate = "تشكل هذه الاتفاقية الاتفاق الكامل بين الطرفين. وإذا تبين أن أي بند غير صالح، يظل باقي الاتفاقية ساري المفعول بالكامل.",
                IsOptional = false,
                IsDefaultSelected = true,
                IsArchived = false,
                SortOrder = 10
            },
            new Clause
            {
                Id = 75,
                ContractType = ContractTypeRegistry.ConsultingAgreementId,
                LanguageCode = "ar",
                Category = "Services",
                Title = "الخدمات",
                BodyTemplate = "يوافق {{ConsultantName}} على تقديم خدمات استشارية إلى {{ClientName}} فيما يتعلق بـ {{Purpose}} كما هو موصوف في هذه الاتفاقية.",
                IsOptional = false,
                IsDefaultSelected = true,
                IsArchived = false,
                SortOrder = 1
            },
            new Clause
            {
                Id = 76,
                ContractType = ContractTypeRegistry.ConsultingAgreementId,
                LanguageCode = "ar",
                Category = "Compensation",
                Title = "الأتعاب والمصاريف",
                BodyTemplate = "يدفع {{ClientName}} إلى {{ConsultantName}} أتعاب الاستشارة حسب الاتفاق. ويمكن استرداد المصاريف المعقولة بموافقة مسبقة.",
                IsOptional = false,
                IsDefaultSelected = true,
                IsArchived = false,
                SortOrder = 2
            },
            new Clause
            {
                Id = 77,
                ContractType = ContractTypeRegistry.ConsultingAgreementId,
                LanguageCode = "ar",
                Category = "Term",
                Title = "المدة والإنهاء",
                BodyTemplate = "تبدأ هذه الاتفاقية في {{EffectiveDate}} وتستمر لمدة {{TermMonths}} شهراً ما لم يتم إنهاؤها مبكراً من قبل أي من الطرفين بإشعار كتابي.",
                IsOptional = false,
                IsDefaultSelected = true,
                IsArchived = false,
                SortOrder = 3
            },
            new Clause
            {
                Id = 78,
                ContractType = ContractTypeRegistry.ConsultingAgreementId,
                LanguageCode = "ar",
                Category = "Status",
                Title = "علاقة المتعاقد المستقل",
                BodyTemplate = "{{ConsultantName}} متعاقد مستقل وليس موظفاً لدى {{ClientName}}. وليس لـ {{ConsultantName}} صلاحية لإلزام {{ClientName}}.",
                IsOptional = false,
                IsDefaultSelected = true,
                IsArchived = false,
                SortOrder = 4
            },
            new Clause
            {
                Id = 79,
                ContractType = ContractTypeRegistry.ConsultingAgreementId,
                LanguageCode = "ar",
                Category = "Confidentiality",
                Title = "السرية",
                BodyTemplate = "يوافق {{ConsultantName}} على الحفاظ على سرية جميع {{ConfidentialInformation}} الخاصة بـ {{ClientName}} وعدم الإفصاح عنها لأطراف ثالثة باستثناء ما يقتضيه القانون.",
                IsOptional = false,
                IsDefaultSelected = true,
                IsArchived = false,
                SortOrder = 5
            },
            new Clause
            {
                Id = 80,
                ContractType = ContractTypeRegistry.ConsultingAgreementId,
                LanguageCode = "ar",
                Category = "Intellectual Property",
                Title = "الملكية الفكرية",
                BodyTemplate = "تكون جميع التسليمات والأعمال التي ينشئها {{ConsultantName}} بموجب هذه الاتفاقية مملوكة لـ {{ClientName}} عند السداد الكامل.",
                IsOptional = false,
                IsDefaultSelected = true,
                IsArchived = false,
                SortOrder = 6
            },
            new Clause
            {
                Id = 81,
                ContractType = ContractTypeRegistry.ConsultingAgreementId,
                LanguageCode = "ar",
                Category = "Non-Solicitation",
                Title = "عدم الاستقطاب",
                BodyTemplate = "خلال مدة الاتفاقية ولمدة سنة بعدها، لا يجوز لـ {{ConsultantName}} استقطاب موظفي {{ClientName}} أو عملائها.",
                IsOptional = true,
                IsDefaultSelected = false,
                IsArchived = false,
                SortOrder = 7
            },
            new Clause
            {
                Id = 82,
                ContractType = ContractTypeRegistry.ConsultingAgreementId,
                LanguageCode = "ar",
                Category = "Liability",
                Title = "تحديد المسؤولية",
                BodyTemplate = "لا يتحمل أي من الطرفين مسؤولية الأضرار غير المباشرة أو العرضية أو التبعية الناشئة عن هذه الاتفاقية.",
                IsOptional = false,
                IsDefaultSelected = true,
                IsArchived = false,
                SortOrder = 8
            },
            new Clause
            {
                Id = 83,
                ContractType = ContractTypeRegistry.ConsultingAgreementId,
                LanguageCode = "ar",
                Category = "Governing Law",
                Title = "القانون الواجب التطبيق",
                BodyTemplate = "تخضع هذه الاتفاقية لقوانين الاختصاص القضائي التالي: {{GoverningLaw}}.",
                NeedsLegalReview = true,
                IsOptional = false,
                IsDefaultSelected = true,
                IsArchived = false,
                SortOrder = 9
            },
            new Clause
            {
                Id = 84,
                ContractType = ContractTypeRegistry.ConsultingAgreementId,
                LanguageCode = "ar",
                Category = "Miscellaneous",
                Title = "أحكام متفرقة",
                BodyTemplate = "تشكل هذه الاتفاقية الاتفاق الكامل بين الطرفين. ويجب أن تكون أي تعديلات كتابية وموقعة من الطرفين.",
                IsOptional = false,
                IsDefaultSelected = true,
                IsArchived = false,
                SortOrder = 10
            }

        );
    }
}
