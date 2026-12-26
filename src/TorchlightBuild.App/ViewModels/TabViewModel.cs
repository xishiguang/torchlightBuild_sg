namespace TorchlightBuild.App.ViewModels;

/// <summary>顶部一个 Tab 的描述：标题、承载的内容 ViewModel、选中状态。</summary>
public sealed class TabViewModel : ObservableObject
{
    private bool _isSelected;

    public TabViewModel(string key, string title, object content)
    {
        Key = key;
        Title = title;
        Content = content;
    }

    /// <summary>稳定标识（后续可用于记忆上次停留的页签）。</summary>
    public string Key { get; }

    /// <summary>显示在 Tab 上的标题。</summary>
    public string Title { get; }

    /// <summary>页签内容，由 App.xaml 中的 DataTemplate 映射到具体 View。</summary>
    public object Content { get; }

    /// <summary>是否当前选中；与 RadioButton.IsChecked 双向绑定。</summary>
    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }
}
