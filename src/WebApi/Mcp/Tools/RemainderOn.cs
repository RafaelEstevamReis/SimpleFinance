namespace Simple.Finance.WebApi.Mcp.Tools;

/// <summary>
/// Where the cents left over by a division land when a total is split into installments.
/// Which one is right is the bank's convention, not a preference: ask the person
/// </summary>
public enum RemainderOn
{
    /// <summary>
    /// The first installment carries the remainder — the common form when the issuer charges the
    /// odd cents up front
    /// </summary>
    First,
    /// <summary>
    /// The last installment carries it, which is what most Brazilian card issuers do
    /// </summary>
    Last,
}
