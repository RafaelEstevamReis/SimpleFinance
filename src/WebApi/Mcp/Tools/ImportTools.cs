namespace Simple.Finance.WebApi.Mcp.Tools;

using ModelContextProtocol.Server;
using Simple.Finance.Importers;
using Simple.Finance.Importers.MT940;
using Simple.Finance.Importers.OFX;
using Simple.Finance.WebApi.AccountManagement;
using Simple.Finance.WebApi.DTOs;
using Simple.Finance.WebApi.Importing;
using System;
using System.ComponentModel;
using System.Linq;
using System.Security.Claims;

/// <summary>
/// Statement formats this service parses
/// </summary>
public enum StatementFormat
{
    Ofx,
    Mt940,
}

/// <summary>
/// Statement import: reads a bank file and answers with the transactions it contains.
/// Nothing is written and nothing is deduplicated
/// </summary>
[McpServerToolType]
public class ImportTools(ManagerCache managers, AccountWriteLock locks) : AccountToolsBase(managers, locks)
{
    [McpServerTool(Name = "parse_statement", Title = "Read a bank statement into transactions", ReadOnly = true, OpenWorld = false)]
    [Description("""
        Parses an OFX or MT940 statement and answers the rows it holds, in the very shape
        save_transaction takes. NOTHING IS STORED: if you do not call save_transaction for a row,
        it did not happen. Nothing is deduplicated either — every row carries the bank's own
        'externalIdentifier' (OFX only), so search the wallet over the statement's period first
        and drop the rows whose id is already there. The two default categories are picked by the
        sign the bank gave each row and each must sit on its own side of 'isExpense'; send 0 for
        both to leave the rows uncategorised, and then categorise them before saving, since a
        transaction with no category is refused. Content is the file itself, base64 encoded,
        up to 512 KB.
        """)]
    public StatementParseResult ParseStatement(ClaimsPrincipal? user,
        StatementFormat format,
        [Description("The statement file, base64 encoded")] string contentBase64,
        [Description("Wallet these movements belong to")] long walletId,
        [Description("Category for the rows that came in positive, 0 for none. Must not be an expense")] long defaultIncomeCategoryId = 0,
        [Description("Category for the rows that came in negative, 0 for none. Must be an expense")] long defaultExpenseCategoryId = 0)
    {
        byte[] bytes;
        try
        {
            bytes = Convert.FromBase64String(contentBase64);
        }
        catch (FormatException)
        {
            throw new ArgumentException("'contentBase64' is not valid base64");
        }
        if (bytes.Length == 0) throw new ArgumentException("'contentBase64' is empty");
        if (bytes.Length > StatementImport.MaxFileSize)
        {
            throw new ArgumentException($"Statement is larger than {StatementImport.MaxFileSize} bytes");
        }

        var manager = Read(user);
        var rejection = StatementImport.Validate(manager, walletId, defaultIncomeCategoryId, defaultExpenseCategoryId);
        if (rejection is not null) throw new InvalidOperationException(rejection);

        var rows = format switch
        {
            StatementFormat.Ofx => fromOfx(bytes, walletId, defaultIncomeCategoryId, defaultExpenseCategoryId),
            StatementFormat.Mt940 => fromMt940(bytes, walletId, defaultIncomeCategoryId, defaultExpenseCategoryId),
            _ => throw new InvalidOperationException($"Unknown statement format '{format}'"),
        };

        return new StatementParseResult
        {
            Count = rows.Length,
            Note = "Nothing was stored. Dedupe against what the wallet already holds, then call save_transaction for each row you keep",
            Rows = rows,
        };
    }

    private static TransactionRequest[] fromOfx(byte[] bytes, long walletId, long incomeCategoryId, long expenseCategoryId)
    {
        var ofx = OfxFile.FromXML(StatementImport.ReadText(bytes))
            ?? throw new InvalidOperationException("File is not an OFX statement");

        return [.. TransactionImporter.FromOFX(ofx, walletId, incomeCategoryId, expenseCategoryId).Select(TransactionRequest.From)];
    }

    private static TransactionRequest[] fromMt940(byte[] bytes, long walletId, long incomeCategoryId, long expenseCategoryId)
    {
        var statement = MT940Parser.FromLines(StatementImport.ReadLines(bytes));

        return [.. TransactionImporter.FromMT940(statement, walletId, incomeCategoryId, expenseCategoryId).Select(TransactionRequest.From)];
    }
}
