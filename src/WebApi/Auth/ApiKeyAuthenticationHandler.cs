namespace Simple.Finance.WebApi.Auth;

/// <summary>
/// Authenticates a request by the account Key, sent either on the
/// <see cref="ApiKeyDefaults.HeaderName"/> header or as an
/// <see cref="ApiKeyDefaults.BearerScheme"/> token on the Authorization header.
/// The Key is the whole credential: holding it grants full access to that account's database
/// </summary>
public class ApiKeyAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    /// <summary>
    /// Where the Keys live: every request is resolved against the management database
    /// </summary>
    private readonly ManagementDb management;

    /// <summary>
    /// Takes the management database, the only place where a Key can be resolved into an account
    /// </summary>
    public ApiKeyAuthenticationHandler(IOptionsMonitor<AuthenticationSchemeOptions> options,
                                       ILoggerFactory logger,
                                       UrlEncoder encoder,
                                       ManagementDb management)
        : base(options, logger, encoder)
    {
        this.management = management;
    }

    /// <summary>
    /// Resolves the Key the request carries into the account identity. A request with no Key at
    /// all is NoResult, leaving the answer to the fallback policy; a Key that is present but
    /// empty, malformed, unknown or disabled fails. A successful one stamps LastAccess
    /// </summary>
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var (source, rawKey) = readKey();
        if (source is null) return Task.FromResult(AuthenticateResult.NoResult());

        if (string.IsNullOrWhiteSpace(rawKey))
        {
            return Task.FromResult(AuthenticateResult.Fail($"'{source}' is empty"));
        }
        if (!Guid.TryParse(rawKey, out var accountKey))
        {
            return Task.FromResult(AuthenticateResult.Fail($"'{source}' is not a valid Key"));
        }

        var account = management.GetAccount(accountKey);
        if (account is null)
        {
            Logger.LogWarning("Rejected unknown Key from {RemoteIp}", Request.HttpContext.Connection.RemoteIpAddress);
            return Task.FromResult(AuthenticateResult.Fail("Unknown Key"));
        }
        if (!account.IsEnabled)
        {
            Logger.LogWarning("Rejected disabled account {AccountKey}", account.Key);
            return Task.FromResult(AuthenticateResult.Fail("Account is disabled"));
        }

        management.TouchLastAccess(account.Key);

        var identity = new ClaimsIdentity(
        [
            new Claim(ApiKeyDefaults.AccountKeyClaim, account.Key.ToString("D")),
            new Claim(ClaimTypes.Name, account.Name),
        ], Scheme.Name);

        var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name);
        return Task.FromResult(AuthenticateResult.Success(ticket));
    }

    /// <summary>
    /// The Key as the request carried it, and the header it came on for the error message.
    /// A null source means the request carries no Key at all, which is not a failure:
    /// another scheme, or the fallback policy, answers for it
    /// </summary>
    private (string? source, string? rawKey) readKey()
    {
        if (Request.Headers.TryGetValue(ApiKeyDefaults.HeaderName, out var keyHeader))
        {
            return (ApiKeyDefaults.HeaderName, keyHeader.ToString());
        }

        var authorization = Request.Headers.Authorization.ToString();
        if (authorization.StartsWith(ApiKeyDefaults.BearerScheme + " ", StringComparison.OrdinalIgnoreCase))
        {
            return ("Authorization", authorization.Substring(ApiKeyDefaults.BearerScheme.Length + 1).Trim());
        }

        return (null, null);
    }
}
