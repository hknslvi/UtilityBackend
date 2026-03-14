using System.Data;

namespace DatabaseCrudApi.Utilities;

public static class SqlTypeHelper
{
    public static DbType GetDbType(string dataType, object? value)
    {
        var typeLower = dataType.ToLower();

        if (typeLower.Contains("int") || typeLower == "bigint" || typeLower == "smallint" || typeLower == "tinyint")
        {
            return DbType.Int32;
        }
        else if (typeLower.Contains("decimal") || typeLower.Contains("numeric") || typeLower.Contains("float") || typeLower.Contains("money"))
        {
            return DbType.Decimal;
        }
        else if (typeLower.Contains("bit") || typeLower == "boolean")
        {
            return DbType.Boolean;
        }
        else if (typeLower.Contains("date") && !typeLower.Contains("time"))
        {
            return DbType.Date;
        }
        else if (typeLower.Contains("datetime") || typeLower.Contains("timestamp"))
        {
            return DbType.DateTime;
        }
        else if (typeLower.Contains("time"))
        {
            return DbType.Time;
        }
        else if (typeLower.Contains("text") || typeLower == "ntext")
        {
            return DbType.String;
        }
        else if (typeLower.Contains("varchar") || typeLower.Contains("nvarchar") || typeLower.Contains("char"))
        {
            // Maksimum uzunluk kontrolü - 4000 karakter limit
            if (value is string strValue && strValue.Length > 4000)
            {
                return DbType.String;
            }
            return DbType.String;
        }
        else
        {
            return DbType.String; // Varsayılan
        }
    }

    public static object? GetDefaultValue(DbType dbType)
    {
        return dbType switch
        {
            DbType.Int32 => 0,
            DbType.Decimal => 0m,
            DbType.Boolean => false,
            DbType.DateTime => DateTime.Now,
            DbType.Date => DateTime.Today,
            DbType.String => string.Empty,
            _ => null
        };
    }
}

