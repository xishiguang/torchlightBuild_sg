using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using TorchlightBuild.App.ViewModels;

namespace TorchlightBuild.App.Views;

public partial class DivinitySlatesView : UserControl
{
    private bool _boardPointerDown;
    private bool _boardDragStarted;
    private int _boardPressRow;
    private int _boardPressColumn;
    private int _lastDragRow;
    private int _lastDragColumn;
    private Point _boardPressPoint;

    public DivinitySlatesView()
    {
        InitializeComponent();
    }

    private DivinitySlatesViewModel? ViewModel => DataContext as DivinitySlatesViewModel;

    private void OnBoardPreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left || ViewModel is null)
        {
            return;
        }

        DivinityBoardCellViewModel? cell = FindBoardCell(e.OriginalSource);
        if (cell is null || !cell.IsBoardCell)
        {
            return;
        }

        // 只有已放置石板会进入拖动；空格继续由 Button.Command 处理放置。
        if (!ViewModel.BeginSlateDrag(cell.Row, cell.Column))
        {
            return;
        }

        _boardPointerDown = true;
        _boardDragStarted = false;
        _boardPressRow = cell.Row;
        _boardPressColumn = cell.Column;
        _lastDragRow = 0;
        _lastDragColumn = 0;
        _boardPressPoint = e.GetPosition(BoardCellGrid);
        BoardCellGrid.CaptureMouse();
        e.Handled = true;
    }

    private void OnBoardPreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (!_boardPointerDown || ViewModel is null)
        {
            return;
        }

        Point current = e.GetPosition(BoardCellGrid);
        double dx = current.X - _boardPressPoint.X;
        double dy = current.Y - _boardPressPoint.Y;
        if (!_boardDragStarted)
        {
            if (Math.Abs(dx) < SystemParameters.MinimumHorizontalDragDistance
                && Math.Abs(dy) < SystemParameters.MinimumVerticalDragDistance)
            {
                return;
            }

            _boardDragStarted = true;
        }

        double cellWidth = BoardCellGrid.ActualWidth > 0 ? BoardCellGrid.ActualWidth / 6.0 : 88.0;
        double cellHeight = BoardCellGrid.ActualHeight > 0 ? BoardCellGrid.ActualHeight / 6.0 : 88.0;
        int deltaColumn = (int)Math.Round(dx / cellWidth, MidpointRounding.AwayFromZero);
        int deltaRow = (int)Math.Round(dy / cellHeight, MidpointRounding.AwayFromZero);
        if (deltaRow != _lastDragRow || deltaColumn != _lastDragColumn)
        {
            _lastDragRow = deltaRow;
            _lastDragColumn = deltaColumn;
            ViewModel.UpdateSlateDrag(deltaRow, deltaColumn);
        }

        e.Handled = true;
    }

    private void OnBoardPreviewMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left || !_boardPointerDown)
        {
            return;
        }

        bool wasDrag = _boardDragStarted;
        int row = _boardPressRow;
        int column = _boardPressColumn;
        _boardPointerDown = false;
        _boardDragStarted = false;
        if (BoardCellGrid.IsMouseCaptured)
        {
            BoardCellGrid.ReleaseMouseCapture();
        }

        if (ViewModel is null)
        {
            return;
        }

        e.Handled = true;
        if (wasDrag)
        {
            ViewModel.EndSlateDrag();
        }
        else
        {
            ViewModel.CancelSlateDrag();
            ViewModel.HandleBoardCellClick(row, column);
        }
    }

    private void OnBoardLostMouseCapture(object sender, MouseEventArgs e)
    {
        if (!_boardPointerDown)
        {
            return;
        }

        _boardPointerDown = false;
        _boardDragStarted = false;
        ViewModel?.CancelSlateDrag();
    }

    private static DivinityBoardCellViewModel? FindBoardCell(object? source)
    {
        for (DependencyObject? current = source as DependencyObject; current is not null; current = VisualTreeHelper.GetParent(current))
        {
            if (current is FrameworkElement { DataContext: DivinityBoardCellViewModel cell })
            {
                return cell;
            }
        }

        return null;
    }
}
