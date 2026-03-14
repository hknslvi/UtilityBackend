namespace DatabaseCrudApi.Utilities;

public static class ValidationHelper
{
    public static bool ValidateTableName(string? tableName)
    {
        if (string.IsNullOrWhiteSpace(tableName))
            return false;
        return System.Text.RegularExpressions.Regex.IsMatch(tableName, @"^[a-zA-Z0-9_]+$");
    }

    public static bool ValidateLabelId(string? labelId)
    {
        if (string.IsNullOrWhiteSpace(labelId))
            return false;
        return System.Text.RegularExpressions.Regex.IsMatch(labelId, @"^\d+$");
    }

    public static bool ValidateColumnName(string? columnName)
    {
        if (string.IsNullOrWhiteSpace(columnName))
            return false;
        return System.Text.RegularExpressions.Regex.IsMatch(columnName, @"^[a-zA-Z0-9_]+$");
    }

    public static (bool Valid, string? Message) ValidatePagination(int page, int limit)
    {
        if (page < 1 || limit < 1 || limit > 100)
        {
            return (false, "Geçersiz sayfalama parametreleri!");
        }
        return (true, null);
    }

    public static bool ValidateEnumValue(int enumValue)
    {
        return enumValue >= 0 && enumValue <= 7;
    }
}

