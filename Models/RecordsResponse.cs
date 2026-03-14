using System.Collections.Generic;

namespace DatabaseCrudApi.Models;

public class RecordsResponse
{
    public List<Dictionary<string, object?>> Records { get; set; } = new();
    public int TotalRecords { get; set; }
    public int CurrentPage { get; set; }
    public int TotalPages { get; set; }
    public string TableName { get; set; } = string.Empty;
}

