namespace TorchlightBuild.App.ViewModels;

/// <summary>计算明细中的一行：左侧名称、右侧已格式化的数值。</summary>
public sealed record DetailRow(string Label, string Value);
