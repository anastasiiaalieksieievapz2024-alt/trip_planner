using Kpz.Lab2.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Kpz.Lab2.Data;

// Довідник категорій поїздок із наперед заданими значеннями для тестових даних.
internal sealed class TripCategoryConfiguration : IEntityTypeConfiguration<TripCategory>
{
    public void Configure(EntityTypeBuilder<TripCategory> entity)
    {
        entity.ToTable("TripCategories");
        entity.HasKey(x => x.TripCategoryId);
        entity.Property(x => x.TripCategoryId).UseIdentityColumn();
        entity.Property(x => x.Name).HasMaxLength(80).IsRequired();
        entity.Property(x => x.Description).HasMaxLength(300).IsRequired();
        entity.HasIndex(x => x.Name).IsUnique().HasDatabaseName("UX_TripCategories_Name");
        entity.HasData(
            new TripCategory { TripCategoryId = 1, Name = "City break", Description = "Коротка міська подорож" },
            new TripCategory { TripCategoryId = 2, Name = "Beach", Description = "Відпочинок біля моря або океану" },
            new TripCategory { TripCategoryId = 3, Name = "Adventure", Description = "Активна подорож із пригодами" },
            new TripCategory { TripCategoryId = 4, Name = "Cultural", Description = "Мистецтво, культура та історія" },
            new TripCategory { TripCategoryId = 5, Name = "Family", Description = "Подорож для всієї родини" });
    }
}

internal sealed class RouteConfiguration : IEntityTypeConfiguration<Route>
{
    public void Configure(EntityTypeBuilder<Route> entity)
    {
        entity.ToTable("Routes");
        entity.HasKey(x => x.RouteId);
        entity.Property(x => x.RouteId).UseIdentityColumn();
        entity.Property(x => x.Name).HasMaxLength(150).IsRequired();
        entity.Property(x => x.Description).HasMaxLength(2000);
        entity.Property(x => x.CreatedAt).HasColumnType("datetime2").HasDefaultValueSql("SYSUTCDATETIME()");
        entity.HasOne(x => x.Owner).WithMany(x => x.Routes).HasForeignKey(x => x.OwnerId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("FK_Routes_Users_OwnerId");
        entity.HasOne(x => x.Trip).WithOne(x => x.Route).HasForeignKey<Route>(x => x.TripId)
            .OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_Routes_Trips_TripId");
        entity.HasIndex(x => x.TripId).IsUnique().HasFilter("[TripId] IS NOT NULL")
            .HasDatabaseName("UX_Routes_TripId");
        entity.HasIndex(x => new { x.IsShared, x.CreatedAt }).HasDatabaseName("IX_Routes_IsShared_CreatedAt");
        entity.HasIndex(x => x.OwnerId).HasDatabaseName("IX_Routes_OwnerId");
    }
}

internal sealed class RoutePointConfiguration : IEntityTypeConfiguration<RoutePoint>
{
    public void Configure(EntityTypeBuilder<RoutePoint> entity)
    {
        entity.ToTable("RoutePoints", table => table.HasCheckConstraint(
            "CK_RoutePoints_DateRange", "[EndDateTime] >= [StartDateTime]"));
        entity.HasKey(x => x.RoutePointId);
        entity.Property(x => x.RoutePointId).UseIdentityColumn();
        entity.Property(x => x.Title).HasMaxLength(200).IsRequired();
        entity.Property(x => x.Description).HasMaxLength(2000);
        entity.Property(x => x.Address).HasMaxLength(400);
        entity.Property(x => x.StartDateTime).HasColumnType("datetime2");
        entity.Property(x => x.EndDateTime).HasColumnType("datetime2");
        entity.Property(x => x.Latitude).HasPrecision(9, 6);
        entity.Property(x => x.Longitude).HasPrecision(9, 6);
        entity.HasOne(x => x.Route).WithMany(x => x.Points).HasForeignKey(x => x.RouteId)
            .OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_RoutePoints_Routes_RouteId");
        entity.HasOne(x => x.Type).WithMany().HasForeignKey(x => x.ItineraryItemTypeId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("FK_RoutePoints_ItineraryItemTypes_TypeId");
        entity.HasIndex(x => new { x.RouteId, x.Sequence }).IsUnique()
            .HasDatabaseName("UX_RoutePoints_RouteId_Sequence");
    }
}

// Довідник типів пунктів маршруту, на який посилаються записи ItineraryItems.
internal sealed class ItineraryItemTypeConfiguration : IEntityTypeConfiguration<ItineraryItemType>
{
    public void Configure(EntityTypeBuilder<ItineraryItemType> entity)
    {
        entity.ToTable("ItineraryItemTypes");
        entity.HasKey(x => x.ItineraryItemTypeId);
        entity.Property(x => x.ItineraryItemTypeId).UseIdentityColumn();
        entity.Property(x => x.Name).HasMaxLength(40).IsRequired();
        entity.HasIndex(x => x.Name).IsUnique().HasDatabaseName("UX_ItineraryItemTypes_Name");
        entity.HasData(
            new ItineraryItemType { ItineraryItemTypeId = 1, Name = "Transport" },
            new ItineraryItemType { ItineraryItemTypeId = 2, Name = "Accommodation" },
            new ItineraryItemType { ItineraryItemTypeId = 3, Name = "Transfer" },
            new ItineraryItemType { ItineraryItemTypeId = 4, Name = "Activity" },
            new ItineraryItemType { ItineraryItemTypeId = 5, Name = "Meal" });
    }
}

// Налаштування користувача: обов’язкові поля, унікальна електронна адреса та дата створення за UTC.
internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> entity)
    {
        entity.ToTable("Users");
        entity.HasKey(x => x.UserId);
        entity.Property(x => x.UserId).UseIdentityColumn();
        entity.Property(x => x.FullName).HasMaxLength(150).IsRequired();
        entity.Property(x => x.Email).HasMaxLength(254).IsRequired();
        entity.Property(x => x.Auth0Subject).HasMaxLength(200).UseCollation("Latin1_General_100_BIN2");
        entity.HasIndex(x => x.Auth0Subject).IsUnique().HasFilter("[Auth0Subject] IS NOT NULL")
            .HasDatabaseName("UX_Users_Auth0Subject");
        entity.Property(x => x.PasswordHash).HasMaxLength(512).IsRequired();
        // Якщо дату не передано, SQL Server запише поточний час у форматі UTC.
        entity.Property(x => x.CreatedAt).HasColumnType("datetime2").HasDefaultValueSql("SYSUTCDATETIME()");
        entity.HasIndex(x => x.Email).IsUnique().HasDatabaseName("UX_Users_Email");
    }
}

