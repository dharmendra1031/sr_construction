using SRConstruction.Api.Contracts;

namespace SRConstruction.Api.Services;

public static class InvoiceTaxCalculator
{
    public static decimal RoundMoney(decimal amount) =>
        decimal.Round(amount, 2, MidpointRounding.AwayFromZero);

    public static InvoiceTaxLineResponse CalculateLine(
        int sourceLineId, string hsnSac, decimal taxableAmount,
        decimal rate, string mode)
    {
        var cgst = 0m;
        var sgst = 0m;
        var igst = 0m;
        if (mode == "IntraState")
        {
            cgst = RoundMoney(taxableAmount * rate / 200m);
            sgst = RoundMoney(taxableAmount * rate / 200m);
        }
        else if (mode == "InterState")
        {
            igst = RoundMoney(taxableAmount * rate / 100m);
        }

        var tax = cgst + sgst + igst;
        return new InvoiceTaxLineResponse(sourceLineId, hsnSac,
            taxableAmount, rate, cgst, sgst, igst, tax,
            taxableAmount + tax);
    }

    public static decimal EstimatedWithholding(decimal taxableBase, decimal tdsRate) =>
        RoundMoney(taxableBase * tdsRate / 100m);
}
