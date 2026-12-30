using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using QuickFolder.Dialogs;
using QuickFolder.Models;
using QuickFolder.Native;

namespace QuickFolder;

public partial class MainWindow : Window
{
    private const string RunRegKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunRegName = "QuickFolder";
    private const string InternalDragFormat = "QuickFolder_InternalItem";

    private readonly AppConfig _config;
    private readonly bool _startMinimized;
    private SkinDefinition _currentSkin = ThemeManager.Dark;
    private bool _isPinned;
    private bool _isDialogOpen;
    private bool _isContextMenuOpen;
    private bool _isExternalDragOver;
    private bool _allowRealClose;

    private Point _dragStartPoint;
    private FolderItem? _dragCandidate;
    private bool _isDraggingInternal;
    private DispatcherTimer? _statusResetTimer;
    private int _deactivateSeq;
    private bool _deactivatingToTaskbar;
    private bool _deactivatingToExplorer;
    private bool _tempDragTopmost;

    private CategoryGroup? CurrentCategory =>
        _config.Categories.FirstOrDefault(c => c.Id == _config.SelectedCategoryId)
        ?? _config.Categories.FirstOrDefault();

    public MainWindow(bool startMinimized = false)
    {
        InitializeComponent();
        _startMinimized = startMinimized;
        _config = DataStore.Load();

        Width = Math.Clamp(_config.WindowWidth, MinWidth, 1400);
        Height = Math.Clamp(_config.WindowHeight, MinHeight, 1000);

        if (_config.WindowLeft.HasValue && _config.WindowTop.HasValue &&
            IsPositionOnAnyScreen(_config.WindowLeft.Value, _config.WindowTop.Value))
        {
            Left = _config.WindowLeft.Value;
            Top = _config.WindowTop.Value;
        }
        else
        {
            DockNearTaskbar();
        }

        CategoryList.ItemsSource = _config.Categories;
        ApplySkin(_config.SkinId, save: false);
        ApplyViewMode();
        RefreshItems();

        Loaded += (_, _) =>
        {
            UpdateCategoryHighlight();
            if (_startMinimized)
            {
                WindowState = WindowState.Minimized;
            }
        };

        SizeChanged += (_, _) =>
        {
            if (WindowState == WindowState.Normal && IsLoaded)
            {
                _config.WindowWidth = Width;
                _config.WindowHeight = Height;
                DataStore.Save(_config);
            }
        };
    }

