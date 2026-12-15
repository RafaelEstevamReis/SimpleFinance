namespace Simple.Finance.WebApi.DTOs;

/// <summary>
/// Category to create or update. It is what decides the sign of a transaction
/// </summary>
public record CategoryRequest
{
    /// <summary>
    /// True for expenses (negative values), false for income (positive).
    /// Cannot be changed after the category is created
    /// </summary>
    public bool IsExpense { get; set; }
    /// <summary>
    /// Required, and how the person recognises what the money was for
    /// </summary>
    public string Name { get; set; } = string.Empty;
    /// <summary>
    /// Longer explanation of what belongs in this category, may be empty
    /// </summary>
    public string Description { get; set; } = string.Empty;
    /// <summary>
    /// Spending limit for one month, 0 for none. It is a limit and not money, so it stays
    /// positive even on an expense category, whose transactions are negative. Must not be negative
    /// </summary>
    public decimal MonthlyBudget { get; set; }
    /// <summary>
    /// Soft delete flag, nothing filters by it, the client decides what to show
    /// </summary>
    public bool IsDeleted { get; set; }

    /// <summary>
    /// Maps into the library record, the id coming from the route: 0 creates, anything else replaces
    /// </summary>
    public Tables.Category ToTable(long id) => new()
    {
        Id = id,
        IsExpense = IsExpense,
        Name = Name,
        Description = Description,
        MonthlyBudget = MonthlyBudget,
        IsDeleted = IsDeleted,
    };
}
