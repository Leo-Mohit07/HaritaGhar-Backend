using HaritaGhar.Domain.Common;

namespace HaritaGhar.Domain.Taxes;

// The numbers an Indian GST invoice needs. Within one state GST is split equally into CGST and SGST;
// across states the whole amount is IGST. Keeping the split here means invoices, receipts and reports
// can never disagree about how a total was taxed.
public sealed record TaxBreakdown(
    Money TaxableValue,
    Money Cgst,
    Money Sgst,
    Money Igst,
    Money TotalTax,
    Money Total,
    int RateBasisPoints);
