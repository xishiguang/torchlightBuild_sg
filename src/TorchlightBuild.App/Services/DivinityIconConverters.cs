using System.Globalization;
using System.Windows.Data;

namespace TorchlightBuild.App.Services;

/// <summary>把图标文件名转成神格石板图标（Assets/DivinitySlates）。</summary>
public sealed class DivinitySlateIconConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => AssetImages.DivinitySlateIcon(value as string);

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => Binding.DoNothing;
}

/// <summary>把图标文件名转成冥王神格图标（Assets/Divinities）。</summary>
public sealed class DivinityNetherIconConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => AssetImages.DivinityIcon(value as string);

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => Binding.DoNothing;
}
