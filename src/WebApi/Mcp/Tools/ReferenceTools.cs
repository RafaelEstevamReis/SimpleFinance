namespace Simple.Finance.WebApi.Mcp.Tools;

/// <summary>
/// Wallets, categories and people: everything a transaction points at
/// </summary>
[McpServerToolType]
public class ReferenceTools(ManagerCache managers, AccountWriteLock locks) : AccountToolsBase(managers, locks)
{
    [McpServerTool(Name = "get_reference_data", Title = "Wallets, categories and people", ReadOnly = true, OpenWorld = false)]
    [Description("""
        Every wallet, category and person in one call. Call it before writing: a transaction needs a
        wallet and a category, and the category is what decides the sign. Deleted ones come too,
        flagged; nothing filters by that.
        """)]
    public ReferenceDataResult GetReferenceData(ClaimsPrincipal? user)
    {
        var manager = Read(user);

        return new ReferenceDataResult
        {
            Wallets = [.. manager.GetWallets().Select(WalletResponse.From)],
            Categories = [.. manager.GetCategories().Select(CategoryResponse.From)],
            Persons = [.. manager.GetAllPersons().Select(PersonResponse.From)],
        };
    }

    [McpServerTool(Name = "save_wallet", Title = "Create or replace a wallet", Destructive = false, OpenWorld = false)]
    [Description("""
        Creates a wallet (id 0) or replaces it entirely. 'baseCurrency' rules everything inside it and
        every transaction must match. A credit card must be its own wallet: finance://guide/debit-and-
        credit-card.
        """)]
    public WalletResponse SaveWallet(ClaimsPrincipal? user,
        [Description("0 creates a new wallet, an existing id replaces it")] long id,
        string name,
        [Description("Currency code of the wallet, such as BRL or USD")] string baseCurrency,
        string description = "",
        [Description("Free slot for the client's own account kind, 0 means unused")] int externalType = 0,
        [Description("Soft delete flag; nothing filters by it")] bool isDeleted = false)
    {
        var wallet = new WalletRequest
        {
            Name = name,
            BaseCurrency = baseCurrency,
            Description = description,
            ExternallType = externalType,
            IsDeleted = isDeleted,
        }.ToTable(id);

        Write(user, manager => manager.CreateUpdateWallet(wallet));

        return WalletResponse.From(wallet);
    }

    [McpServerTool(Name = "save_category", Title = "Create or replace a category", Destructive = false, OpenWorld = false)]
    [Description("""
        Creates a category (id 0) or replaces it entirely. 'isExpense' is the single source of the sign
        and can NEVER change after creation — create another category instead. 'monthlyBudget' is a
        limit, not money: positive even here, 0 means none.
        """)]
    public CategoryResponse SaveCategory(ClaimsPrincipal? user,
        [Description("0 creates a new category, an existing id replaces it")] long id,
        string name,
        [Description("True makes the values negative (an expense), false positive (income). Frozen after creation")] bool isExpense,
        string description = "",
        decimal monthlyBudget = 0,
        [Description("Soft delete flag; nothing filters by it")] bool isDeleted = false)
    {
        var category = new CategoryRequest
        {
            Name = name,
            IsExpense = isExpense,
            Description = description,
            MonthlyBudget = monthlyBudget,
            IsDeleted = isDeleted,
        }.ToTable(id);

        Write(user, manager => manager.CreateUpdateCategory(category));

        return CategoryResponse.From(category);
    }

    [McpServerTool(Name = "save_person", Title = "Create or replace a counterparty", Destructive = false, OpenWorld = false)]
    [Description("""
        Creates a counterparty (id 0) or replaces it entirely: employer, landlord, market, a friend.
        Optional on a transaction.
        """)]
    public PersonResponse SavePerson(ClaimsPrincipal? user,
        [Description("0 creates a new person, an existing id replaces it")] long id,
        string name,
        [Description("Soft delete flag; nothing filters by it")] bool isDeleted = false)
    {
        var person = new PersonRequest { Name = name, IsDeleted = isDeleted }.ToTable(id);

        Write(user, manager => manager.CreateUpdatePerson(person));

        return PersonResponse.From(person);
    }
}
