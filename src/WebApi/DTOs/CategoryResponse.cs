namespace Simple.Finance.WebApi.DTOs;

/// <summary>
/// A category as stored: what money is for, and the source of truth for its sign
/// </summary>
public record CategoryResponse
{
    /// <summary>
    /// Id to send on transactions. Never 0 here, a stored category always has one
    /// </summary>
    public long Id { get; set; }
    /// <summary>
    /// True makes the transactions of this category negative, false positive.
    /// It can never change after creation
    /// </summary>
    public bool IsExpense { get; set; }
    /// <summary>
    /// How the person recognises what the money was for
    /// </summary>
    public string Name { get; set; } = string.Empty;
    /// <summary>
    /// Longer explanation of what belongs in this category, empty when none was given
    /// </summary>
    public string Description { get; set; } = string.Empty;
    /// <summary>
    /// Spending limit for one month, 0 for none. Nothing on the server compares it
    /// against the transactions, the client decides what to do with it
    /// </summary>
    public decimal MonthlyBudget { get; set; }
    /// <summary>
    /// Soft delete flag, no endpoint filters by it, the client decides whether to show the row
    /// </summary>
    public bool IsDeleted { get; set; }

    /// <summary>
    /// Maps the library record into what the client reads back
    /// </summary>
    public static CategoryResponse From(Tables.Category category) => new()
    {
        Id = category.Id,
        IsExpense = category.IsExpense,
        Name = category.Name,
        Description = category.Description,
        MonthlyBudget = category.MonthlyBudget,
        IsDeleted = category.IsDeleted,
    };
}