// Налаштування поїздки, її категорії, власника та перевірки коректності дат.
internal sealed class TripConfiguration : IEntityTypeConfiguration<Trip>
{
    public void Configure(EntityTypeBuilder<Trip> entity)
    {
        entity.HasIndex(x => new { x.OwnerId, x.DemoNumber }).IsUnique().HasFilter("[DemoNumber] IS NOT NULL");
        entity.ToTable("Trips", table => table.HasCheckConstraint("CK_Trips_DateRange", "[EndDate] >= [StartDate]"));
        entity.HasKey(x => x.TripId);
        entity.Property(x => x.TripId).UseIdentityColumn();
        entity.Property(x => x.TripName).HasMaxLength(150).IsRequired();
        entity.Property(x => x.Destination).HasMaxLength(200).IsRequired();
        entity.HasOne(x => x.Category).WithMany(x => x.Trips).HasForeignKey(x => x.TripCategoryId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("FK_Trips_TripCategories_TripCategoryId");
        entity.HasOne(x => x.SourceRoute).WithMany().HasForeignKey(x => x.SourceRouteId)
            .OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_Trips_Routes_SourceRouteId");
        entity.HasIndex(x => x.SourceRouteId).HasDatabaseName("IX_Trips_SourceRouteId");
        entity.Property(x => x.StartDate).HasColumnType("date").IsRequired();
        entity.Property(x => x.EndDate).HasColumnType("date").IsRequired();
        entity.Property(x => x.Description).HasMaxLength(2000);
        entity.Property(x => x.PlanningNotes).HasMaxLength(1000);
        entity.Property(x => x.RowVersion).IsRowVersion();
        // RowVersion змінюється SQL Server після кожного оновлення й використовується для перевірки конкурентності.
        entity.HasOne(x => x.Owner).WithMany(x => x.OwnedTrips).HasForeignKey(x => x.OwnerId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("FK_Trips_Users_OwnerId");
        entity.HasIndex(x => x.OwnerId).HasDatabaseName("IX_Trips_OwnerId");
        entity.HasIndex(x => new { x.OwnerId, x.StartDate }).HasDatabaseName("IX_Trips_OwnerId_StartDate");
    }
}

// Зв’язок багато-до-багатьох між користувачами й поїздками з роллю учасника.
internal sealed class TripMemberConfiguration : IEntityTypeConfiguration<TripMember>
{
    public void Configure(EntityTypeBuilder<TripMember> entity)
    {
        entity.ToTable("TripMembers", table => table.HasCheckConstraint(
            "CK_TripMembers_Role", "[Role] IN ('Owner', 'Participant', 'Observer')"));
        entity.HasIndex(x => x.TripId).IsUnique().HasFilter("[Role] = N'Owner'")
            .HasDatabaseName("UX_TripMembers_TripId_Owner");
        entity.HasKey(x => new { x.TripId, x.UserId });
        entity.Property(x => x.Role).HasMaxLength(30).IsRequired();
        entity.Property(x => x.JoinedAt).HasColumnType("datetime2").HasDefaultValueSql("SYSUTCDATETIME()");
        // Членство видаляється разом із поїздкою, а користувача захищаємо від випадкового видалення.
        entity.HasOne(x => x.Trip).WithMany(x => x.Members).HasForeignKey(x => x.TripId)
            .OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_TripMembers_Trips_TripId");
        entity.HasOne(x => x.User).WithMany(x => x.TripMemberships).HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("FK_TripMembers_Users_UserId");
        entity.HasIndex(x => x.UserId).HasDatabaseName("IX_TripMembers_UserId");
        entity.HasIndex(x => new { x.TripId, x.Role }).HasDatabaseName("IX_TripMembers_TripId_Role");
        entity.HasIndex(x => new { x.TripId, x.JoinedAt }).HasDatabaseName("IX_TripMembers_TripId_JoinedAt");
    }
}

internal sealed class TripCommentConfiguration : IEntityTypeConfiguration<TripComment>
{
    public void Configure(EntityTypeBuilder<TripComment> entity)
    {
        entity.ToTable("TripComments");
        entity.HasKey(x => x.TripCommentId);
        entity.Property(x => x.TripCommentId).UseIdentityColumn();
        entity.Property(x => x.Content).HasMaxLength(2000).IsRequired();
        entity.Property(x => x.CreatedAt).HasColumnType("datetime2").HasDefaultValueSql("SYSUTCDATETIME()");
        entity.Property(x => x.UpdatedAt).HasColumnType("datetime2");
        entity.HasOne(x => x.Trip).WithMany(x => x.Comments).HasForeignKey(x => x.TripId)
            .OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_TripComments_Trips_TripId");
        entity.HasOne(x => x.User).WithMany(x => x.TripComments).HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("FK_TripComments_Users_UserId");
        entity.HasIndex(x => new { x.TripId, x.CreatedAt }).HasDatabaseName("IX_TripComments_TripId_CreatedAt");
        entity.HasIndex(x => x.UserId).HasDatabaseName("IX_TripComments_UserId");
    }
}

internal sealed class RouteCommentConfiguration : IEntityTypeConfiguration<RouteComment>
{
    public void Configure(EntityTypeBuilder<RouteComment> entity)
    {
        entity.ToTable("RouteComments");
        entity.HasKey(x => x.RouteCommentId);
        entity.Property(x => x.RouteCommentId).UseIdentityColumn();
        entity.Property(x => x.Content).HasMaxLength(2000).IsRequired();
        entity.Property(x => x.CreatedAt).HasColumnType("datetime2").HasDefaultValueSql("SYSUTCDATETIME()");
        entity.Property(x => x.UpdatedAt).HasColumnType("datetime2");
        entity.HasOne(x => x.Route).WithMany().HasForeignKey(x => x.RouteId)
            .OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_RouteComments_Routes_RouteId");
        entity.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("FK_RouteComments_Users_UserId");
        entity.HasIndex(x => new { x.RouteId, x.CreatedAt }).HasDatabaseName("IX_RouteComments_RouteId_CreatedAt");
    }
}

internal sealed class ItineraryItemCommentConfiguration : IEntityTypeConfiguration<ItineraryItemComment>
{
    public void Configure(EntityTypeBuilder<ItineraryItemComment> entity)
    {
        entity.ToTable("ItineraryItemComments", table => table.HasCheckConstraint(
            "CK_ItineraryItemComments_Target",
            "([ItineraryItemId] IS NULL AND [RoutePointId] IS NOT NULL) OR ([ItineraryItemId] IS NOT NULL AND [RoutePointId] IS NULL)"));
        entity.HasKey(x => x.ItineraryItemCommentId);
        entity.Property(x => x.ItineraryItemCommentId).UseIdentityColumn();
        entity.Property(x => x.Content).HasMaxLength(2000).IsRequired();
        entity.Property(x => x.CreatedAt).HasColumnType("datetime2").HasDefaultValueSql("SYSUTCDATETIME()");
        entity.Property(x => x.UpdatedAt).HasColumnType("datetime2");
        entity.HasOne(x => x.ItineraryItem).WithMany().HasForeignKey(x => x.ItineraryItemId)
            .OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_ItineraryItemComments_ItineraryItems_ItemId");
        entity.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("FK_ItineraryItemComments_Users_UserId");
        entity.HasOne(x => x.RoutePoint).WithMany().HasForeignKey(x => x.RoutePointId)
            .OnDelete(DeleteBehavior.NoAction).HasConstraintName("FK_ItineraryItemComments_RoutePoints_RoutePointId");
        entity.HasIndex(x => new { x.ItineraryItemId, x.CreatedAt }).HasDatabaseName("IX_ItineraryItemComments_ItemId_CreatedAt");
    }
}

// Пункт маршруту належить поїздці та має тип, часові межі й координати.
internal sealed class ItineraryItemConfiguration : IEntityTypeConfiguration<ItineraryItem>
{
    public void Configure(EntityTypeBuilder<ItineraryItem> entity)
    {
        entity.ToTable("ItineraryItems", table => table.HasCheckConstraint(
            "CK_ItineraryItems_DateRange", "[EndDateTime] >= [StartDateTime]"));
        entity.HasKey(x => x.ItemId);
        entity.Property(x => x.ItemId).UseIdentityColumn();
        entity.Property(x => x.Title).HasMaxLength(200).IsRequired();
        entity.Property(x => x.Description).HasMaxLength(2000);
        entity.Property(x => x.StartDateTime).HasColumnType("datetime2").IsRequired();
        entity.Property(x => x.EndDateTime).HasColumnType("datetime2").IsRequired();
        entity.Property(x => x.Address).HasMaxLength(400);
        entity.Property(x => x.Latitude).HasPrecision(9, 6);
        entity.Property(x => x.Longitude).HasPrecision(9, 6);
        entity.HasOne(x => x.Trip).WithMany(x => x.ItineraryItems).HasForeignKey(x => x.TripId)
            .OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_ItineraryItems_Trips_TripId");
        entity.HasOne(x => x.Type).WithMany(x => x.Items).HasForeignKey(x => x.ItineraryItemTypeId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("FK_ItineraryItems_ItineraryItemTypes_ItineraryItemTypeId");
        entity.HasIndex(x => new { x.TripId, x.StartDateTime }).HasDatabaseName("IX_ItineraryItems_TripId_StartDateTime");
        entity.HasIndex(x => new { x.TripId, x.EndDateTime }).HasDatabaseName("IX_ItineraryItems_TripId_EndDateTime");
    }
}

// Бронювання пов’язане з пунктом маршруту; ціна не може бути від’ємною.
internal sealed class BookingConfiguration : IEntityTypeConfiguration<Booking>
{
    public void Configure(EntityTypeBuilder<Booking> entity)
    {
        entity.ToTable("Bookings", table => table.HasCheckConstraint("CK_Bookings_Price", "[Price] >= 0"));
        entity.HasKey(x => x.BookingId);
        entity.Property(x => x.BookingId).UseIdentityColumn();
        entity.Property(x => x.BookingNumber).HasMaxLength(100).IsRequired();
        entity.Property(x => x.Provider).HasMaxLength(150).IsRequired();
        entity.Property(x => x.BookingDate).HasColumnType("datetime2").IsRequired();
        entity.Property(x => x.Price).HasPrecision(18, 2).IsRequired();
        entity.Property(x => x.Status).HasMaxLength(30).IsRequired();
        entity.Property(x => x.ConfirmationDetails).HasMaxLength(2000);
        entity.HasOne(x => x.Item).WithMany(x => x.Bookings).HasForeignKey(x => x.ItemId)
            .OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_Bookings_ItineraryItems_ItemId");
        entity.HasIndex(x => x.ItemId).HasDatabaseName("IX_Bookings_ItemId");
        entity.HasIndex(x => x.BookingNumber).HasDatabaseName("IX_Bookings_BookingNumber");
    }
}

// Документи зберігають метадані файлів і видаляються разом із поїздкою.
internal sealed class TripDocumentConfiguration : IEntityTypeConfiguration<TripDocument>
{
    public void Configure(EntityTypeBuilder<TripDocument> entity)
    {
        entity.ToTable("TripDocuments");
        entity.HasKey(x => x.DocumentId);
        entity.Property(x => x.DocumentId).UseIdentityColumn();
        entity.Property(x => x.DocumentName).HasMaxLength(200).IsRequired();
        entity.Property(x => x.DocumentType).HasMaxLength(50).IsRequired();
        entity.Property(x => x.FilePath).HasMaxLength(1000).IsRequired();
        entity.Property(x => x.IsRequired).IsRequired();
        entity.Property(x => x.ExpirationDate).HasColumnType("date");
        entity.HasOne(x => x.Trip).WithMany(x => x.Documents).HasForeignKey(x => x.TripId)
            .OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_TripDocuments_Trips_TripId");
        entity.HasIndex(x => x.TripId).HasDatabaseName("IX_TripDocuments_TripId");
    }
}
