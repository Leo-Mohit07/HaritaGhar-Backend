using HaritaGhar.Domain.Common;
using HaritaGhar.Domain.Customers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HaritaGhar.Infrastructure.Persistence.Configurations;

internal sealed class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.ToTable("customers", Schemas.Customers);
        builder.HasKey(customer => customer.Id);

        builder.Property(customer => customer.PhoneNumber).HasConversion(ValueConverters.PhoneNumber).HasMaxLength(PhoneNumber.MaxLength).IsRequired();
        builder.Property(customer => customer.Email).HasConversion(ValueConverters.Email!).HasMaxLength(Email.MaxLength);
        builder.Property(customer => customer.FullName).HasMaxLength(Customer.NameMaxLength).IsRequired();
        builder.Property(customer => customer.ProfilePhotoUrl).HasMaxLength(1000);
        builder.Property(customer => customer.PreferredLanguage).HasConversion<string>().HasMaxLength(20);
        builder.Property(customer => customer.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property<uint>("xmin").IsRowVersion();

        // One customer profile per login. No foreign key to identity.users on purpose: modules only
        // reference each other by id so they can be split apart later without untangling constraints.
        builder.HasIndex(customer => customer.UserId).IsUnique();

        builder.HasMany(customer => customer.Addresses).WithOne().HasForeignKey(address => address.CustomerId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(customer => customer.Addresses).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class CustomerAddressConfiguration : IEntityTypeConfiguration<CustomerAddress>
{
    public void Configure(EntityTypeBuilder<CustomerAddress> builder)
    {
        builder.ToTable("customer_addresses", Schemas.Customers);
        builder.HasKey(address => address.Id);
        builder.Property(address => address.Id).ValueGeneratedNever();

        builder.Property(address => address.Label).HasMaxLength(CustomerAddress.LabelMaxLength).IsRequired();
        builder.Property(address => address.Type).HasConversion<string>().HasMaxLength(20);
        builder.Property(address => address.Line1).HasMaxLength(CustomerAddress.LineMaxLength).IsRequired();
        builder.Property(address => address.Line2).HasMaxLength(CustomerAddress.LineMaxLength);
        builder.Property(address => address.Landmark).HasMaxLength(CustomerAddress.LineMaxLength);
        builder.Property(address => address.City).HasMaxLength(CustomerAddress.CityMaxLength).IsRequired();
        builder.Property(address => address.PostalCode).HasMaxLength(CustomerAddress.PostalCodeMaxLength).IsRequired();
        builder.ComplexProperty(address => address.Location, location => location.MapCoordinate("location"));

        // Backstop for the aggregate rule: the database itself refuses a second default address.
        builder.HasIndex(address => address.CustomerId).IsUnique().HasFilter("is_default").HasDatabaseName("ix_customer_addresses_one_default");
    }
}
