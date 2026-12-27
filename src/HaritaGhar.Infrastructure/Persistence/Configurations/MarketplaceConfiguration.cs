using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Customers;
using HaritaGhar.Domain.Marketplace;
using HaritaGhar.Domain.MasterData;
using HaritaGhar.Domain.Partners;
using HaritaGhar.Domain.Taxes;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HaritaGhar.Infrastructure.Persistence.Configurations;

internal sealed class PlantListingConfiguration : IEntityTypeConfiguration<PlantListing>
{
    public void Configure(EntityTypeBuilder<PlantListing> builder)
    {
        // The last line of defence against overselling, should any future code path skip the aggregate.
        builder.ToTable("plant_listings", Schemas.Marketplace, table =>
            table.HasCheckConstraint("ck_plant_listings_stock", "stock_quantity >= 0"));
        builder.HasKey(plant => plant.Id);

        builder.Property(plant => plant.Name).HasMaxLength(PlantListing.NameMaxLength).IsRequired();
        builder.Property(plant => plant.ScientificName).HasMaxLength(PlantListing.NameMaxLength);
        builder.Property(plant => plant.Description).HasMaxLength(PlantListing.DescriptionMaxLength).IsRequired();
        builder.Property(plant => plant.CategoryCode).HasColumnName("category").HasMaxLength(MasterItem.CodeMaxLength);
        builder.Property(plant => plant.Sunlight).HasConversion<string>().HasMaxLength(20);
        builder.Property(plant => plant.Watering).HasConversion<string>().HasMaxLength(20);
        builder.Property(plant => plant.Status).HasConversion<string>().HasMaxLength(20);

        // A complex property rather than a converter because browsing filters and sorts by the amount.
        builder.ComplexProperty(plant => plant.Price, price =>
        {
            price.Property(money => money.AmountInPaise).HasColumnName("price_in_paise");
            price.Property(money => money.Currency).HasColumnName("currency").HasMaxLength(3);
        });

        // Photos are always read and replaced together, so a PostgreSQL text[] beats a child table.
        builder.Ignore(plant => plant.PhotoUrls);
        builder.Property<string[]>("_photoUrls").HasColumnName("photo_urls").IsRequired();
        builder.Property<uint>("xmin").IsRowVersion();

        // Master data is shared by every module, so unlike other links between modules this one is a real
        // foreign key.
        builder.HasOne<PlantCategory>().WithMany()
            .HasForeignKey(plant => plant.CategoryCode).HasPrincipalKey(category => category.Code).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(plant => new { plant.PartnerId, plant.Status });
        builder.HasIndex(plant => new { plant.CategoryCode, plant.CreatedAtUtc })
            .HasFilter("status = 'Published'").HasDatabaseName("ix_plant_listings_browse");
    }
}

