using System.Windows.Media;

namespace TorchlightBuild.App.ViewModels;

/// <summary>特性星系底图上的一个椭圆元素（光晕、星轨或大弧线）。</summary>
public sealed class TraitBackdropEllipseViewModel
{
    public double Left { get; init; }

    public double Top { get; init; }

    public double Width { get; init; }

    public double Height { get; init; }

    public double Angle { get; init; }

    public double Opacity { get; init; } = 1;

    public double StrokeThickness { get; init; }

    public Brush? Fill { get; init; }

    public Brush? Stroke { get; init; }
}

/// <summary>星系底图上的一颗白色小星点。</summary>
public sealed class TraitBackdropDotViewModel
{
    public double Left { get; init; }

    public double Top { get; init; }

    public double Size { get; init; }

    public double Opacity { get; init; }
}

/// <summary>星系底图上的一颗金色星芒。</summary>
public sealed class TraitBackdropStarViewModel
{
    public double Left { get; init; }

    public double Top { get; init; }

    public double Size { get; init; }

    public double Angle { get; init; }

    public double Opacity { get; init; }
}
