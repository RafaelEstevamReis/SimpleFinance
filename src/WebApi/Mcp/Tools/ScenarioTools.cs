namespace Simple.Finance.WebApi.Mcp.Tools;

/// <summary>
/// Scenarios: planning drafts, never money. Nothing here reaches a balance or a report, nothing
/// here is audited, and — unlike every money record — all of it can really be deleted
/// </summary>
[McpServerToolType]
public class ScenarioTools(ManagerCache managers, AccountWriteLock locks) : AccountToolsBase(managers, locks)
{
    [McpServerTool(Name = "get_scenarios", Title = "Planning drafts", ReadOnly = true, OpenWorld = false)]
    [Description("""
        Every scenario, active or not; pass 'scenarioId' to get one with its items. 'isActive' composes
        rather than excludes — all active ones project together, so comparing two plans means projecting
        twice.
        """)]
    public ScenarioDetailResult[] GetScenarios(ClaimsPrincipal? user,
        [Description("Omit for every scenario, as headers only. With an id the items come too")] long? scenarioId = null)
    {
        var manager = Read(user);

        if (scenarioId is not null) return [detailOf(manager, find(manager, scenarioId.Value), withItems: true)];

        return [.. manager.GetScenarios().Select(scenario => detailOf(manager, scenario, withItems: false))];
    }

    [McpServerTool(Name = "save_scenario", Title = "Create or replace a scenario", Destructive = false, OpenWorld = false)]
    [Description("""
        Creates (id 0) or replaces a scenario: a named set of hypothetical movements. It moves no money;
        'isActive' only says whether it takes part in the projection.
        """)]
    public ScenarioResponse SaveScenario(ClaimsPrincipal? user,
        [Description("0 creates a new scenario, an existing id replaces it")] long id,
        string name,
        string? description = null,
        [Description("Whether it takes part in the projection; several active ones are summed together")] bool isActive = true)
    {
        var scenario = new ScenarioRequest { Name = name, Description = description, IsActive = isActive }.ToTable(id);

        Write(user, manager => manager.CreateUpdateScenario(scenario));

        return ScenarioResponse.From(scenario);
    }

    [McpServerTool(Name = "delete_scenario", Title = "Throw a draft away", Destructive = true, OpenWorld = false)]
    [Description("""
        Really deletes a scenario and every item in it, with no way back and no trace. Allowed because a
        draft is not money: a transaction can only be reversed, a document only hidden.
        """)]
    public string DeleteScenario(ClaimsPrincipal? user, long scenarioId)
        => Write(user, manager =>
        {
            find(manager, scenarioId);
            manager.DeleteScenario(scenarioId);

            return $"Scenario {scenarioId} and its items deleted";
        });

    [McpServerTool(Name = "set_scenarios_active", Title = "Choose which drafts are projected", Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("""
        Writes only 'isActive' on the scenarios given. Active ones are projected together, so compare
        two futures by projecting with one active, then the other.
        """)]
    public string SetScenariosActive(ClaimsPrincipal? user, long[] ids, bool active)
        => Write(user, manager =>
        {
            manager.SetScenarioActive(ids, active);

            return $"{ids.Length} scenario(s) set to isActive = {active}";
        });

    [McpServerTool(Name = "save_scenario_items", Title = "Add or replace the movements of a draft", Destructive = false, OpenWorld = false)]
    [Description("""
        Writes items in bulk (id 0 creates). An item is a hypothetical transaction — one wallet, one
        date, one value — and a parcelling is N items, never a rule. With a category the sign is forced
        as on a transaction; with 'categoryId' 0 the sign you send is kept. Applied in order.
        """)]
    public ScenarioItemResponse[] SaveScenarioItems(ClaimsPrincipal? user, long scenarioId, ScenarioItemBulkRequest[] items)
        => Write(user, manager =>
        {
            find(manager, scenarioId);

            var rows = items.Select(o => o.ToTable(o.Id, scenarioId)).ToArray();
            manager.CreateUpdateBulkScenarioItem(rows);

            return rows.Select(ScenarioItemResponse.From).ToArray();
        });

    [McpServerTool(Name = "delete_scenario_item", Title = "Drop one movement of a draft", Destructive = true, OpenWorld = false)]
    [Description("Really deletes one item of a scenario. Like the scenario itself, it leaves no trace.")]
    public string DeleteScenarioItem(ClaimsPrincipal? user, long scenarioId, long itemId)
        => Write(user, manager =>
        {
            var item = manager.GetScenarioItemById(itemId);
            // An item of another scenario is not addressable through this one
            if (item is null || item.ScenarioId != scenarioId)
            {
                throw new InvalidOperationException($"Scenario {scenarioId} has no item {itemId}");
            }

            manager.DeleteScenarioItem(itemId);

            return $"Item {itemId} of scenario {scenarioId} deleted";
        });

    [McpServerTool(Name = "set_scenario_items_enabled", Title = "Turn single movements on or off", Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("""
        Writes only 'isEnabled'. An item projects when its scenario is active AND the item is enabled,
        so this is how one line of a plan is tried without deleting it.
        """)]
    public string SetScenarioItemsEnabled(ClaimsPrincipal? user, long[] ids, bool enabled)
        => Write(user, manager =>
        {
            manager.SetScenarioItemEnabled(ids, enabled);

            return $"{ids.Length} scenario item(s) set to isEnabled = {enabled}";
        });

    [McpServerTool(Name = "project_scenarios", Title = "What the drafts would add to a window", ReadOnly = true, OpenWorld = false)]
    [Description("""
        Hypothetical movements falling in a window, oldest first. 'isActive' true keeps what counts,
        false the exact complement, omitted everything. These are in NO balance: report them beside the
        real projection, never added into it, and only within one currency. UTC.
        """)]
    public ScenarioItemResponse[] ProjectScenarios(ClaimsPrincipal? user,
        [Description("First day of the window, UTC, included")] DateTime start,
        [Description("Last day of the window, UTC, included")] DateTime end,
        [Description("Omit for every wallet")] long? walletId = null,
        [Description("True for the items that count, false for the complement, omit for all")] bool? isActive = true)
    {
        var items = Read(user).ProjectScenariosItems(start, end, isActive);
        if (walletId is not null) items = items.Where(o => o.WalletId == walletId.Value);

        return [.. items.Select(ScenarioItemResponse.From)];
    }

    private static ScenarioDetailResult detailOf(Manager manager, Tables.Scenario scenario, bool withItems)
    {
        // The count and the total are read either way: a list answering 'items: []' reads as a
        // scenario with nothing in it, and a plan is decided on exactly that number
        var items = manager.GetScenarioItems(scenario.Id).ToArray();

        return new ScenarioDetailResult
        {
            Scenario = ScenarioResponse.From(scenario),
            ItemCount = items.Length,
            ItemsTotal = items.Sum(o => o.Value),
            Items = withItems ? [.. items.Select(ScenarioItemResponse.From)] : null,
        };
    }

    /// <summary>
    /// The scenario, or the refusal the caller gets when the id points at nothing
    /// </summary>
    private static Tables.Scenario find(Manager manager, long id)
        => manager.GetScenarioById(id) ?? throw new InvalidOperationException($"Invalid Scenario Id: {id}");
}
