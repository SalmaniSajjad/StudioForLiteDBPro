using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Data;
using LiteDB;
using StudioForLiteDBPro.Core;

namespace StudioForLiteDBPro;

public sealed class FieldRow : INotifyPropertyChanged
{
    private string _name = ""; private string _type = "String"; private string _value = "";
    public bool IsKey { get; init; }
    public string Name { get => _name; set { _name = value; Changed(); } }
    public string Type { get => _type; set { _type = value; Changed(); } }
    public string Value { get => _value; set { _value = value; Changed(); } }
    public event PropertyChangedEventHandler? PropertyChanged;
    private void Changed([CallerMemberName] string? n = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
}

public sealed class DocumentRow
{
    public BsonDocument Document { get; }
    public string Id => Document.TryGetValue("_id", out var id) ? id.ToString() : "(no _id)";
    public DocumentRow(BsonDocument doc) => Document = doc;
}

public sealed class DocumentFieldConverter : IValueConverter
{
    public static DocumentFieldConverter Instance { get; } = new();

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not DocumentRow row || parameter is not string field ||
            !row.Document.TryGetValue(field, out var bson)) return "";
        if (bson.IsNull) return "null";
        return bson.IsString ? bson.AsString : bson.ToString();
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => DependencyProperty.UnsetValue;
}
