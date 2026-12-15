namespace Simple.Finance.WebApi.DTOs;

/// <summary>
/// Direction a search is sorted in
/// </summary>
public enum SearchOrder
{
    /// <summary>
    /// Oldest first, by the date the search filtered on
    /// </summary>
    Asc,
    /// <summary>
    /// Newest first, which is what a 'limit' usually wants: the most recent rows
    /// </summary>
    Desc,
}
