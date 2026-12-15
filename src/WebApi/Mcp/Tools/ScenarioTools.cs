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
        Every scenario of the account, active or not. 'isActive' composes, it does not exclude: all
        active scenarios are projected together, so comparing plan A against plan B means projecting
        twice, not flipping a flag. Pass a 'scenarioId' to get that one with its items instead.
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
        Creates a scenario when 'id' is 0, or replaces it entirely. A scenario is a named set of
        hypothetical movements — "job offer", "move house", "buy the car" — and it moves no money by
        itself. 'isActive' only says whether it takes part in the projection, and it is persisted so
        the choice survives a restart.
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
        Really deletes a scenario and every item in it, with no way back and no trace on the change
        log. This is allowed precisely because a scenario is not money: a transaction can only ever
        be reversed, a document only hidden, a draft is thrown away.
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
        Writes only 'isActive' on the scenarios given, leaving everything else alone. Active ones are
        projected together: to compare two futures, project with one active, then with the other.
        """)]
    public string SetScenariosActive(ClaimsPrincipal? user, long[] ids, bool active)
        => Write(user, manager =>
        {
            manager.SetScenarioActive(ids, active);

            return $"{ids.Length} scenario(s) set to isActive = {active}";
        });

    [McpServerTool(Name = "save_scenario_items", Title = "Add or replace the movements of a draft", Destructive = false, OpenWorld = false)]
    [Description("""
        Writes many items at once: each entry with 'id' 0 is created, an existing id is replaced.
        An item is a hypothetical transaction — one wallet, one date, one value — and there is no
        recurrence: a parcelling is N items, the same materialisation real transactions use. Send
        values positive when a category is given, because the category forces the sign exactly as it
        does on a transaction; with 'categoryId' 0 the item keeps the sign you sent, which is how an
        uncategorised draft is written. Entries are applied in order, so an invalid one leaves the
        previous ones stored.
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
        Writes only 'isEnabled' on the items given. It is the finer knob beside 'set_scenarios_active':
        an item counts in the projection when its scenario is active AND the item itself is enabled,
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
        Hypothetical movements falling in a window, oldest first, with ties broken by id so equal
        dates never reshuffle. 'isActive' true keeps only the items that count (active scenario and
        enabled item), false exactly the complement, omitted takes everything. These numbers are NOT
        in any balance and must never be added into one: report them beside the real projection from
        get_balances, as "what this plan would change", and only ever within a single currency —
        each item follows its wallet's. Send UTC dates.
        """)]
    public ScenarioItemResponse[] ProjectScenarios(ClaimsPrincipal? user,
        DateTime start,
        DateTime end,
        [Description("Omit for every wallet")] long? walletId = null,
        [Description("True for the items that count, false for the complement, omit for all")] bool? isActive = true)
    {
        var items = Read(user).ProjectScenariosItems(start, end, isActive);
        if (walletId is not null) items = items.Where(o => o.WalletId == walletId.Value);

        return [.. items.Select(ScenarioItemResponse.From)];
    }

    private static ScenarioDetailResult detailOf(Manager manager, Tables.Scenario scenario, bool withItems)
    {
        var items = withItems ? manager.GetScenarioItems(scenario.Id).ToArray() : [];

        return new ScenarioDetailResult
        {
            Scenario = ScenarioResponse.From(scenario),
            Items = [.. items.Select(ScenarioItemResponse.From)],
            ItemsTotal = items.Sum(o => o.Value),
        };
    }

    /// <summary>
    /// The scenario, or the refusal the caller gets when the id points at nothing
    /// </summary>
    private static Tables.Scenario find(Manager manager, long id)
        => manager.GetScenarioById(id) ?? throw new InvalidOperationException($"Invalid Scenario Id: {id}");
}