    private void Window_SourceInitialized(object? sender, EventArgs e)
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        Win32.ConfigureWindowDwm(hwnd);
        HwndSource.FromHwnd(hwnd)?.AddHook(WndProc);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == Win32.WM_ACTIVATE && (wParam.ToInt32() & 0xFFFF) == Win32.WA_INACTIVE)
        {
            // lParam is the exact HWND being activated.
            _deactivatingToTaskbar = Win32.IsTaskbarWindow(lParam) || Win32.IsMouseOverTaskbar();
            _deactivatingToExplorer = Win32.IsExplorerOrDesktop(lParam) || Win32.IsMouseOverExplorerOrDesktop();
        }
        return IntPtr.Zero;
    }

    public void RestoreAndFocus()
    {
        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }
        var hwnd = new WindowInteropHelper(this).Handle;
        Win32.ShowWindow(hwnd, Win32.SW_RESTORE);
        Activate();
        Win32.SetForegroundWindow(hwnd);
    }

    private void MinimizeFast()
    {
        if (WindowState != WindowState.Minimized)
        {
            if (!string.IsNullOrEmpty(SearchBox.Text))
            {
                SearchBox.Text = "";
            }
            WindowState = WindowState.Minimized;
        }
    }

    private void Window_Activated(object? sender, EventArgs e)
    {
        _deactivateSeq++;
        ClearTempDragTopmost();
        UpdateCategoryHighlight();
    }

    private void ClearTempDragTopmost()
    {
        if (_tempDragTopmost)
        {
            _tempDragTopmost = false;
            var hwnd = new WindowInteropHelper(this).Handle;
            Win32.SetTopmostNoActivate(hwnd, _isPinned);
        }
    }

    private async void Window_Deactivated(object? sender, EventArgs e)
    {
        if (!_config.AutoHideOnDeactivate || _isPinned || _isDialogOpen || _isContextMenuOpen || _isExternalDragOver || WindowState == WindowState.Minimized)
        {
            return;
        }

        int seq = ++_deactivateSeq;

        // 1. Clicked on the taskbar: wait for mouse-up so Explorer natively toggles minimize without double-bounce.
        if (_deactivatingToTaskbar || Win32.IsForegroundTaskbar() || Win32.IsMouseOverTaskbar())
        {
            _deactivatingToTaskbar = false;
            _deactivatingToExplorer = false;

            int waited = 0;
            while (Win32.IsLeftMouseDown() && waited < 600)
            {
                await Task.Delay(15);
                waited += 15;
            }
            await Task.Delay(80);

            if (seq != _deactivateSeq || IsActive || _isPinned || _isDialogOpen || _isContextMenuOpen || _isExternalDragOver)
            {
                return;
            }
            if (WindowState == WindowState.Normal)
            {
                MinimizeFast();
            }
            return;
        }

        // 2. Clicked in File Explorer / Desktop while holding mouse button:
        //    User may be grabbing a folder to drag it into QuickFolder!
        //    Keep QuickFolder floating on top (without stealing focus) until they release the mouse.
        if ((_deactivatingToExplorer || Win32.IsMouseOverExplorerOrDesktop()) && Win32.IsAnyMouseDragButtonDown())
        {
            _deactivatingToExplorer = false;
            var hwnd = new WindowInteropHelper(this).Handle;
            _tempDragTopmost = true;
            Win32.SetTopmostNoActivate(hwnd, true);

            while (Win32.IsAnyMouseDragButtonDown() || _isExternalDragOver)
            {
                await Task.Delay(25);
                if (seq != _deactivateSeq || _isPinned || WindowState == WindowState.Minimized)
                {
                    return;
                }
            }

            // Brief grace period for Drop handler to finish and re-activate us
            await Task.Delay(120);
            ClearTempDragTopmost();

            if (seq != _deactivateSeq || IsActive || _isPinned || _isDialogOpen || _isContextMenuOpen || _isExternalDragOver)
            {
                return;
            }
            if (WindowState == WindowState.Normal)
            {
                MinimizeFast();
            }
            return;
        }

        _deactivatingToExplorer = false;
        MinimizeFast();
    }

    private void Window_StateChanged(object? sender, EventArgs e)
    {
        if (WindowState == WindowState.Normal)
        {
            ItemsScroller.ScrollToTop();
        }
        else if (WindowState == WindowState.Minimized)
        {
            if (!string.IsNullOrEmpty(SearchBox.Text))
            {
                SearchBox.Text = "";
            }
        }
    }

    private void Window_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (!_allowRealClose)
        {
            // Prevent accidental close via Alt+F4 or taskbar close unless user explicitly clicks "彻底退出"
            e.Cancel = true;
            MinimizeFast();
            return;
        }

        if (WindowState == WindowState.Normal)
        {
            _config.WindowLeft = Left;
            _config.WindowTop = Top;
            _config.WindowWidth = Width;
            _config.WindowHeight = Height;
        }
        DataStore.Save(_config);
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            if (!string.IsNullOrEmpty(SearchBox.Text))
            {
                SearchBox.Text = "";
                e.Handled = true;
            }
            else if (!_isPinned)
            {
                MinimizeFast();
                e.Handled = true;
            }
        }
    }

    #region Layout & Positioning

    private void DockNearTaskbar()
    {
        var wa = SystemParameters.WorkArea;
        // Place neatly near top-right of primary WorkArea (right beside a vertical right taskbar, or top-right corner)
        Left = Math.Max(wa.Left + 12, wa.Right - Width - 12);
        Top = wa.Top + 12;
        _config.WindowLeft = Left;
        _config.WindowTop = Top;
        DataStore.Save(_config);
    }

    private static bool IsPositionOnAnyScreen(double left, double top)
    {
        var vLeft = SystemParameters.VirtualScreenLeft;
        var vTop = SystemParameters.VirtualScreenTop;
        var vRight = vLeft + SystemParameters.VirtualScreenWidth;
        var vBottom = vTop + SystemParameters.VirtualScreenHeight;
        return left >= vLeft - 100 && left <= vRight - 80 && top >= vTop - 20 && top <= vBottom - 80;
    }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed && e.OriginalSource is not Button && e.OriginalSource is not TextBox)
        {
            DragMove();
            _config.WindowLeft = Left;
            _config.WindowTop = Top;
            DataStore.Save(_config);
        }
    }

    private void ApplyViewMode()
    {
        bool isList = string.Equals(_config.ViewMode, "List", StringComparison.OrdinalIgnoreCase);
        ViewToggleBtn.Content = isList ? "网格" : "列表";

        if (isList)
        {
            FolderItemsControl.ItemsPanel = CreateItemsPanelTemplate(typeof(StackPanel));
            FolderItemsControl.ItemTemplate = (DataTemplate)Resources["ListItemTemplate"];
        }
        else
        {
            FolderItemsControl.ItemsPanel = CreateItemsPanelTemplate(typeof(WrapPanel));
            FolderItemsControl.ItemTemplate = (DataTemplate)Resources["GridItemTemplate"];
        }
    }

    private static ItemsPanelTemplate CreateItemsPanelTemplate(Type panelType)
    {
        var factory = new FrameworkElementFactory(panelType);
        return new ItemsPanelTemplate(factory);
    }

    private void RefreshItems()
    {
        var query = SearchBox.Text.Trim();
        List<FolderItem> visible;

        if (!string.IsNullOrEmpty(query))
        {
            visible = _config.Categories
                .SelectMany(c => c.Items)
                .Where(i => i.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                            i.Path.Contains(query, StringComparison.OrdinalIgnoreCase))
                .ToList();
            FolderItemsControl.ItemsSource = visible;
            CountText.Text = $"匹配 {visible.Count} 项";
        }
        else
        {
            var cat = CurrentCategory;
            if (cat != null)
            {
                FolderItemsControl.ItemsSource = cat.Items;
                CountText.Text = $"{cat.Name} · {cat.Items.Count} 项";
                visible = cat.Items.ToList();
            }
            else
            {
                FolderItemsControl.ItemsSource = null;
                CountText.Text = "0 项";
                visible = new List<FolderItem>();
            }
        }

        EmptyHint.Visibility = visible.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ApplySkin(string? skinId, bool save)
    {
        _currentSkin = ThemeManager.GetById(skinId);
        _config.SkinId = _currentSkin.Id;
        ThemeManager.ApplyToApplication(_currentSkin);

        var img = ThemeManager.LoadMascotImage(_currentSkin);
        if (img != null)
        {
            MascotImage.Source = img;
            MascotImage.Visibility = Visibility.Visible;
            TitleAvatarImage.Source = img;
            TitleAvatarBorder.Visibility = Visibility.Visible;
            TitleFolderIcon.Visibility = Visibility.Collapsed;
        }
        else
        {
            MascotImage.Source = null;
            MascotImage.Visibility = Visibility.Collapsed;
            TitleAvatarImage.Source = null;
            TitleAvatarBorder.Visibility = Visibility.Collapsed;
            TitleFolderIcon.Visibility = Visibility.Visible;
        }

        SkinBtn.Content = _currentSkin.Id == "dark" ? "皮肤" : _currentSkin.DisplayName;
        StatusText.Text = _currentSkin.DefaultStatus;
        UpdateCategoryHighlight();

        if (save)
        {
            DataStore.Save(_config);
        }
    }

    private void SkinBtn_Click(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu();
        menu.Opened += (_, _) => _isContextMenuOpen = true;
        menu.Closed += (_, _) => _isContextMenuOpen = false;

        foreach (var skin in ThemeManager.All)
        {
            var s = skin;
            bool selected = s.Id.Equals(_currentSkin.Id, StringComparison.OrdinalIgnoreCase);
            var item = new MenuItem { Header = selected ? $"✓ {s.DisplayName}" : $"   {s.DisplayName}" };
            item.Click += (_, _) =>
            {
                ApplySkin(s.Id, save: true);
                ShowStatus($"已切换皮肤：{s.DisplayName}");
            };
            menu.Items.Add(item);
        }

        menu.Items.Add(new Separator());
        var customDirItem = new MenuItem { Header = "打开自定义皮肤图目录 (skins)" };
        customDirItem.Click += (_, _) =>
        {
            var dir = Path.Combine(AppContext.BaseDirectory, "skins");
            Directory.CreateDirectory(dir);
            try
            {
                Process.Start(new ProcessStartInfo("explorer.exe", $"\"{dir}\"") { UseShellExecute = true });
            }
            catch { }
        };
        menu.Items.Add(customDirItem);

        menu.PlacementTarget = SkinBtn;
        menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
        menu.IsOpen = true;
    }

    private void UpdateCategoryHighlight()
    {
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            var selBg = (Brush)Application.Current.Resources["BgCategorySelected"];
            var accent = (Brush)Application.Current.Resources["AccentBrush"];
            for (int i = 0; i < CategoryList.Items.Count; i++)
            {
                if (CategoryList.ItemContainerGenerator.ContainerFromIndex(i) is ContentPresenter cp)
                {
                    var border = FindVisualChild<Border>(cp);
                    if (border != null && border.Tag is string id)
                    {
                        bool selected = id == _config.SelectedCategoryId;
                        border.Background = selected ? selBg : Brushes.Transparent;
                        border.BorderBrush = selected ? accent : Brushes.Transparent;
                        border.BorderThickness = selected ? new Thickness(2.5, 0, 0, 0) : new Thickness(0);
                    }
                }
            }
        });
    }

    private static T? FindVisualChild<T>(DependencyObject parent) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T typed) return typed;
            var nested = FindVisualChild<T>(child);
            if (nested != null) return nested;
        }
        return null;
    }

    #endregion

    #region Header Controls

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        bool hasText = !string.IsNullOrEmpty(SearchBox.Text);
        SearchPlaceholder.Visibility = hasText ? Visibility.Collapsed : Visibility.Visible;
        ClearSearchBtn.Visibility = hasText ? Visibility.Visible : Visibility.Collapsed;
        RefreshItems();
    }

    private void SearchBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && FolderItemsControl.ItemsSource is IEnumerable<FolderItem> items)
        {
            var first = items.FirstOrDefault();
            if (first != null)
            {
                OpenFolderItem(first);
                e.Handled = true;
            }
        }
    }

    private void ClearSearch_Click(object sender, RoutedEventArgs e)
    {
        SearchBox.Text = "";
        SearchBox.Focus();
    }

    private void AddFolder_Click(object sender, RoutedEventArgs e)
    {
        var cat = CurrentCategory;
        if (cat == null) return;

        _isDialogOpen = true;
        try
        {
            var dlg = new OpenFolderDialog
            {
                Title = $"添加文件夹到「{cat.Name}」",
                Multiselect = true
            };
            if (dlg.ShowDialog(this) == true && dlg.FolderNames.Length > 0)
            {
                AddPathsToCategory(cat, dlg.FolderNames);
            }
        }
        finally
        {
            _isDialogOpen = false;
        }
    }

    private void ViewToggle_Click(object sender, RoutedEventArgs e)
    {
        _config.ViewMode = string.Equals(_config.ViewMode, "List", StringComparison.OrdinalIgnoreCase) ? "Grid" : "List";
        ApplyViewMode();
        DataStore.Save(_config);
    }

    private void PinBtn_Click(object sender, RoutedEventArgs e)
    {
        _isPinned = !_isPinned;
        Topmost = _isPinned;
        PinBtn.Content = _isPinned ? "已置顶" : "置顶";
        PinBtn.Style = (Style)Application.Current.Resources[_isPinned ? "AccentButtonStyle" : "SubtleButtonStyle"];
        ShowStatus(_isPinned ? "窗口已置顶固定，可以直接从资源管理器连续拖入文件夹" : "已取消固定，点击文件夹或空白处将自动收起");
    }

    private void MenuBtn_Click(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu();
        menu.Opened += (_, _) => _isContextMenuOpen = true;
        menu.Closed += (_, _) => _isContextMenuOpen = false;

        bool autoStart = IsAutoStartEnabled();
        var autoItem = new MenuItem { Header = autoStart ? "✓ 开机自启（已开启）" : "开机自启（后台最小化）" };
        autoItem.Click += (_, _) =>
        {
            SetAutoStart(!autoStart);
            ShowStatus(!autoStart ? "已开启开机自启" : "已关闭开机自启");
        };
        menu.Items.Add(autoItem);

        var autoHideItem = new MenuItem { Header = _config.AutoHideOnDeactivate ? "✓ 点外部自动收起" : "   点外部自动收起（当前常驻）" };
        autoHideItem.Click += (_, _) =>
        {
            _config.AutoHideOnDeactivate = !_config.AutoHideOnDeactivate;
            DataStore.Save(_config);
            ShowStatus(_config.AutoHideOnDeactivate ? "已开启点外部自动收起（按住拖文件夹时仍会自动保持显示）" : "已关闭点外部自动收起（再次点任务栏图标收回）");
        };
        menu.Items.Add(autoHideItem);

        var dockItem = new MenuItem { Header = "复位到任务栏旁" };
        dockItem.Click += (_, _) =>
        {
            DockNearTaskbar();
            ShowStatus("已复位窗口位置");
        };
        menu.Items.Add(dockItem);

        var dataItem = new MenuItem { Header = "打开数据文件 (folders.json)" };
        dataItem.Click += (_, _) =>
        {
            try
            {
                Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{DataStore.DataFilePath}\"") { UseShellExecute = true });
            }
            catch { }
        };
        menu.Items.Add(dataItem);

        menu.Items.Add(new Separator());

        var exitItem = new MenuItem { Header = "彻底退出" };
        exitItem.Click += (_, _) =>
        {
            _allowRealClose = true;
            Close();
        };
        menu.Items.Add(exitItem);

        menu.PlacementTarget = MenuBtn;
        menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
        menu.IsOpen = true;
    }

    private void Minimize_Click(object sender, RoutedEventArgs e) => MinimizeFast();

    #endregion

    #region Categories

    private void Category_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (sender is Border b && b.Tag is string id)
        {
            _config.SelectedCategoryId = id;
            DataStore.Save(_config);
            if (!string.IsNullOrEmpty(SearchBox.Text))
            {
                SearchBox.Text = "";
            }
            else
            {
                RefreshItems();
            }
            UpdateCategoryHighlight();
        }
    }

    private void Category_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (sender is not Border b || b.DataContext is not CategoryGroup cat) return;

        var menu = new ContextMenu();
        menu.Opened += (_, _) => _isContextMenuOpen = true;
        menu.Closed += (_, _) => _isContextMenuOpen = false;

        var renameItem = new MenuItem { Header = "重命名分类" };
        renameItem.Click += (_, _) =>
        {
            var name = ShowInputDialog("重命名分类", cat.Name);
            if (!string.IsNullOrEmpty(name))
            {
                cat.Name = name;
                DataStore.Save(_config);
                RefreshItems();
            }
        };
        menu.Items.Add(renameItem);

        var delItem = new MenuItem { Header = "删除分类", IsEnabled = _config.Categories.Count > 1 };
        delItem.Click += (_, _) =>
        {
            _config.Categories.Remove(cat);
            if (_config.SelectedCategoryId == cat.Id)
            {
                _config.SelectedCategoryId = _config.Categories[0].Id;
            }
            DataStore.Save(_config);
            RefreshItems();
            UpdateCategoryHighlight();
            ShowStatus($"已删除分类「{cat.Name}」");
        };
        menu.Items.Add(delItem);

        menu.IsOpen = true;
        e.Handled = true;
    }

    private void NewCategory_Click(object sender, RoutedEventArgs e)
    {
        var name = ShowInputDialog("新建分类名称", "");
        if (string.IsNullOrEmpty(name)) return;

        var cat = new CategoryGroup { Name = name };
        _config.Categories.Add(cat);
        _config.SelectedCategoryId = cat.Id;
        DataStore.Save(_config);
        RefreshItems();
        UpdateCategoryHighlight();
        ShowStatus($"已新建分类「{name}」");
    }

    #endregion

    #region Folder Item Interaction & Context Menu

    private void ItemCard_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.DataContext is FolderItem item)
        {
            _dragStartPoint = e.GetPosition(this);
            _dragCandidate = item;
            _isDraggingInternal = false;
        }
    }

    private void ItemCard_MouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || _dragCandidate == null || _isDraggingInternal)
        {
            return;
        }

        var pos = e.GetPosition(this);
        if (Math.Abs(pos.X - _dragStartPoint.X) > 7 || Math.Abs(pos.Y - _dragStartPoint.Y) > 7)
        {
            _isDraggingInternal = true;
            var item = _dragCandidate;
            _dragCandidate = null;
            var data = new DataObject(InternalDragFormat, item);
            DragDrop.DoDragDrop((DependencyObject)sender, data, DragDropEffects.Move);
            _isDraggingInternal = false;
        }
    }

    private void ItemCard_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_isDraggingInternal) return;
        if (sender is FrameworkElement fe && fe.DataContext is FolderItem item && _dragCandidate == item)
        {
            _dragCandidate = null;
            OpenFolderItem(item);
        }
    }

    private void ItemCard_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement fe || fe.DataContext is not FolderItem item) return;

        var ownerCat = _config.Categories.FirstOrDefault(c => c.Items.Contains(item));
        var menu = new ContextMenu();
        menu.Opened += (_, _) => _isContextMenuOpen = true;
        menu.Closed += (_, _) => _isContextMenuOpen = false;

        var openItem = new MenuItem { Header = "打开" };
        openItem.Click += (_, _) => OpenFolderItem(item);
        menu.Items.Add(openItem);

        var termItem = new MenuItem { Header = "在终端中打开" };
        termItem.Click += (_, _) => OpenInTerminal(item);
        menu.Items.Add(termItem);

        var copyItem = new MenuItem { Header = "复制路径" };
        copyItem.Click += (_, _) =>
        {
            try
            {
                Clipboard.SetText(item.Path);
                ShowStatus($"已复制：{item.Path}");
            }
            catch { }
        };
        menu.Items.Add(copyItem);

        menu.Items.Add(new Separator());

        var renameItem = new MenuItem { Header = "重命名" };
        renameItem.Click += (_, _) =>
        {
            var newName = ShowInputDialog("重命名显示名称", item.Name);
            if (!string.IsNullOrEmpty(newName))
            {
                item.Name = newName;
                DataStore.Save(_config);
            }
        };
        menu.Items.Add(renameItem);

        if (_config.Categories.Count > 1 && ownerCat != null)
        {
            var moveMenu = new MenuItem { Header = "移动到分类" };
            foreach (var target in _config.Categories.Where(c => c != ownerCat))
            {
                var sub = new MenuItem { Header = target.Name };
                var tCat = target;
                sub.Click += (_, _) =>
                {
                    ownerCat.Items.Remove(item);
                    if (!tCat.Items.Any(i => i.Path.Equals(item.Path, StringComparison.OrdinalIgnoreCase)))
                    {
                        tCat.Items.Add(item);
                    }
                    DataStore.Save(_config);
                    RefreshItems();
                    ShowStatus($"已移动到「{tCat.Name}」");
                };
                moveMenu.Items.Add(sub);
            }
            menu.Items.Add(moveMenu);
        }

        menu.Items.Add(new Separator());

        var removeItem = new MenuItem { Header = "移除" };
        removeItem.Click += (_, _) =>
        {
            ownerCat?.Items.Remove(item);
            DataStore.Save(_config);
            RefreshItems();
            ShowStatus($"已移除「{item.Name}」");
        };
        menu.Items.Add(removeItem);

        menu.IsOpen = true;
        e.Handled = true;
    }

    private void OpenFolderItem(FolderItem item)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = item.Path,
                UseShellExecute = true
            });
            if (!_isPinned)
            {
                MinimizeFast();
            }
        }
        catch (Exception ex)
        {
            ShowStatus($"无法打开：{item.Name} ({ex.Message})");
        }
    }

    private void OpenInTerminal(FolderItem item)
    {
        var dir = Directory.Exists(item.Path) ? item.Path : Path.GetDirectoryName(item.Path);
        if (string.IsNullOrEmpty(dir)) return;

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "wt.exe",
                Arguments = $"-d \"{dir}\"",
                UseShellExecute = true
            });
        }
        catch
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    WorkingDirectory = dir,
                    UseShellExecute = true
                });
            }
            catch { }
        }

        if (!_isPinned)
        {
            MinimizeFast();
        }
    }

    #endregion

    #region Drag & Drop (External Files/Folders + Internal Reorder/Move)

    private void Window_DragEnter(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            _isExternalDragOver = true;
            e.Effects = DragDropEffects.Copy;
            DropOverlayText.Text = $"松开鼠标添加到「{CurrentCategory?.Name ?? "常用"}」";
            DropOverlay.Visibility = Visibility.Visible;
            e.Handled = true;
        }
    }

    private void Window_DragOver(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            e.Effects = DragDropEffects.Copy;
            e.Handled = true;
        }
        else if (e.Data.GetDataPresent(InternalDragFormat))
        {
            e.Effects = DragDropEffects.Move;
            e.Handled = true;
        }
        else
        {
            e.Effects = DragDropEffects.None;
        }
    }

    private void Window_DragLeave(object sender, DragEventArgs e)
    {
        var pt = e.GetPosition(this);
        if (pt.X <= 0 || pt.Y <= 0 || pt.X >= ActualWidth || pt.Y >= ActualHeight)
        {
            _isExternalDragOver = false;
            DropOverlay.Visibility = Visibility.Collapsed;
        }
    }

    private void Window_Drop(object sender, DragEventArgs e)
    {
        _isExternalDragOver = false;
        DropOverlay.Visibility = Visibility.Collapsed;

        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            if (e.Data.GetData(DataFormats.FileDrop) is string[] paths && CurrentCategory != null)
            {
                AddPathsToCategory(CurrentCategory, paths);
                RestoreAndFocus();
            }
            e.Handled = true;
        }
    }

    private void Category_DragOver(object sender, DragEventArgs e)
    {
        if (sender is not Border b) return;
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            e.Effects = DragDropEffects.Copy;
            b.Background = (Brush)Application.Current.Resources["BgCategorySelected"];
            if (b.DataContext is CategoryGroup cat)
            {
                DropOverlayText.Text = $"松开鼠标添加到「{cat.Name}」";
            }
            e.Handled = true;
        }
        else if (e.Data.GetDataPresent(InternalDragFormat))
        {
            e.Effects = DragDropEffects.Move;
            b.Background = (Brush)Application.Current.Resources["BgCategorySelected"];
            e.Handled = true;
        }
    }

    private void Category_DragLeave(object sender, DragEventArgs e)
    {
        UpdateCategoryHighlight();
    }

    private void Category_Drop(object sender, DragEventArgs e)
    {
        _isExternalDragOver = false;
        DropOverlay.Visibility = Visibility.Collapsed;

        if (sender is not Border b || b.DataContext is not CategoryGroup targetCat) return;

        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            if (e.Data.GetData(DataFormats.FileDrop) is string[] paths)
            {
                AddPathsToCategory(targetCat, paths);
                _config.SelectedCategoryId = targetCat.Id;
                DataStore.Save(_config);
                RefreshItems();
                RestoreAndFocus();
            }
            e.Handled = true;
        }
        else if (e.Data.GetDataPresent(InternalDragFormat) &&
                 e.Data.GetData(InternalDragFormat) is FolderItem dragged)
        {
            var sourceCat = _config.Categories.FirstOrDefault(c => c.Items.Contains(dragged));
            if (sourceCat != null && sourceCat != targetCat)
            {
                sourceCat.Items.Remove(dragged);
                if (!targetCat.Items.Any(i => i.Path.Equals(dragged.Path, StringComparison.OrdinalIgnoreCase)))
                {
                    targetCat.Items.Add(dragged);
                }
                DataStore.Save(_config);
                RefreshItems();
                ShowStatus($"已将「{dragged.Name}」移动到「{targetCat.Name}」");
            }
            e.Handled = true;
        }

        UpdateCategoryHighlight();
    }

    private void ItemCard_DragOver(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(InternalDragFormat))
        {
            e.Effects = DragDropEffects.Move;
            e.Handled = true;
        }
    }

    private void ItemCard_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(InternalDragFormat) &&
            e.Data.GetData(InternalDragFormat) is FolderItem dragged &&
            sender is FrameworkElement fe &&
            fe.DataContext is FolderItem target &&
            dragged != target)
        {
            var cat = CurrentCategory;
            if (cat != null)
            {
                int oldIdx = cat.Items.IndexOf(dragged);
                int newIdx = cat.Items.IndexOf(target);
                if (oldIdx >= 0 && newIdx >= 0)
                {
                    cat.Items.Move(oldIdx, newIdx);
                    DataStore.Save(_config);
                }
            }
            e.Handled = true;
        }
    }

    private void AddPathsToCategory(CategoryGroup cat, IEnumerable<string> paths)
    {
        int added = 0;
        int skipped = 0;

        foreach (var raw in paths)
        {
            var clean = raw.TrimEnd('\\');
            if (clean.Length == 2 && clean[1] == ':') clean += "\\"; // keep drive root like F:\

            if (cat.Items.Any(i => i.Path.Equals(clean, StringComparison.OrdinalIgnoreCase)))
            {
                skipped++;
                continue;
            }

            var name = Path.GetFileName(clean.TrimEnd('\\'));
            if (string.IsNullOrEmpty(name)) name = clean;

            cat.Items.Add(new FolderItem { Name = name, Path = clean });
            added++;
        }

        if (added > 0)
        {
            DataStore.Save(_config);
            RefreshItems();
            ShowStatus(skipped > 0
                ? $"已添加 {added} 项到「{cat.Name}」（跳过 {skipped} 个重复项）"
                : $"已添加 {added} 项到「{cat.Name}」");
        }
        else if (skipped > 0)
        {
            ShowStatus($"「{cat.Name}」中已存在该目录");
        }
    }

    #endregion

    #region Helpers (Dialog, Status, AutoStart)

    private string? ShowInputDialog(string prompt, string initialValue)
    {
        _isDialogOpen = true;
        try
        {
            var dlg = new InputDialog(prompt, initialValue) { Owner = this };
            return dlg.ShowDialog() == true ? dlg.ResultText : null;
        }
        finally
        {
            _isDialogOpen = false;
        }
    }

    private void ShowStatus(string message)
    {
        StatusText.Text = message;
        _statusResetTimer?.Stop();
        _statusResetTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
        _statusResetTimer.Tick += (_, _) =>
        {
            _statusResetTimer.Stop();
            StatusText.Text = _currentSkin.DefaultStatus;
        };
        _statusResetTimer.Start();
    }

    private static bool IsAutoStartEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunRegKey, false);
            return key?.GetValue(RunRegName) != null;
        }
        catch { return false; }
    }

    private static void SetAutoStart(bool enable)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunRegKey, true);
            if (key == null) return;
            if (enable)
            {
                var exe = Environment.ProcessPath;
                if (!string.IsNullOrEmpty(exe))
                {
                    key.SetValue(RunRegName, $"\"{exe}\" --minimized");
                }
            }
            else
            {
                key.DeleteValue(RunRegName, false);
            }
        }
        catch { }
    }

    #endregion
}
