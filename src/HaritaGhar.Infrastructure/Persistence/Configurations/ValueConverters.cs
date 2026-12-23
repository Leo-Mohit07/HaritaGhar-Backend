using HaritaGhar.Domain.Common;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace HaritaGhar.Infrastructure.Persistence.Configurations;

// Value objects that wrap a single string are stored as that string. Reading goes back through the
// factory so a value edited by hand in the database still has to pass the same normalisation rules.
internal static class ValueConverters
{
    public static readonly ValueConverter<PhoneNumber, string> PhoneNumber =
        new(phone => phone.Value, value => Domain.Common.PhoneNumber.Create(value).Value);

    public static readonly ValueConverter<Email, string> Email =
        new(email => email.Value, value => Domain.Common.Email.Create(value).Value);
}