internal sealed class OrderConfiguration : IEntityTypeConfiguration<Order>
{
    public void Configure(EntityTypeBuilder<Order> builder)
    {
        builder.ToTable("orders", Schemas.Marketplace);
        builder.HasKey(order => order.Id);

        builder.Property(order => order.OrderNumber).HasMaxLength(Order.OrderNumberMaxLength).IsRequired();
        builder.Property(order => order.CustomerName).HasMaxLength(Customer.NameMaxLength).IsRequired();
        builder.Property(order => order.CustomerPhone).HasConversion(ValueConverters.PhoneNumber).HasMaxLength(PhoneNumber.MaxLength).IsRequired();
        builder.Property(order => order.SellerName).HasMaxLength(Partner.BusinessNameMaxLength).IsRequired();
        builder.Property(order => order.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(order => order.Total).HasConversion(ValueConverters.Rupees).HasColumnName("total_in_paise");
        builder.Property(order => order.TotalTax).HasConversion(ValueConverters.Rupees).HasColumnName("total_tax_in_paise");
        builder.Property<uint>("xmin").IsRowVersion();

        builder.ComplexProperty(order => order.DeliveryAddress, address =>
        {
            address.Property(item => item.Line1).HasColumnName("delivery_line1").HasMaxLength(CustomerAddress.LineMaxLength);
            address.Property(item => item.Line2).HasColumnName("delivery_line2").HasMaxLength(CustomerAddress.LineMaxLength);
            address.Property(item => item.Landmark).HasColumnName("delivery_landmark").HasMaxLength(CustomerAddress.LineMaxLength);
            address.Property(item => item.City).HasColumnName("delivery_city").HasMaxLength(CustomerAddress.CityMaxLength);
            address.Property(item => item.PostalCode).HasColumnName("delivery_postal_code").HasMaxLength(CustomerAddress.PostalCodeMaxLength);
            address.Property(item => item.Latitude).HasColumnName("delivery_latitude").HasPrecision(GeoCoordinate.Precision, GeoCoordinate.Scale);
            address.Property(item => item.Longitude).HasColumnName("delivery_longitude").HasPrecision(GeoCoordinate.Precision, GeoCoordinate.Scale);
        });

        // Backstop for retried checkouts: two identical requests racing each other cannot both insert.
        builder.HasIndex(order => new { order.CustomerId, order.RequestId }).IsUnique();
        builder.HasIndex(order => order.OrderNumber).IsUnique();
        builder.HasIndex(order => new { order.CustomerId, order.PlacedAtUtc });
        builder.HasIndex(order => new { order.PartnerId, order.PlacedAtUtc });

        // Unpaid orders hold stock, so a customer gets one per seller at a time. The handler checks first for
        // a clear message; the index is what stops several checkouts sent at the same moment.
        builder.HasIndex(order => new { order.CustomerId, order.PartnerId }).IsUnique()
            .HasFilter("status = 'AwaitingPayment'").HasDatabaseName("ix_orders_one_unpaid_per_seller");

        // The expiry job polls this every minute, so it only indexes the few orders still unpaid.
        builder.HasIndex(order => order.PaymentDueAtUtc)
            .HasFilter("status = 'AwaitingPayment'").HasDatabaseName("ix_orders_awaiting_payment");

        builder.HasMany(order => order.Items).WithOne().HasForeignKey(item => item.OrderId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(order => order.Items).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class OrderItemConfiguration : IEntityTypeConfiguration<OrderItem>
{
    public void Configure(EntityTypeBuilder<OrderItem> builder)
    {
        builder.ToTable("order_items", Schemas.Marketplace);
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Id).ValueGeneratedNever();

        builder.Property(item => item.PlantName).HasMaxLength(PlantListing.NameMaxLength).IsRequired();
        builder.Property(item => item.PhotoUrl).HasMaxLength(PartnerDocument.UrlMaxLength);
        builder.Property(item => item.HsnCode).HasMaxLength(TaxRule.HsnMaxLength);
        builder.Property(item => item.UnitPrice).HasConversion(ValueConverters.Rupees).HasColumnName("unit_price_in_paise");
        builder.Property(item => item.LineTotal).HasConversion(ValueConverters.Rupees).HasColumnName("line_total_in_paise");
        builder.Property(item => item.TaxableValue).HasConversion(ValueConverters.Rupees).HasColumnName("taxable_value_in_paise");
        builder.Property(item => item.Cgst).HasConversion(ValueConverters.Rupees).HasColumnName("cgst_in_paise");
        builder.Property(item => item.Sgst).HasConversion(ValueConverters.Rupees).HasColumnName("sgst_in_paise");
        builder.Property(item => item.Igst).HasConversion(ValueConverters.Rupees).HasColumnName("igst_in_paise");
        builder.Ignore(item => item.TotalTax);

        // Same module, same schema, so a real foreign key is fine here. Restrict, because listings are
        // archived and never deleted once they have been sold.
        builder.HasOne<PlantListing>().WithMany().HasForeignKey(item => item.PlantId).OnDelete(DeleteBehavior.Restrict);
    }
}
