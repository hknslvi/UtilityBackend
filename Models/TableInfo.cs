namespace DatabaseCrudApi.Models;

public class TableInfo
{
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
}

public class TablesResponse
{
    public List<TableInfo> Tables { get; set; } = new();
    public int Count { get; set; }
}

