namespace Simple.Finance.WebApi.Controllers;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Simple.Finance.Importers;
using Simple.Finance.Importers.MT940;
using Simple.Finance.Importers.OFX;
using Simple.Finance.WebApi.AccountManagement;
using Simple.Finance.WebApi.DTOs;
using Simple.Finance.WebApi.Importing;
using System.IO;
using System.Linq;

/// <summary>
/// Statement import: reads a bank file and answers with the transactions it contains.
/// Nothing is written to the database and nothing is deduplicated — the parsed rows come
/// back in the very shape /api/transactions accepts, and what to keep is the client's call
/// </summary>
public class ImportController(ManagerCache managers) : AccountControllerBase(managers)
{
    /// <summary>
    /// Largest statement accepted, the same cap the MCP tool applies
    /// </summary>
    private const long maxFileSize = StatementImport.MaxFileSize;

    /// <summary>
    /// Parses an OFX statement (bank or credit card, XML or the older SGML form).
    /// Every row comes back as Paid, with the posted date on both dates and the
    /// FitId appended to the description, which is the only handle the client has
    /// to recognise a row it already imported
    /// </summary>
    [HttpPost("ofx")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(maxFileSize)]
    [ProducesResponseType(typeof(TransactionRequest[]), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public ActionResult<TransactionRequest[]> Ofx([FromForm] ImportRequest request)
    {
        var rejected = validate(request);
        if (rejected is not null) return rejected;

        var ofx = OfxFile.FromXML(readText(request.File!));
        if (ofx is null) return BadRequest("File is not an OFX statement");

        return TransactionImporter.FromOFX(ofx,
                                           request.WalletId,
                                           request.DefaultIncomeCategoryId,
                                           request.DefaultExpenseCategoryId)
                                  .Select(TransactionRequest.From)
                                  .ToArray();
    }

    /// <summary>
    /// Parses an MT940 statement. Every row comes back as Paid, with the entry date on
    /// both dates and the reference for the owner as the description; a 'D' mark makes
    /// the value negative
    /// </summary>
    [HttpPost("mt940")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(maxFileSize)]
    [ProducesResponseType(typeof(TransactionRequest[]), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status501NotImplemented)]
    public ActionResult<TransactionRequest[]> Mt940([FromForm] ImportRequest request)
    {
        var rejected = validate(request);
        if (rejected is not null) return rejected;

        var statement = MT940Parser.FromLines(readLines(request.File!));

        return TransactionImporter.FromMT940(statement,
                                             request.WalletId,
                                             request.DefaultIncomeCategoryId,
                                             request.DefaultExpenseCategoryId)
                                  .Select(TransactionRequest.From)
                                  .ToArray();
    }

    /// <summary>
    /// The wallet and the categories are checked here because the import never reaches the
    /// Manager: without this the client would only learn the ids are wrong one POST later
    /// </summary>
    private ActionResult? validate(ImportRequest request)
    {
        if (request.File is null || request.File.Length == 0) return BadRequest("'File' is required");

        var rejection = StatementImport.Validate(Manager,
                                                 request.WalletId,
                                                 request.DefaultIncomeCategoryId,
                                                 request.DefaultExpenseCategoryId);

        return rejection is null ? null : BadRequest(rejection);
    }

    private static string[] readLines(IFormFile file) => StatementImport.ReadLines(readBytes(file));

    private static string readText(IFormFile file) => StatementImport.ReadText(readBytes(file));

    private static byte[] readBytes(IFormFile file)
    {
        using var upload = file.OpenReadStream();
        using var buffer = new MemoryStream();
        upload.CopyTo(buffer);

        return buffer.ToArray();
    }
}
