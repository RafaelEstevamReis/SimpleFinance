namespace Simple.Finance.WebApi.Mcp;

/// <summary>
/// Base for every tool type that works on the finance data of the authenticated account.
/// It is the MCP counterpart of AccountControllerBase: the SDK hands the authenticated
/// ClaimsPrincipal to the tool, and resolving its Key is what creates (and initializes)
/// that account's Manager
/// </summary>
public abstract class AccountToolsBase(ManagerCache managers, AccountWriteLock locks)
{
    /// <summary>
    /// Key of the account behind the call. There is no tool without one: the Key is the whole
    /// credential, and it is also the name of that account's database file
    /// </summary>
    protected static Guid KeyOf(ClaimsPrincipal? user)
        => (user ?? throw new InvalidOperationException("Request is not authenticated")).GetAccountKey();

    /// <summary>
    /// Manager of the account behind the call, for reading
    /// </summary>
    protected Manager Read(ClaimsPrincipal? user) => managers.GetFor(KeyOf(user));

    /// <summary>
    /// Runs a write on the account behind the call, holding that account's write gate
    /// </summary>
    protected T Write<T>(ClaimsPrincipal? user, Func<Manager, T> write)
    {
        var accountKey = KeyOf(user);
        var manager = managers.GetFor(accountKey);

        using var gate = locks.Enter(accountKey);
        return write(manager);
    }
}
