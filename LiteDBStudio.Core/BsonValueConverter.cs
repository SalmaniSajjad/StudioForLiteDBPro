using System.Globalization;
using LiteDB;

namespace StudioForLiteDBPro.Core;

/// <summary>Converts editable field rows (name/type/text) to and from BsonValue.</summary>
public static class BsonValueConverter
{
    public static readonly string[] Types =
        ["String", "Int32", "Int64", "Double", "Decimal", "Boolean", "DateTime", "Guid", "ObjectId", "Null"];

    public static BsonValue FromText(string type, string? text)
    {
        text ??= "";
        return type switch
        {
            "String" => new BsonValue(text),
            "Int32" => new BsonValue(int.Parse(text, CultureInfo.InvariantCulture)),
            "Int64" => new BsonValue(long.Parse(text, CultureInfo.InvariantCulture)),
            "Double" => new BsonValue(double.Parse(text, CultureInfo.InvariantCulture)),
            "Decimal" => new BsonValue(decimal.Parse(text, CultureInfo.InvariantCulture)),
            "Boolean" => new BsonValue(bool.Parse(text.Trim())),
            "DateTime" => new BsonValue(DateTime.Parse(text, CultureInfo.InvariantCulture)),
            "Guid" => new BsonValue(Guid.Parse(text.Trim())),
            "ObjectId" => new BsonValue(new ObjectId(text.Trim())),
            "Null" => BsonValue.Null,
            _ => throw new ArgumentException($"Invalid type: {type}")
        };
    }

    /// <summary>Best-effort inverse used to fill the editor grid.</summary>
    public static (string Type, string Text) ToText(BsonValue value)
    {
        if (value.IsNull) return ("Null", "");
        if (value.IsString) return ("String", value.AsString);
        if (value.IsInt32) return ("Int32", value.AsInt32.ToString(CultureInfo.InvariantCulture));
        if (value.IsInt64) return ("Int64", value.AsInt64.ToString(CultureInfo.InvariantCulture));
        if (value.IsDouble) return ("Double", value.AsDouble.ToString(CultureInfo.InvariantCulture));
        if (value.IsDecimal) return ("Decimal", value.AsDecimal.ToString(CultureInfo.InvariantCulture));
        if (value.IsBoolean) return ("Boolean", value.AsBoolean.ToString());
        if (value.IsDateTime) return ("DateTime", value.AsDateTime.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture));
        if (value.IsGuid) return ("Guid", value.AsGuid.ToString());
        if (value.IsObjectId) return ("ObjectId", value.AsObjectId.ToString());
        // Arrays / nested documents: show as extended-JSON text. Editing these via the field grid is intentionally limited.
        return ("String", value.ToString());
    }

    private static bool IsNumeric(BsonValue value) => value.IsInt32 || value.IsInt64 || value.IsDouble || value.IsDecimal;

    /// <summary>Parse a literal from the SQL-like language: 'text', 123, 1.5, TRUE/FALSE/NULL.</summary>
    public static BsonValue ParseLiteral(string token)
    {
        token = token.Trim();
        if (token.Length >= 2 && token[0] == '\'' && token[^1] == '\'')
            return new BsonValue(token[1..^1].Replace("''", "'"));
        if (token.Length >= 2 && token[0] == '"' && token[^1] == '"')
            return new BsonValue(token[1..^1].Replace("\"\"", "\""));
        if (token.Equals("NULL", StringComparison.OrdinalIgnoreCase)) return BsonValue.Null;
        if (token.Equals("TRUE", StringComparison.OrdinalIgnoreCase)) return new BsonValue(true);
        if (token.Equals("FALSE", StringComparison.OrdinalIgnoreCase)) return new BsonValue(false);
        if (long.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out var l))
            return l is >= int.MinValue and <= int.MaxValue ? new BsonValue((int)l) : new BsonValue(l);
        if (double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out var d))
            return new BsonValue(d);
        if (DateTime.TryParse(token, CultureInfo.InvariantCulture, out var dt))
            return new BsonValue(dt);
        throw new FormatException($"Unrecognized literal:  {token}");
    }

    /// <summary>Compare two BsonValues numerically when both are numeric, otherwise by type-specific comparison.</summary>
    public static int Compare(BsonValue left, BsonValue right)
    {
        if (IsNumeric(left) && IsNumeric(right))
            return Convert.ToDecimal(left.RawValue, CultureInfo.InvariantCulture)
                .CompareTo(Convert.ToDecimal(right.RawValue, CultureInfo.InvariantCulture));
        if (left.IsString && right.IsString)
            return string.Compare(left.AsString, right.AsString, StringComparison.OrdinalIgnoreCase);
        if (left.IsBoolean && right.IsBoolean) return left.AsBoolean.CompareTo(right.AsBoolean);
        if (left.IsDateTime && right.IsDateTime) return left.AsDateTime.CompareTo(right.AsDateTime);
        if (left.IsNull && right.IsNull) return 0;
        if (left.IsNull) return -1;
        if (right.IsNull) return 1;
        return string.Compare(left.ToString(), right.ToString(), StringComparison.OrdinalIgnoreCase);
    }
}
