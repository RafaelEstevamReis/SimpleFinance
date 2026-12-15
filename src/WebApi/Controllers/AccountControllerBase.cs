namespace Simple.Finance.WebApi.Controllers;

/// <summary>
/// Base for every controller that works on the finance data of the authenticated account.
/// Resolves the Key of the request into that account's <see cref="Manager"/>
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public abstract class AccountControllerBase(ManagerCache managers) : ControllerBase
{
    /// <summary>
    /// Resolved on first touch, so a request that reads no finance data opens no database
    /// </summary>
    private Manager? manager;

    /// <summary>
    /// Key of the authenticated account
    /// </summary>
    protected Guid AccountKey => User.GetAccountKey();

    /// <summary>
    /// Manager of the authenticated account, initialized on first touch
    /// </summary>
    protected Manager Manager => manager ??= managers.GetFor(AccountKey);
}
