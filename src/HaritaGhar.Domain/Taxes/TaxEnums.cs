namespace HaritaGhar.Domain.Taxes;

// Inclusive: the listed price already contains GST (typical for plants and retail goods shown to
// consumers). Exclusive: GST is added on top (typical for B2B rentals and service contracts).
public enum TaxTreatment
{
    Inclusive = 1,
    Exclusive = 2
}

// What kind of sale a rule is meant for, so the admin panel can offer only sensible rules when a
// product, rental or maintenance contract is set up.
public enum TaxAppliesTo
{
    Goods = 1,
    Service = 2,
    Rental = 3,
    Contract = 4
}
