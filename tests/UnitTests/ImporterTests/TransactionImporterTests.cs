namespace UnitTests.ImporterTests;

using Simple.Finance.Importers;
using Simple.Finance.Importers.MT940;
using Simple.Finance.Importers.OFX;
using System;
using System.Linq;
using Xunit;

/// <summary>
/// What a statement turns into. The parsers have their own shape; this is about the one thing the
/// importer decides — the transaction a bank line becomes
/// </summary>
public class TransactionImporterTests
{
    private const long wallet = 7;
    private const long income = 1;
    private const long expense = 2;

    [Fact]
    public void FromOFX_DescribesTheRowWithoutRepeatingTheBankId()
    {
        var ofx = OfxFile.FromXML("""
            <OFX><BANKMSGSRSV1><STMTTRNRS><STMTRS><BANKTRANLIST>
              <STMTTRN><TRNTYPE>DEBIT</TRNTYPE><DTPOSTED>20260510</DTPOSTED><TRNAMT>-120.50</TRNAMT><FITID>FIT-1</FITID><NAME>Farmacia</NAME></STMTTRN>
            </BANKTRANLIST></STMTRS></STMTTRNRS></BANKMSGSRSV1></OFX>
            """);

        var row = TransactionImporter.FromOFX(ofx!, wallet, income, expense).Single();

        // The id belongs to ExternalIdentifier. Repeating it in the text made the same movement
        // typed by hand read as a different one, so a dedupe by description called it new
        Assert.Equal("Farmacia", row.Description);
        Assert.Equal("FIT-1", row.ExternalIdentifier);
        Assert.Equal(-120.50m, row.DueValue);
        Assert.Equal(expense, row.CategoryId);
    }

    [Fact]
    public void FromOFX_FallsBackToTheMemoAndThenToAMarker()
    {
        var ofx = OfxFile.FromXML("""
            <OFX><BANKMSGSRSV1><STMTTRNRS><STMTRS><BANKTRANLIST>
              <STMTTRN><TRNTYPE>CREDIT</TRNTYPE><DTPOSTED>20260511</DTPOSTED><TRNAMT>80.00</TRNAMT><FITID>FIT-2</FITID><MEMO>Estorno</MEMO></STMTTRN>
              <STMTTRN><TRNTYPE>CREDIT</TRNTYPE><DTPOSTED>20260512</DTPOSTED><TRNAMT>90.00</TRNAMT><FITID>FIT-3</FITID></STMTTRN>
            </BANKTRANLIST></STMTRS></STMTTRNRS></BANKMSGSRSV1></OFX>
            """);

        var rows = TransactionImporter.FromOFX(ofx!, wallet, income, expense).ToArray();

        // A description is required on save, so a line with no text at all still gets one
        Assert.Equal("Estorno", rows[0].Description);
        Assert.Equal("[?]", rows[1].Description);
        Assert.All(rows, row => Assert.Equal(income, row.CategoryId));
    }

    [Fact]
    public void FromMT940_DescribesTheRowWithTheTextAHumanReads()
    {
        var statement = MT940Parser.FromLines([
            ":20:STATEMENT",
            ":25:12345678",
            ":28C:1/1",
            ":60F:C260510BRL0,00",
            ":61:2605100510D120,00NTRFNONREF//REF1",
            ":86:PAGAMENTO FORNECEDOR NF 4411",
            ":62F:C260510BRL120,00",
        ]);

        var row = TransactionImporter.FromMT940(statement, wallet, income, expense).Single();

        // ':61:' carries only a 16-character reference; ':86:' is the description worth storing
        Assert.Equal("PAGAMENTO FORNECEDOR NF 4411", row.Description);
        Assert.Equal(-120m, row.DueValue);
        Assert.Equal(new DateTime(2026, 5, 10), row.DueDate.Date);
        Assert.Equal(expense, row.CategoryId);
    }
}
