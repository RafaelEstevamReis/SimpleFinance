namespace Simple.Finance.WebApi.Controllers;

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

    /// <summary>
    /// The statement split into the lines a line-oriented parser expects
    /// </summary>
    private static string[] readLines(IFormFile file) => StatementImport.ReadLines(readBytes(file));

    /// <summary>
    /// The statement as text, UTF-8 when it is valid and Latin1 when it is not
    /// </summary>
    private static string readText(IFormFile file) => StatementImport.ReadText(readBytes(file));

    /// <summary>
    /// The upload in memory: statements are capped at 512 KB, so there is no temp file
    /// </summary>
    private static byte[] readBytes(IFormFile file)
    {
        using var upload = file.OpenReadStream();
        using var buffer = new MemoryStream();
        upload.CopyTo(buffer);

        return buffer.ToArray();
    }
}
