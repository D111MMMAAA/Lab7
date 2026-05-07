using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace TextEditor
{
    public class ResultItem
    {
        public int Code { get; set; }
        public int Line { get; set; }
        public int StartColumn { get; set; }
        public int EndColumn { get; set; }
        public string Type { get; set; }
        public string Lexeme { get; set; }
        public string Location { get; set; }
        public string Message { get; set; }
        public bool IsError { get; set; }
    }

    public class ErrorItem
    {
        public int Line { get; set; }
        public int StartColumn { get; set; }
        public int EndColumn { get; set; }
        public string Lexeme { get; set; }
        public string Message { get; set; }
    }

    public class SyntaxErrorItem
    {
        public string Fragment { get; set; }
        public int Line { get; set; }
        public int Column { get; set; }
        public string Description { get; set; }
    }

    public partial class MainWindow : Window, INotifyPropertyChanged
    {
        private string currentFilePath;
        private bool isModified = false;
        private ObservableCollection<ResultItem> results = new ObservableCollection<ResultItem>();
        private ObservableCollection<ErrorItem> errors = new ObservableCollection<ErrorItem>();
        private ObservableCollection<SyntaxErrorItem> syntaxErrors = new ObservableCollection<SyntaxErrorItem>();
        private double currentFontSize = 12;
        private int tabCounter = 1;
        private string currentLanguage = "ru-RU";
        private bool isClosing = false;
        private DispatcherTimer updateTimer;
        private bool isDarkTheme = false;
        private bool isUpdatingLineNumbers = false;
        private bool _isUpdating = false;
        private bool _ignoreTextChanges = false;
        private readonly LexicalAnalyzer lexicalAnalyzer = new LexicalAnalyzer();
        private readonly SyntaxAnalyzer syntaxAnalyzer = new SyntaxAnalyzer();
        private readonly SemanticAnalyzer semanticAnalyzer = new SemanticAnalyzer();
        private SemanticAnalyzer.SemanticAnalysisResult lastSemanticResult;

        public event PropertyChangedEventHandler PropertyChanged;

        public ObservableCollection<ResultItem> Results
        {
            get { return results; }
            set
            {
                results = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Results"));
            }
        }

        public ObservableCollection<ErrorItem> Errors
        {
            get { return errors; }
            set
            {
                errors = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Errors"));
            }
        }

        public ObservableCollection<SyntaxErrorItem> SyntaxErrors
        {
            get { return syntaxErrors; }
        }

        public MainWindow()
        {
            try
            {
                InitializeComponent();
                DataContext = this;

                // Устанавливаем ItemsSource для таблиц ошибок
                SyntaxErrorsListView.ItemsSource = SyntaxErrors;

                updateTimer = new DispatcherTimer();
                updateTimer.Interval = TimeSpan.FromMilliseconds(500);
                updateTimer.Tick += UpdateTimer_Tick;
                updateTimer.Start();

                UpdateLineNumbers();
                UpdateStatusBar();
                UpdateUILanguage();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка при инициализации: {ex.Message}", "Ошибка",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void UpdateTimer_Tick(object sender, EventArgs e)
        {
            try
            {
                UpdateStatusBar();
            }
            catch { }
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            try
            {
                string[] args = Environment.GetCommandLineArgs();
                if (args.Length > 1 && File.Exists(args[1]))
                {
                    OpenFile(args[1]);
                }
            }
            catch { }
        }

        private void Window_KeyDown(object sender, KeyEventArgs e)
        {
            try
            {
                if (e.Key == Key.F1)
                {
                    Help_Click(sender, e);
                    e.Handled = true;
                }
                else if (e.Key == Key.F5)
                {
                    StartAnalysis_Click(sender, e);
                    e.Handled = true;
                }
            }
            catch { }
        }

        private void Window_Closing(object sender, CancelEventArgs e)
        {
            try
            {
                if (isClosing) return;

                if (!CheckSaveChanges())
                {
                    e.Cancel = true;
                    return;
                }

                isClosing = true;

                if (updateTimer != null)
                {
                    updateTimer.Stop();
                    updateTimer = null;
                }

                Application.Current.Shutdown();
                Process.GetCurrentProcess().Kill();
            }
            catch
            {
                Environment.Exit(0);
            }
        }

        // ==================== СИНХРОНИЗАЦИЯ ПРОКРУТКИ ====================
        private void EditorTextBox_ScrollChanged(object sender, ScrollChangedEventArgs e)
        {
            try
            {
                if (isUpdatingLineNumbers) return;

                isUpdatingLineNumbers = true;

                var scrollViewer = FindVisualChild<ScrollViewer>(EditorTextBox);
                if (scrollViewer != null && LineNumbersScrollViewer != null)
                {
                    LineNumbersScrollViewer.ScrollToVerticalOffset(scrollViewer.VerticalOffset);
                }

                isUpdatingLineNumbers = false;
            }
            catch { }
        }

        private T FindVisualChild<T>(DependencyObject parent) where T : DependencyObject
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                if (child != null && child is T)
                    return (T)child;
                else
                {
                    var descendant = FindVisualChild<T>(child);
                    if (descendant != null)
                        return descendant;
                }
            }
            return null;
        }

        // ==================== ПЕРЕКЛЮЧЕНИЕ ТЕМЫ ====================
        private void LightTheme_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                isDarkTheme = false;
                LightThemeMenuItem.IsChecked = true;
                DarkThemeMenuItem.IsChecked = false;
                ApplyTheme();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка при смене темы: {ex.Message}");
            }
        }

        private void DarkTheme_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                isDarkTheme = true;
                LightThemeMenuItem.IsChecked = false;
                DarkThemeMenuItem.IsChecked = true;
                ApplyTheme();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка при смене темы: {ex.Message}");
            }
        }

        private void ApplyTheme()
        {
            try
            {
                if (isDarkTheme)
                {
                    // Темная тема
                    Background = new SolidColorBrush(Color.FromRgb(30, 30, 30));

                    MainMenu.Background = new SolidColorBrush(Color.FromRgb(45, 45, 45));
                    MainMenu.Foreground = Brushes.White;

                    MainToolBarTray.Background = new SolidColorBrush(Color.FromRgb(60, 60, 60));

                    EditorTabControl.Background = new SolidColorBrush(Color.FromRgb(30, 30, 30));
                    EditorTabControl.Foreground = Brushes.White;

                    foreach (TabItem tab in EditorTabControl.Items)
                    {
                        tab.Background = new SolidColorBrush(Color.FromRgb(45, 45, 45));
                        tab.Foreground = Brushes.White;

                        var grid = tab.Content as Grid;
                        if (grid != null)
                        {
                            var lineNumbersScroll = grid.Children.OfType<ScrollViewer>().FirstOrDefault();
                            if (lineNumbersScroll != null)
                            {
                                lineNumbersScroll.Background = new SolidColorBrush(Color.FromRgb(60, 60, 60));
                                var lineNumbers = lineNumbersScroll.Content as ItemsControl;
                                if (lineNumbers != null)
                                {
                                    lineNumbers.Background = new SolidColorBrush(Color.FromRgb(60, 60, 60));
                                    foreach (var item in lineNumbers.Items)
                                    {
                                        var container = lineNumbers.ItemContainerGenerator.ContainerFromItem(item);
                                        if (container is ContentPresenter presenter)
                                        {
                                            var textBlock = FindVisualChild<TextBlock>(presenter);
                                            if (textBlock != null)
                                                textBlock.Foreground = Brushes.LightGray;
                                        }
                                    }
                                }
                            }

                            var editor = grid.Children.OfType<RichTextBox>().FirstOrDefault();
                            if (editor != null)
                            {
                                editor.Background = new SolidColorBrush(Color.FromRgb(30, 30, 30));
                                editor.Foreground = Brushes.LightGray;
                                editor.BorderBrush = new SolidColorBrush(Color.FromRgb(80, 80, 80));
                            }
                        }
                    }

                    MainSplitter.Background = new SolidColorBrush(Color.FromRgb(80, 80, 80));

                    OutputTabControl.Background = new SolidColorBrush(Color.FromRgb(30, 30, 30));
                    OutputTabControl.Foreground = Brushes.White;

                    foreach (TabItem tab in OutputTabControl.Items)
                    {
                        tab.Background = new SolidColorBrush(Color.FromRgb(45, 45, 45));
                        tab.Foreground = Brushes.White;
                    }

                    ResultsListView.Background = new SolidColorBrush(Color.FromRgb(30, 30, 30));
                    ResultsListView.Foreground = Brushes.LightGray;

                    OutputTextBox.Background = new SolidColorBrush(Color.FromRgb(30, 30, 30));
                    OutputTextBox.Foreground = Brushes.LightGray;
                    OutputTextBox.BorderBrush = new SolidColorBrush(Color.FromRgb(80, 80, 80));

                    ErrorsListView.Background = new SolidColorBrush(Color.FromRgb(30, 30, 30));
                    ErrorsListView.Foreground = Brushes.LightGray;

                    MainStatusBar.Background = new SolidColorBrush(Color.FromRgb(45, 45, 45));
                    MainStatusBar.Foreground = Brushes.White;

                    UpdateMenuItemsColor(Brushes.White);
                }
                else
                {
                    // Светлая тема
                    Background = SystemColors.WindowBrush;

                    MainMenu.Background = new SolidColorBrush(Color.FromRgb(240, 240, 240));
                    MainMenu.Foreground = Brushes.Black;

                    MainToolBarTray.Background = new SolidColorBrush(Color.FromRgb(245, 245, 245));

                    EditorTabControl.Background = SystemColors.WindowBrush;
                    EditorTabControl.Foreground = Brushes.Black;

                    foreach (TabItem tab in EditorTabControl.Items)
                    {
                        tab.Background = SystemColors.WindowBrush;
                        tab.Foreground = Brushes.Black;

                        var grid = tab.Content as Grid;
                        if (grid != null)
                        {
                            var lineNumbersScroll = grid.Children.OfType<ScrollViewer>().FirstOrDefault();
                            if (lineNumbersScroll != null)
                            {
                                lineNumbersScroll.Background = new SolidColorBrush(Color.FromRgb(240, 240, 240));
                                var lineNumbers = lineNumbersScroll.Content as ItemsControl;
                                if (lineNumbers != null)
                                {
                                    lineNumbers.Background = new SolidColorBrush(Color.FromRgb(240, 240, 240));
                                    foreach (var item in lineNumbers.Items)
                                    {
                                        var container = lineNumbers.ItemContainerGenerator.ContainerFromItem(item);
                                        if (container is ContentPresenter presenter)
                                        {
                                            var textBlock = FindVisualChild<TextBlock>(presenter);
                                            if (textBlock != null)
                                                textBlock.Foreground = new SolidColorBrush(Color.FromRgb(102, 102, 102));
                                        }
                                    }
                                }
                            }

                            var editor = grid.Children.OfType<RichTextBox>().FirstOrDefault();
                            if (editor != null)
                            {
                                editor.Background = Brushes.White;
                                editor.Foreground = Brushes.Black;
                                editor.BorderBrush = new SolidColorBrush(Color.FromRgb(204, 204, 204));
                            }
                        }
                    }

                    MainSplitter.Background = new SolidColorBrush(Color.FromRgb(204, 204, 204));

                    OutputTabControl.Background = SystemColors.WindowBrush;
                    OutputTabControl.Foreground = Brushes.Black;

                    foreach (TabItem tab in OutputTabControl.Items)
                    {
                        tab.Background = SystemColors.WindowBrush;
                        tab.Foreground = Brushes.Black;
                    }

                    ResultsListView.Background = Brushes.White;
                    ResultsListView.Foreground = Brushes.Black;

                    OutputTextBox.Background = Brushes.White;
                    OutputTextBox.Foreground = Brushes.Black;
                    OutputTextBox.BorderBrush = new SolidColorBrush(Color.FromRgb(204, 204, 204));

                    ErrorsListView.Background = Brushes.White;
                    ErrorsListView.Foreground = Brushes.Black;

                    MainStatusBar.Background = new SolidColorBrush(Color.FromRgb(240, 240, 240));
                    MainStatusBar.Foreground = Brushes.Black;

                    UpdateMenuItemsColor(Brushes.Black);
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Error applying theme: {ex.Message}");
            }
        }

        private void UpdateMenuItemsColor(SolidColorBrush color)
        {
            try
            {
                UpdateMenuItemColor(FileMenu, color);
                UpdateMenuItemColor(EditMenu, color);
                UpdateMenuItemColor(ViewMenu, color);
                UpdateMenuItemColor(RunMenu, color);
                UpdateMenuItemColor(HelpMenu, color);
            }
            catch { }
        }

        private void UpdateMenuItemColor(MenuItem menuItem, SolidColorBrush color)
        {
            if (menuItem == null) return;

            menuItem.Foreground = color;

            foreach (var item in menuItem.Items)
            {
                if (item is MenuItem subItem)
                {
                    subItem.Foreground = color;
                    UpdateMenuItemColor(subItem, color);
                }
            }
        }

        // ==================== ПЕРЕКЛЮЧЕНИЕ ЯЗЫКА ====================
        private void SetRussianLanguage_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                currentLanguage = "ru-RU";
                RussianLanguageMenuItem.IsChecked = true;
                EnglishLanguageMenuItem.IsChecked = false;
                UpdateUILanguage();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка при смене языка: {ex.Message}");
            }
        }

        private void SetEnglishLanguage_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                currentLanguage = "en-US";
                RussianLanguageMenuItem.IsChecked = false;
                EnglishLanguageMenuItem.IsChecked = true;
                UpdateUILanguage();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error changing language: {ex.Message}");
            }
        }

        private void UpdateUILanguage()
        {
            try
            {
                if (currentLanguage == "ru-RU")
                {
                    Title = "Текстовый редактор с языковым процессором";

                    FileMenu.Header = "_Файл";
                    NewMenuItem.Header = "_Создать";
                    OpenMenuItem.Header = "_Открыть...";
                    SaveMenuItem.Header = "_Сохранить";
                    SaveAsMenuItem.Header = "Сохранить _как...";
                    ExitMenuItem.Header = "_Выход";

                    EditMenu.Header = "_Правка";
                    UndoMenuItem.Header = "_Отменить";
                    RedoMenuItem.Header = "_Повторить";
                    CutMenuItem.Header = "_Вырезать";
                    CopyMenuItem.Header = "К_опировать";
                    PasteMenuItem.Header = "_Вставить";
                    DeleteMenuItem.Header = "_Удалить";
                    SelectAllMenuItem.Header = "Выделить _все";

                    ViewMenu.Header = "_Вид";
                    IncreaseFontMenuItem.Header = "_Увеличить текст";
                    DecreaseFontMenuItem.Header = "_Уменьшить текст";
                    ResetFontMenuItem.Header = "Сбросить _масштаб";
                    ThemeMenu.Header = "_Тема";
                    LightThemeMenuItem.Header = "Светлая";
                    DarkThemeMenuItem.Header = "Темная";
                    LanguageMenu.Header = "_Язык интерфейса";
                    RussianLanguageMenuItem.Header = "Русский";
                    EnglishLanguageMenuItem.Header = "English";

                    RunMenu.Header = "_Пуск";
                    StartMenuItem.Header = "_Пуск";
                    ShowAstMenuItem.Header = "Показать AST";

                    HelpMenu.Header = "_Справка";
                    HelpMenuItem.Header = "_Справка";
                    AboutMenuItem.Header = "_О программе";

                    NewButton.ToolTip = "Создать (Ctrl+N)";
                    OpenButton.ToolTip = "Открыть (Ctrl+O)";
                    SaveButton.ToolTip = "Сохранить (Ctrl+S)";
                    CutButton.ToolTip = "Вырезать (Ctrl+X)";
                    CopyButton.ToolTip = "Копировать (Ctrl+C)";
                    PasteButton.ToolTip = "Вставить (Ctrl+V)";
                    UndoButton.ToolTip = "Отменить (Ctrl+Z)";
                    RedoButton.ToolTip = "Повторить (Ctrl+Y)";
                    DeleteButton.ToolTip = "Удалить (Del)";
                    StartButton.ToolTip = "Пуск (F5)";
                    ShowAstButton.ToolTip = "Показать AST";
                    HelpButton.ToolTip = "Справка (F1)";
                    SizeLabel.Content = "Размер:";
                    ZoomInButton.ToolTip = "Увеличить";
                    ZoomOutButton.ToolTip = "Уменьшить";

                    ResultsTab.Header = "Результаты анализа";
                    OutputTab.Header = "Вывод";
                    ErrorsTab.Header = "Ошибки";

                    var resultsView = ResultsListView.View as GridView;
                    if (resultsView != null)
                    {
                        resultsView.Columns[0].Header = "Код";
                        resultsView.Columns[1].Header = "Тип лексемы";
                        resultsView.Columns[2].Header = "Лексема";
                        resultsView.Columns[3].Header = "Местоположение";
                        resultsView.Columns[4].Header = "Сообщение";
                    }

                    var errorsView = ErrorsListView.View as GridView;
                    if (errorsView != null)
                    {
                        errorsView.Columns[0].Header = "Строка";
                        errorsView.Columns[1].Header = "Начало";
                        errorsView.Columns[2].Header = "Конец";
                        errorsView.Columns[3].Header = "Символ";
                        errorsView.Columns[4].Header = "Ошибка";
                    }

                    StatusText.Text = "Готов";
                }
                else
                {
                    Title = "Text Editor with Language Processor";

                    FileMenu.Header = "_File";
                    NewMenuItem.Header = "_New";
                    OpenMenuItem.Header = "_Open...";
                    SaveMenuItem.Header = "_Save";
                    SaveAsMenuItem.Header = "Save _As...";
                    ExitMenuItem.Header = "E_xit";

                    EditMenu.Header = "_Edit";
                    UndoMenuItem.Header = "_Undo";
                    RedoMenuItem.Header = "_Redo";
                    CutMenuItem.Header = "Cu_t";
                    CopyMenuItem.Header = "_Copy";
                    PasteMenuItem.Header = "_Paste";
                    DeleteMenuItem.Header = "_Delete";
                    SelectAllMenuItem.Header = "Select _All";

                    ViewMenu.Header = "_View";
                    IncreaseFontMenuItem.Header = "_Increase Font Size";
                    DecreaseFontMenuItem.Header = "_Decrease Font Size";
                    ResetFontMenuItem.Header = "_Reset Zoom";
                    ThemeMenu.Header = "_Theme";
                    LightThemeMenuItem.Header = "Light";
                    DarkThemeMenuItem.Header = "Dark";
                    LanguageMenu.Header = "_Language";
                    RussianLanguageMenuItem.Header = "Russian";
                    EnglishLanguageMenuItem.Header = "English";

                    RunMenu.Header = "_Run";
                    StartMenuItem.Header = "_Start";
                    ShowAstMenuItem.Header = "Show AST";

                    HelpMenu.Header = "_Help";
                    HelpMenuItem.Header = "_Help";
                    AboutMenuItem.Header = "_About";

                    NewButton.ToolTip = "New (Ctrl+N)";
                    OpenButton.ToolTip = "Open (Ctrl+O)";
                    SaveButton.ToolTip = "Save (Ctrl+S)";
                    CutButton.ToolTip = "Cut (Ctrl+X)";
                    CopyButton.ToolTip = "Copy (Ctrl+C)";
                    PasteButton.ToolTip = "Paste (Ctrl+V)";
                    UndoButton.ToolTip = "Undo (Ctrl+Z)";
                    RedoButton.ToolTip = "Redo (Ctrl+Y)";
                    DeleteButton.ToolTip = "Delete (Del)";
                    StartButton.ToolTip = "Start (F5)";
                    ShowAstButton.ToolTip = "Show AST";
                    HelpButton.ToolTip = "Help (F1)";
                    SizeLabel.Content = "Size:";
                    ZoomInButton.ToolTip = "Zoom In";
                    ZoomOutButton.ToolTip = "Zoom Out";

                    ResultsTab.Header = "Analysis Results";
                    OutputTab.Header = "Output";
                    ErrorsTab.Header = "Errors";

                    var resultsView = ResultsListView.View as GridView;
                    if (resultsView != null)
                    {
                        resultsView.Columns[0].Header = "Code";
                        resultsView.Columns[1].Header = "Token type";
                        resultsView.Columns[2].Header = "Lexeme";
                        resultsView.Columns[3].Header = "Location";
                        resultsView.Columns[4].Header = "Message";
                    }

                    var errorsView = ErrorsListView.View as GridView;
                    if (errorsView != null)
                    {
                        errorsView.Columns[0].Header = "Line";
                        errorsView.Columns[1].Header = "Start";
                        errorsView.Columns[2].Header = "End";
                        errorsView.Columns[3].Header = "Symbol";
                        errorsView.Columns[4].Header = "Error";
                    }

                    StatusText.Text = "Ready";
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Error updating UI language: {ex.Message}");
            }
        }

        // ==================== МЕНЮ ФАЙЛ ====================
        private void NewFile_Click(object sender, RoutedEventArgs e) => NewFile();
        private void OpenFile_Click(object sender, RoutedEventArgs e) => OpenFile();
        private void SaveFile_Click(object sender, RoutedEventArgs e) => SaveFile();
        private void SaveAsFile_Click(object sender, RoutedEventArgs e) => SaveAsFile();
        private void StartAnalysis_Click(object sender, RoutedEventArgs e) => AnalyzeCurrentDocument();
        private void ShowAst_Click(object sender, RoutedEventArgs e) => ShowAstGraph();

        private void Exit_Click(object sender, RoutedEventArgs e)
        {
            try { Close(); } catch { Environment.Exit(0); }
        }

        // ==================== МЕНЮ ПРАВКА ====================
        private void Undo_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var editor = GetCurrentEditor();
                if (editor != null && editor.CanUndo)
                    editor.Undo();
            }
            catch { }
        }

        private void Redo_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var editor = GetCurrentEditor();
                if (editor != null && editor.CanRedo)
                    editor.Redo();
            }
            catch { }
        }

        private void Cut_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var editor = GetCurrentEditor();
                if (editor != null)
                    editor.Cut();
            }
            catch { }
        }

        private void Copy_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var editor = GetCurrentEditor();
                if (editor != null)
                    editor.Copy();
            }
            catch { }
        }

        private void Paste_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var editor = GetCurrentEditor();
                if (editor != null)
                    editor.Paste();
            }
            catch { }
        }

        private void Delete_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var editor = GetCurrentEditor();
                if (editor != null)
                {
                    editor.Selection.Text = "";
                }
            }
            catch { }
        }

        private void SelectAll_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var editor = GetCurrentEditor();
                if (editor != null)
                    editor.SelectAll();
            }
            catch { }
        }

        // ==================== МЕНЮ ВИД ====================
        private void IncreaseFontSize_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                currentFontSize = Math.Min(currentFontSize + 2, 48);
                UpdateFontSize();
            }
            catch { }
        }

        private void DecreaseFontSize_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                currentFontSize = Math.Max(currentFontSize - 2, 8);
                UpdateFontSize();
            }
            catch { }
        }

        private void ResetFontSize_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                currentFontSize = 12;
                UpdateFontSize();
            }
            catch { }
        }

        private void FontSizeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            try
            {
                if (FontSizeCombo.SelectedItem is ComboBoxItem item &&
                    double.TryParse(item.Content.ToString(), out double size))
                {
                    currentFontSize = size;
                    UpdateFontSize();
                }
            }
            catch { }
        }

        private void UpdateFontSize()
        {
            try
            {
                var editor = GetCurrentEditor();
                if (editor != null)
                {
                    editor.FontSize = currentFontSize;
                    
                    // Обновляем размер шрифта нумерации строк
                    var currentTab = EditorTabControl.SelectedItem as TabItem;
                    if (currentTab != null)
                    {
                        var grid = currentTab.Content as Grid;
                        var lineNumbersScroll = grid?.Children.OfType<ScrollViewer>().FirstOrDefault();
                        var lineNumbers = lineNumbersScroll?.Content as ItemsControl;
                        if (lineNumbers != null)
                        {
                            lineNumbers.FontSize = currentFontSize;
                        }
                    }
                    
                    ZoomText.Text = $"{(int)((currentFontSize / 12) * 100)}%";

                    foreach (ComboBoxItem item in FontSizeCombo.Items)
                    {
                        if (item.Content.ToString() == currentFontSize.ToString())
                        {
                            FontSizeCombo.SelectedItem = item;
                            break;
                        }
                    }
                }
            }
            catch { }
        }

        // ==================== МЕНЮ СПРАВКА ====================
        private void Help_Click(object sender, RoutedEventArgs e)
        {
            string helpText = currentLanguage == "ru-RU" ?
                "СПРАВКА ПО ПРОГРАММЕ\n\n" +
                "ОСНОВНЫЕ ФУНКЦИИ:\n" +
                "• Создать (Ctrl+N) - создание нового документа\n" +
                "• Открыть (Ctrl+O) - открытие существующего файла\n" +
                "• Сохранить (Ctrl+S) - сохранение текущего документа\n" +
                "• Сохранить как - сохранение под новым именем\n\n" +
                "ПРАВКА:\n" +
                "• Отменить (Ctrl+Z) - отмена последнего действия\n" +
                "• Повторить (Ctrl+Y) - повтор отмененного действия\n" +
                "• Вырезать (Ctrl+X) - вырезание выделенного текста\n" +
                "• Копировать (Ctrl+C) - копирование выделенного текста\n" +
                "• Вставить (Ctrl+V) - вставка текста\n" +
                "• Удалить (Del) - удаление выделенного текста\n" +
                "• Выделить все (Ctrl+A) - выделение всего текста\n\n" +
                "ВИД:\n" +
                "• Увеличить текст (Ctrl++) - увеличение шрифта\n" +
                "• Уменьшить текст (Ctrl+-) - уменьшение шрифта\n" +
                "• Сбросить масштаб (Ctrl+0) - стандартный размер\n" +
                "• Тема - переключение между светлой и темной темой\n\n" +
                "АНАЛИЗ:\n" +
                "• Пуск (F5) - запуск встроенного лексера\n" +
                "• Показать AST - открыть графическое дерево AST\n" +
                "• Пуск через lexer.exe (F6) - запуск внешнего FLEX-лексера\n\n" +
                "ДОПОЛНИТЕЛЬНО:\n" +
                "• Подсветка синтаксиса для C#\n" +
                "• Нумерация строк\n" +
                "• Анализ кода с выводом ошибок\n" +
                "• Перетаскивание файлов в окно\n" +
                "• Множество вкладок\n" +
                "• Изменение размера шрифта\n" +
                "• Выбор языка интерфейса\n" +
                "• Строка состояния с информацией"
                :
                "HELP\n\n" +
                "MAIN FUNCTIONS:\n" +
                "• New (Ctrl+N) - create new document\n" +
                "• Open (Ctrl+O) - open existing file\n" +
                "• Save (Ctrl+S) - save current document\n" +
                "• Save As - save with new name\n\n" +
                "EDIT:\n" +
                "• Undo (Ctrl+Z) - undo last action\n" +
                "• Redo (Ctrl+Y) - redo undone action\n" +
                "• Cut (Ctrl+X) - cut selected text\n" +
                "• Copy (Ctrl+C) - copy selected text\n" +
                "• Paste (Ctrl+V) - paste text\n" +
                "• Delete (Del) - delete selected text\n" +
                "• Select All (Ctrl+A) - select all text\n\n" +
                "VIEW:\n" +
                "• Increase Font (Ctrl++) - increase font size\n" +
                "• Decrease Font (Ctrl+-) - decrease font size\n" +
                "• Reset Zoom (Ctrl+0) - standard size\n" +
                "• Theme - switch between light and dark theme\n\n" +
                "ANALYSIS:\n" +
                "• Start (F5) - run built-in lexer\n" +
                "• Show AST - open graphical AST tree\n" +
                "• Run via lexer.exe (F6) - run external FLEX lexer\n\n" +
                "ADDITIONAL:\n" +
                "• C# syntax highlighting\n" +
                "• Line numbering\n" +
                "• Code analysis with error output\n" +
                "• Drag & drop files\n" +
                "• Multiple tabs\n" +
                "• Font size adjustment\n" +
                "• Language selection\n" +
                "• Status bar with information";

            MessageBox.Show(helpText, currentLanguage == "ru-RU" ? "Справка" : "Help",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }
        

        private void About_Click(object sender, RoutedEventArgs e)
        {
            string aboutText = "ТЕКСТОВЫЙ РЕДАКТОР С ЯЗЫКОВЫМ ПРОЦЕССОРОМ\n\n" +
                              "Автор: Шипунов Д. Н.\n\n" +
                              "Лабораторная работа по дисциплине\n" +
                              "\"Теория формальных языков и компиляторов\"";

            MessageBox.Show(aboutText, "О программе", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        // ==================== ОСНОВНЫЕ ФУНКЦИИ ====================
        private void NewFile()
        {
            try
            {
                if (!CheckSaveChanges()) return;

                tabCounter++;
                string tabName = currentLanguage == "ru-RU" ?
                    $"Новый документ {tabCounter}" :
                    $"New Document {tabCounter}";

                var newTab = new TabItem { Header = tabName, Tag = null };
                var grid = new Grid();
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                var lineNumbersScroll = new ScrollViewer
                {
                    HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                    Background = new SolidColorBrush(Color.FromRgb(240, 240, 240)),
                    VerticalAlignment = VerticalAlignment.Stretch
                };
                lineNumbersScroll.SetValue(Grid.ColumnProperty, 0);

                var lineNumbers = new ItemsControl
                {
                    FontFamily = new FontFamily("Consolas"),
                    FontSize = currentFontSize,
                    Background = new SolidColorBrush(Color.FromRgb(240, 240, 240)),
                    Padding = new Thickness(5, 2, 5, 2)
                };
                lineNumbersScroll.Content = lineNumbers;

                var editor = new RichTextBox
                {
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                    HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                    FontFamily = new FontFamily("Consolas"),
                    FontSize = currentFontSize,
                    SpellCheck = { IsEnabled = true },
                    BorderThickness = new Thickness(1),
                    BorderBrush = new SolidColorBrush(Color.FromRgb(204, 204, 204)),
                    Padding = new Thickness(5, 0, 5, 0)
                };
                
                editor.TextChanged += EditorTextBox_TextChanged;
                editor.PreviewKeyDown += EditorTextBox_PreviewKeyDown;
                editor.SetValue(Grid.ColumnProperty, 1);

                grid.Children.Add(lineNumbersScroll);
                grid.Children.Add(editor);
                newTab.Content = grid;

                EditorTabControl.Items.Add(newTab);
                EditorTabControl.SelectedItem = newTab;

                UpdateCurrentFileInfo(null, false);
                UpdateLineNumbers();

                ApplyTheme();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка при создании файла: {ex.Message}", "Ошибка",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void OpenFile(string filePath = null)
        {
            try
            {
                if (!CheckSaveChanges()) return;

                if (filePath == null)
                {
                    var dialog = new Microsoft.Win32.OpenFileDialog
                    {
                        Filter = "Текстовые файлы (*.txt)|*.txt|Все файлы (*.*)|*.*",
                        Title = currentLanguage == "ru-RU" ? "Открыть файл" : "Open file"
                    };

                    if (dialog.ShowDialog() != true)
                        return;

                    filePath = dialog.FileName;
                }

                string content = File.ReadAllText(filePath, Encoding.UTF8);
                string tabName = System.IO.Path.GetFileName(filePath);

                var newTab = new TabItem { Header = tabName, Tag = filePath };
                var grid = new Grid();
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                var lineNumbersScroll = new ScrollViewer
                {
                    HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                    Background = new SolidColorBrush(Color.FromRgb(240, 240, 240)),
                    VerticalAlignment = VerticalAlignment.Stretch
                };
                lineNumbersScroll.SetValue(Grid.ColumnProperty, 0);

                var lineNumbers = new ItemsControl
                {
                    FontFamily = new FontFamily("Consolas"),
                    FontSize = currentFontSize,
                    Background = new SolidColorBrush(Color.FromRgb(240, 240, 240)),
                    Padding = new Thickness(5, 2, 5, 2)
                };
                lineNumbersScroll.Content = lineNumbers;

                var editor = new RichTextBox
                {
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                    HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                    FontFamily = new FontFamily("Consolas"),
                    FontSize = currentFontSize,
                    SpellCheck = { IsEnabled = true },
                    BorderThickness = new Thickness(1),
                    BorderBrush = new SolidColorBrush(Color.FromRgb(204, 204, 204)),
                    Padding = new Thickness(5, 0, 5, 0)
                };
                
                editor.TextChanged += EditorTextBox_TextChanged;
                editor.PreviewKeyDown += EditorTextBox_PreviewKeyDown;
                editor.SetValue(Grid.ColumnProperty, 1);

                _ignoreTextChanges = true;
                var range = new TextRange(editor.Document.ContentStart, editor.Document.ContentEnd);
                range.Text = content;
                _ignoreTextChanges = false;

                grid.Children.Add(lineNumbersScroll);
                grid.Children.Add(editor);
                newTab.Content = grid;

                EditorTabControl.Items.Add(newTab);
                EditorTabControl.SelectedItem = newTab;

                UpdateCurrentFileInfo(filePath, false);
                UpdateLineNumbers();
                AnalyzeCurrentDocument();

                ApplyTheme();

                StatusText.Text = (currentLanguage == "ru-RU" ? "Файл открыт: " : "File opened: ") + filePath;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка при открытии файла: {ex.Message}", "Ошибка",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void SaveFile()
        {
            try
            {
                var currentTab = EditorTabControl.SelectedItem as TabItem;
                if (currentTab == null) return;

                string filePath = currentTab.Tag as string;

                if (string.IsNullOrEmpty(filePath))
                {
                    SaveAsFile();
                    return;
                }

                var grid = currentTab.Content as Grid;
                var editor = grid?.Children.OfType<RichTextBox>().FirstOrDefault();

                if (editor != null)
                {
                    string content = GetEditorText(editor);
                    File.WriteAllText(filePath, content, Encoding.UTF8);

                    currentTab.Header = System.IO.Path.GetFileName(filePath);
                    UpdateCurrentFileInfo(filePath, false);
                    StatusText.Text = (currentLanguage == "ru-RU" ? "Файл сохранен: " : "File saved: ") + filePath;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка при сохранении файла: {ex.Message}", "Ошибка",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void SaveAsFile()
        {
            try
            {
                var dialog = new Microsoft.Win32.SaveFileDialog
                {
                    Filter = "Текстовые файлы (*.txt)|*.txt|Все файлы (*.*)|*.*",
                    Title = currentLanguage == "ru-RU" ? "Сохранить файл как" : "Save file as"
                };

                if (dialog.ShowDialog() == true)
                {
                    var currentTab = EditorTabControl.SelectedItem as TabItem;
                    if (currentTab != null)
                    {
                        currentTab.Tag = dialog.FileName;
                        SaveFile();
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка при сохранении файла: {ex.Message}", "Ошибка",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private bool CheckSaveChanges()
        {
            try
            {
                if (!isModified) return true;

                var result = MessageBox.Show(
                    currentLanguage == "ru-RU" ? "Сохранить изменения в файле?" : "Save changes to file?",
                    currentLanguage == "ru-RU" ? "Сохранение" : "Save",
                    MessageBoxButton.YesNoCancel,
                    MessageBoxImage.Question);

                switch (result)
                {
                    case MessageBoxResult.Yes:
                        SaveFile();
                        return true;
                    case MessageBoxResult.No:
                        return true;
                    case MessageBoxResult.Cancel:
                        return false;
                    default:
                        return false;
                }
            }
            catch
            {
                return true;
            }
        }

        private void UpdateCurrentFileInfo(string filePath, bool modified)
        {
            try
            {
                currentFilePath = filePath;
                isModified = modified;

                var currentTab = EditorTabControl.SelectedItem as TabItem;
                if (currentTab != null && !string.IsNullOrEmpty(filePath))
                {
                    string fileName = System.IO.Path.GetFileName(filePath);
                    currentTab.Header = modified ? fileName + "*" : fileName;
                }

                UpdateTitle();
            }
            catch { }
        }

        private void UpdateTitle()
        {
            try
            {
                var currentTab = EditorTabControl.SelectedItem as TabItem;
                string fileName = currentLanguage == "ru-RU" ? "Новый документ" : "New document";

                if (currentTab != null)
                {
                    fileName = currentTab.Header.ToString().Replace("*", "");
                }

                Title = $"{(currentLanguage == "ru-RU" ? "Текстовый редактор" : "Text Editor")} - {fileName}{(isModified ? "*" : "")}";
            }
            catch { }
        }

        private void ShowAstGraph()
        {
            if (lastSemanticResult == null || lastSemanticResult.AstRoot == null || lastSemanticResult.AstRoot.Declarations.Count == 0)
            {
                MessageBox.Show(
                    currentLanguage == "ru-RU"
                        ? "AST недоступно. Сначала выполните анализ корректной строки."
                        : "AST is unavailable. Run analysis for a valid input first.",
                    "AST",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                return;
            }

            var window = new AstGraphWindow(lastSemanticResult.AstRoot)
            {
                Owner = this
            };
            window.Show();
        }

        private void AnalyzeCurrentDocument()
        {
            try
            {
                var editor = GetCurrentEditor();
                if (editor == null)
                {
                    return;
                }

                AnalyzeCode(GetEditorText(editor));
            }
            catch (Exception ex)
            {
                OutputTextBox.Text = currentLanguage == "ru-RU"
                    ? $"Ошибка при анализе: {ex.Message}"
                    : $"Analysis error: {ex.Message}";
            }
        }
        

        private void AnalyzeCode(string text)
        {
            try
            {
                PrepareAnalysisOutput();

                if (string.IsNullOrEmpty(text))
                {
                    ShowNoTextMessage();
                    return;
                }

                var lexicalResult = lexicalAnalyzer.Analyze(text);

                // Запускаем синтаксический анализ ПЕРЕД отображением
                RunSyntaxAnalysis(lexicalResult);
                RunSemanticAnalysis(lexicalResult);

                DisplayAnalysisResult(text, lexicalResult, GetBuiltInAnalyzerLabel(), null);
            }
            catch (Exception ex)
            {
                OutputTextBox.Text = currentLanguage == "ru-RU"
                    ? $"Ошибка при анализе: {ex.Message}"
                    : $"Analysis error: {ex.Message}";
            }
        }

        private void PrepareAnalysisOutput()
        {
            Results.Clear();
            Errors.Clear();
            SyntaxErrors.Clear();
            OutputTextBox.Clear();
            SyntaxErrorCountText.Text = "0";
            lastSemanticResult = null;
            
            // Обновляем ListView
            if (SyntaxErrorsListView != null)
            {
                SyntaxErrorsListView.Items.Refresh();
            }
        }

        private void ShowNoTextMessage()
        {
            OutputTextBox.Text = currentLanguage == "ru-RU" ? "Нет текста для анализа." : "No text to analyze.";
            StatusText.Text = currentLanguage == "ru-RU" ? "Готов" : "Ready";
        }

        private void DisplayAnalysisResult(string text, LexicalAnalysisResult analysisResult, string analyzerLabel, string extraOutput)
        {
            foreach (var entry in analysisResult.Entries)
            {
                Results.Add(new ResultItem
                {
                    Code = entry.Code,
                    Line = entry.Line,
                    StartColumn = entry.StartColumn,
                    EndColumn = entry.EndColumn,
                    Type = GetLocalizedLexemeType(entry.Kind),
                    Lexeme = GetDisplayLexeme(entry.Value),
                    Location = FormatLocation(entry.Line, entry.StartColumn, entry.EndColumn),
                    Message = entry.IsError ? GetLocalizedErrorMessage(entry.ErrorMessage) : string.Empty,
                    IsError = entry.IsError
                });

                if (entry.IsError)
                {
                    Errors.Add(new ErrorItem
                    {
                        Line = entry.Line,
                        StartColumn = entry.StartColumn,
                        EndColumn = entry.EndColumn,
                        Lexeme = GetDisplayLexeme(entry.Value),
                        Message = GetLocalizedErrorMessage(entry.ErrorMessage)
                    });
                }
            }

            ApplySyntaxHighlight(analysisResult);

            int lineCount = GetLineCount(text);
            if (currentLanguage == "ru-RU")
            {
                OutputTextBox.Text =
                    $"Анализ завершен.{Environment.NewLine}" +
                    $"Режим: {analyzerLabel}{Environment.NewLine}" +
                    $"Всего строк: {lineCount}{Environment.NewLine}" +
                    $"Лексем: {analysisResult.Entries.Count}{Environment.NewLine}" +
                    $"Ошибок: {Errors.Count}";
            }
            else
            {
                OutputTextBox.Text =
                    $"Analysis complete.{Environment.NewLine}" +
                    $"Mode: {analyzerLabel}{Environment.NewLine}" +
                    $"Total lines: {lineCount}{Environment.NewLine}" +
                    $"Tokens: {analysisResult.Entries.Count}{Environment.NewLine}" +
                    $"Errors: {Errors.Count}";
            }

            if (!string.IsNullOrWhiteSpace(extraOutput))
            {
                OutputTextBox.Text += Environment.NewLine + extraOutput;
            }

            StatusText.Text = currentLanguage == "ru-RU"
                ? $"Анализ завершен. Найдено ошибок: {Errors.Count}"
                : $"Analysis complete. Errors found: {Errors.Count}";

            // Добавляем информацию о синтаксическом анализе
            int syntaxErrorCount = SyntaxErrors.Count;
            if (currentLanguage == "ru-RU")
            {
                OutputTextBox.Text +=
                    $"{Environment.NewLine}{Environment.NewLine}" +
                    $"=== Синтаксический анализ ==={Environment.NewLine}" +
                    $"Всего синтаксических ошибок: {syntaxErrorCount}{Environment.NewLine}" +
                    (syntaxErrorCount == 0
                        ? "Синтаксический анализ завершен успешно. Ошибок нет."
                        : "Обнаружены синтаксические ошибки. См. вкладку 'Ошибки синтаксические'.");
            }
            else
            {
                OutputTextBox.Text +=
                    $"{Environment.NewLine}{Environment.NewLine}" +
                    $"=== Syntax Analysis ==={Environment.NewLine}" +
                    $"Total syntax errors: {syntaxErrorCount}{Environment.NewLine}" +
                    (syntaxErrorCount == 0
                        ? "Syntax analysis completed successfully. No errors."
                        : "Syntax errors detected. See 'Syntax Errors' tab.");
            }

            AppendSemanticAnalysisOutput();

            OutputTabControl.SelectedItem = ResultsTab;
        }

        private void RunSyntaxAnalysis(LexicalAnalysisResult lexicalResult)
        {
            try
            {
                var syntaxResult = syntaxAnalyzer.Analyze(lexicalResult);

                foreach (var error in syntaxResult.Errors)
                {
                    SyntaxErrors.Add(new SyntaxErrorItem
                    {
                        Fragment = error.Fragment,
                        Line = error.Line,
                        Column = error.Column,
                        Description = error.Description
                    });
                }

                // Обновляем счетчик ошибок
                SyntaxErrorCountText.Text = syntaxResult.Errors.Count.ToString();

                // Принудительно обновляем вид ListView
                SyntaxErrorsListView.Items.Refresh();

                // Переключаемся на вкладку с синтаксическими ошибками если есть ошибки
                if (syntaxResult.Errors.Count > 0)
                {
                    SyntaxErrorsTab.IsSelected = true;
                }
            }
            catch (Exception ex)
            {
                // Обработка ошибок будет в DisplayAnalysisResult
            }
        }

        private void RunSemanticAnalysis(LexicalAnalysisResult lexicalResult)
        {
            try
            {
                lastSemanticResult = semanticAnalyzer.Analyze(lexicalResult);
            }
            catch
            {
                lastSemanticResult = new SemanticAnalyzer.SemanticAnalysisResult
                {
                    AstRoot = new ProgramNode(1, 1),
                    Errors = new List<SemanticError>
                    {
                        new SemanticError(string.Empty, 1, 1, currentLanguage == "ru-RU"
                            ? "Ошибка семантического анализа."
                            : "Semantic analysis error.")
                    }
                };
            }
        }

        private void AppendSemanticAnalysisOutput()
        {
            var semanticResult = lastSemanticResult ?? new SemanticAnalyzer.SemanticAnalysisResult
            {
                AstRoot = new ProgramNode(1, 1)
            };

            string astText = AstTextPrinter.Print(semanticResult.AstRoot);
            int semanticErrorCount = semanticResult.Errors.Count;

            if (currentLanguage == "ru-RU")
            {
                OutputTextBox.Text +=
                    $"{Environment.NewLine}{Environment.NewLine}" +
                    "=== Семантический анализ ===" + Environment.NewLine +
                    "AST:" + Environment.NewLine +
                    astText + Environment.NewLine;

                if (semanticErrorCount == 0)
                {
                    OutputTextBox.Text += "Семантических ошибок не обнаружено." + Environment.NewLine;
                }
                else
                {
                    OutputTextBox.Text += "Сообщения о семантических ошибках:" + Environment.NewLine;
                    foreach (var error in semanticResult.Errors)
                    {
                        OutputTextBox.Text +=
                            string.Format(
                                "{0} (строка {1}, символ {2})",
                                error.Description,
                                error.Line,
                                error.Column) +
                            Environment.NewLine;
                    }
                }

                OutputTextBox.Text += $"Количество семантических ошибок: {semanticErrorCount}";
            }
            else
            {
                OutputTextBox.Text +=
                    $"{Environment.NewLine}{Environment.NewLine}" +
                    "=== Semantic Analysis ===" + Environment.NewLine +
                    "AST:" + Environment.NewLine +
                    astText + Environment.NewLine;

                if (semanticErrorCount == 0)
                {
                    OutputTextBox.Text += "No semantic errors found." + Environment.NewLine;
                }
                else
                {
                    OutputTextBox.Text += "Semantic error messages:" + Environment.NewLine;
                    foreach (var error in semanticResult.Errors)
                    {
                        OutputTextBox.Text +=
                            string.Format(
                                "{0} (line {1}, column {2})",
                                error.Description,
                                error.Line,
                                error.Column) +
                            Environment.NewLine;
                    }
                }

                OutputTextBox.Text += $"Semantic error count: {semanticErrorCount}";
            }

            AppendConstDeclarationIrOutput(semanticResult);
        }

        private void AppendConstDeclarationIrOutput(SemanticAnalyzer.SemanticAnalysisResult semanticResult)
        {
            var reports = ConstDeclarationIrPipeline.BuildReports(semanticResult.AstRoot);
            var demos = ConstDeclarationIrPipeline.BuildOptimizationDemos();

            if (currentLanguage == "ru-RU")
            {
                OutputTextBox.Text +=
                    $"{Environment.NewLine}{Environment.NewLine}" +
                    "=== IR и локальные оптимизации (доп. задание) ===" + Environment.NewLine;

                if (reports.Count == 0)
                {
                    OutputTextBox.Text +=
                        "В корректном AST не найдено объявлений вида const double." + Environment.NewLine;
                }
                else
                {
                    foreach (var report in reports)
                    {
                        OutputTextBox.Text +=
                            $"Конструкция: const double {report.DeclarationName} = ...;" + Environment.NewLine;
                        AppendInstructionBlock("Входной IR (TAC):", report.InitialIr);
                        AppendInstructionBlock("После оптимизации 1 (свертка констант):", report.AfterConstantFolding);
                        AppendInstructionBlock("После оптимизации 2 (алгебраическое упрощение):", report.AfterAlgebraicSimplification);
                    }
                }

                OutputTextBox.Text += Environment.NewLine + "Демонстрационные примеры оптимизаций:" + Environment.NewLine;
                foreach (var demo in demos)
                {
                    OutputTextBox.Text += demo.Title + Environment.NewLine;
                    AppendInstructionBlock("Входной IR:", demo.Input);
                    AppendInstructionBlock("Выходной IR:", demo.Output);
                }
            }
            else
            {
                OutputTextBox.Text +=
                    $"{Environment.NewLine}{Environment.NewLine}" +
                    "=== IR and local optimizations (extra task) ===" + Environment.NewLine;

                if (reports.Count == 0)
                {
                    OutputTextBox.Text +=
                        "No valid const double declarations were found in AST." + Environment.NewLine;
                }
                else
                {
                    foreach (var report in reports)
                    {
                        OutputTextBox.Text +=
                            $"Construct: const double {report.DeclarationName} = ...;" + Environment.NewLine;
                        AppendInstructionBlock("Input IR (TAC):", report.InitialIr);
                        AppendInstructionBlock("After optimization 1 (constant folding):", report.AfterConstantFolding);
                        AppendInstructionBlock("After optimization 2 (algebraic simplification):", report.AfterAlgebraicSimplification);
                    }
                }

                OutputTextBox.Text += Environment.NewLine + "Optimization demos:" + Environment.NewLine;
                foreach (var demo in demos)
                {
                    OutputTextBox.Text += demo.Title + Environment.NewLine;
                    AppendInstructionBlock("Input IR:", demo.Input);
                    AppendInstructionBlock("Output IR:", demo.Output);
                }
            }
        }

        private void AppendInstructionBlock(string title, IReadOnlyList<TacInstruction> instructions)
        {
            OutputTextBox.Text += title + Environment.NewLine;
            List<string> lines = ConstDeclarationIrPipeline.FormatInstructions(instructions);
            foreach (string line in lines)
            {
                OutputTextBox.Text += $"  {line}" + Environment.NewLine;
            }
        }

        private void ApplySyntaxHighlight(LexicalAnalysisResult analysisResult)
        {
            try
            {
                var editor = GetCurrentEditor();
                if (editor == null)
                {
                    return;
                }

                var entireRange = new TextRange(editor.Document.ContentStart, editor.Document.ContentEnd);
                entireRange.ApplyPropertyValue(TextElement.ForegroundProperty, isDarkTheme ? Brushes.LightGray : Brushes.Black);
                entireRange.ApplyPropertyValue(TextElement.BackgroundProperty, Brushes.Transparent);
                entireRange.ApplyPropertyValue(TextElement.FontWeightProperty, FontWeights.Normal);

                foreach (var entry in analysisResult.Entries)
                {
                    if (entry.Kind == LexemeKind.Whitespace)
                    {
                        continue;
                    }

                    var tokenRange = CreateTextRange(editor, entry.Line, entry.StartColumn, entry.EndColumn);
                    if (tokenRange == null)
                    {
                        continue;
                    }

                    switch (entry.Kind)
                    {
                        case LexemeKind.ConstKeyword:
                        case LexemeKind.DoubleKeyword:
                            tokenRange.ApplyPropertyValue(TextElement.ForegroundProperty, isDarkTheme ? Brushes.Cyan : Brushes.Blue);
                            tokenRange.ApplyPropertyValue(TextElement.FontWeightProperty, FontWeights.Bold);
                            break;
                        case LexemeKind.Identifier:
                            tokenRange.ApplyPropertyValue(TextElement.ForegroundProperty, isDarkTheme ? Brushes.White : Brushes.Black);
                            break;
                        case LexemeKind.FloatingPointNumber:
                            tokenRange.ApplyPropertyValue(TextElement.ForegroundProperty, isDarkTheme ? Brushes.LightGreen : Brushes.Green);
                            break;
                        case LexemeKind.IntegerNumber:
                            tokenRange.ApplyPropertyValue(TextElement.ForegroundProperty, isDarkTheme ? Brushes.LightGreen : Brushes.Green);
                            break;
                        case LexemeKind.StringLiteral:
                            tokenRange.ApplyPropertyValue(TextElement.ForegroundProperty, isDarkTheme ? Brushes.Plum : Brushes.Purple);
                            break;
                        case LexemeKind.AssignmentOperator:
                        case LexemeKind.PlusOperator:
                        case LexemeKind.MinusOperator:
                        case LexemeKind.MultiplyOperator:
                        case LexemeKind.DivideOperator:
                        case LexemeKind.LeftParenthesis:
                        case LexemeKind.RightParenthesis:
                        case LexemeKind.Semicolon:
                            tokenRange.ApplyPropertyValue(TextElement.ForegroundProperty, isDarkTheme ? Brushes.Orange : Brushes.DarkOrange);
                            break;
                        case LexemeKind.Error:
                            tokenRange.ApplyPropertyValue(TextElement.ForegroundProperty, Brushes.Red);
                            tokenRange.ApplyPropertyValue(TextElement.BackgroundProperty, new SolidColorBrush(Color.FromRgb(255, 235, 235)));
                            break;
                    }
                }
            }
            catch { }
        }

        private string GetLocalizedLexemeType(LexemeKind kind)
        {
            if (currentLanguage == "ru-RU")
            {
                switch (kind)
                {
                    case LexemeKind.ConstKeyword:
                        return "ключевое слово const";
                    case LexemeKind.DoubleKeyword:
                        return "ключевое слово double";
                    case LexemeKind.Identifier:
                        return "идентификатор";
                    case LexemeKind.AssignmentOperator:
                        return "оператор присваивания";
                    case LexemeKind.PlusOperator:
                        return "оператор +";
                    case LexemeKind.MinusOperator:
                        return "оператор -";
                    case LexemeKind.MultiplyOperator:
                        return "оператор *";
                    case LexemeKind.DivideOperator:
                        return "оператор /";
                    case LexemeKind.LeftParenthesis:
                        return "левая скобка";
                    case LexemeKind.RightParenthesis:
                        return "правая скобка";
                    case LexemeKind.Whitespace:
                        return "пробел";
                    case LexemeKind.FloatingPointNumber:
                        return "число с плавающей точкой";
                    case LexemeKind.IntegerNumber:
                        return "целое число";
                    case LexemeKind.StringLiteral:
                        return "строковый литерал";
                    case LexemeKind.Semicolon:
                        return "точка с запятой";
                    case LexemeKind.Error:
                        return "ошибка";
                    default:
                        return "неизвестно";
                }
            }

            switch (kind)
            {
                case LexemeKind.ConstKeyword:
                    return "const keyword";
                case LexemeKind.DoubleKeyword:
                    return "double keyword";
                case LexemeKind.Identifier:
                    return "identifier";
                case LexemeKind.AssignmentOperator:
                    return "assignment operator";
                case LexemeKind.PlusOperator:
                    return "plus operator";
                case LexemeKind.MinusOperator:
                    return "minus operator";
                case LexemeKind.MultiplyOperator:
                    return "multiply operator";
                case LexemeKind.DivideOperator:
                    return "divide operator";
                case LexemeKind.LeftParenthesis:
                    return "left parenthesis";
                case LexemeKind.RightParenthesis:
                    return "right parenthesis";
                case LexemeKind.Whitespace:
                    return "space";
                case LexemeKind.FloatingPointNumber:
                    return "floating-point number";
                case LexemeKind.IntegerNumber:
                    return "integer";
                case LexemeKind.StringLiteral:
                    return "string literal";
                case LexemeKind.Semicolon:
                    return "semicolon";
                case LexemeKind.Error:
                    return "error";
                default:
                    return "unknown";
            }
        }

        private string GetLocalizedErrorMessage(string message)
        {
            if (string.IsNullOrEmpty(message))
            {
                return message;
            }

            if (currentLanguage == "ru-RU")
            {
                switch (message)
                {
                    case "missing_fraction_digits":
                        return "После десятичной точки ожидается хотя бы одна цифра.";
                    case "integer_without_fraction":
                        return "Допустимо только число с плавающей точкой.";
                    case "invalid_symbol":
                        return "Недопустимый символ.";
                    case "unterminated_string":
                        return "Незавершенный строковый литерал.";
                    default:
                        return message;
                }
            }

            switch (message)
            {
                case "missing_fraction_digits":
                    return "At least one digit is expected after the decimal point.";
                case "integer_without_fraction":
                    return "Only a floating-point number is allowed.";
                case "invalid_symbol":
                    return "Invalid character.";
                case "unterminated_string":
                    return "Unterminated string literal.";
                default:
                    return message;
            }
        }

        private string GetBuiltInAnalyzerLabel()
        {
            return currentLanguage == "ru-RU" ? "встроенный лексер" : "built-in lexer";
        }

        private string GetExternalAnalyzerLabel(string lexerPath)
        {
            string fileName = Path.GetFileName(lexerPath);
            return currentLanguage == "ru-RU"
                ? $"внешний лексер {fileName}"
                : $"external lexer {fileName}";
        }

        private string FindExternalLexerPath()
        {
            string baseDirectory = AppDomain.CurrentDomain.BaseDirectory;
            string[] candidates =
            {
                Path.Combine(baseDirectory, "lexer.exe"),
                Path.GetFullPath(Path.Combine(baseDirectory, @"..\..\lexer.exe")),
                Path.Combine(Environment.CurrentDirectory, "lexer.exe")
            };

            return candidates.FirstOrDefault(File.Exists);
        }
        

        private string BuildComparisonMessage(LexicalAnalysisResult internalResult, LexicalAnalysisResult externalResult)
        {
            if (internalResult.Entries.Count != externalResult.Entries.Count)
            {
                return currentLanguage == "ru-RU"
                    ? $"Сравнение со встроенным лексером: не совпадает, количество лексем {internalResult.Entries.Count} и {externalResult.Entries.Count}."
                    : $"Comparison with the built-in lexer: mismatch, token counts are {internalResult.Entries.Count} and {externalResult.Entries.Count}.";
            }

            for (int index = 0; index < internalResult.Entries.Count; index++)
            {
                LexemeEntry internalEntry = internalResult.Entries[index];
                LexemeEntry externalEntry = externalResult.Entries[index];

                if (!AreEntriesEqual(internalEntry, externalEntry))
                {
                    return currentLanguage == "ru-RU"
                        ? $"Сравнение со встроенным лексером: не совпадает на лексеме {index + 1}. Встроенный: {FormatComparisonEntry(internalEntry)}; внешний: {FormatComparisonEntry(externalEntry)}."
                        : $"Comparison with the built-in lexer: mismatch at token {index + 1}. Built-in: {FormatComparisonEntry(internalEntry)}; external: {FormatComparisonEntry(externalEntry)}.";
                }
            }

            return currentLanguage == "ru-RU"
                ? "Сравнение со встроенным лексером: результаты полностью совпадают."
                : "Comparison with the built-in lexer: results fully match.";
        }

        private bool AreEntriesEqual(LexemeEntry left, LexemeEntry right)
        {
            return left.Code == right.Code &&
                   left.Kind == right.Kind &&
                   string.Equals(left.Value, right.Value, StringComparison.Ordinal) &&
                   left.Line == right.Line &&
                   left.StartColumn == right.StartColumn &&
                   left.EndColumn == right.EndColumn &&
                   string.Equals(left.ErrorMessage ?? string.Empty, right.ErrorMessage ?? string.Empty, StringComparison.Ordinal);
        }

        private string FormatComparisonEntry(LexemeEntry entry)
        {
            return string.Format(
                "code={0}, kind={1}, value={2}, line={3}, start={4}, end={5}",
                entry.Code,
                entry.Kind,
                GetDisplayLexeme(entry.Value),
                entry.Line,
                entry.StartColumn,
                entry.EndColumn);
        }

        private string GetDisplayLexeme(string value)
        {
            if (value == " ")
            {
                return currentLanguage == "ru-RU" ? "(пробел)" : "(space)";
            }

            if (value == "\t")
            {
                return currentLanguage == "ru-RU" ? "(табуляция)" : "(tab)";
            }

            return value;
        }

        private string FormatLocation(int line, int startColumn, int endColumn)
        {
            return currentLanguage == "ru-RU"
                ? $"строка {line}, {startColumn}-{endColumn}"
                : $"line {line}, {startColumn}-{endColumn}";
        }

        private int GetLineCount(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return 0;
            }

            int count = 1;
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] == '\n')
                {
                    count++;
                }
            }

            return count;
        }

        private string GetEditorText(RichTextBox editor)
        {
            string text = new TextRange(editor.Document.ContentStart, editor.Document.ContentEnd).Text;

            if (text.EndsWith("\r\n", StringComparison.Ordinal))
            {
                return text.Substring(0, text.Length - 2);
            }

            return text;
        }

        private void NavigateToLocation(int line, int startColumn, int endColumn)
        {
            try
            {
                var editor = GetCurrentEditor();
                if (editor == null)
                {
                    return;
                }

                var targetRange = CreateTextRange(editor, line, startColumn, endColumn);
                if (targetRange == null)
                {
                    return;
                }

                editor.Selection.Select(targetRange.Start, targetRange.End);
                editor.CaretPosition = targetRange.Start;
                editor.Focus();

                targetRange.ApplyPropertyValue(TextElement.BackgroundProperty, Brushes.Yellow);

                var timer = new DispatcherTimer
                {
                    Interval = TimeSpan.FromSeconds(1)
                };
                timer.Tick += (s, args) =>
                {
                    try
                    {
                        targetRange.ApplyPropertyValue(TextElement.BackgroundProperty, Brushes.Transparent);
                        timer.Stop();
                    }
                    catch { }
                };
                timer.Start();
            }
            catch { }
        }

        private TextRange CreateTextRange(RichTextBox editor, int line, int startColumn, int endColumn)
        {
            try
            {
                string text = GetEditorText(editor);
                int startOffset = GetTextOffset(text, line, startColumn);
                int endOffset = GetTextOffset(text, line, endColumn + 1);

                if (startOffset < 0 || endOffset < startOffset)
                {
                    return null;
                }

                TextPointer start = GetTextPointerAtOffset(editor, startOffset);
                TextPointer end = GetTextPointerAtOffset(editor, endOffset);
                if (start == null || end == null)
                {
                    return null;
                }

                return new TextRange(start, end);
            }
            catch
            {
                return null;
            }
        }

        private int GetTextOffset(string text, int targetLine, int targetColumn)
        {
            int line = 1;
            int column = 1;

            if (targetLine == 1 && targetColumn == 1)
            {
                return 0;
            }

            for (int index = 0; index < text.Length; index++)
            {
                if (line == targetLine && column == targetColumn)
                {
                    return index;
                }

                char current = text[index];
                if (current == '\r')
                {
                    if (index + 1 < text.Length && text[index + 1] == '\n')
                    {
                        index++;
                    }

                    line++;
                    column = 1;
                }
                else if (current == '\n')
                {
                    line++;
                    column = 1;
                }
                else
                {
                    column++;
                }
            }

            return line == targetLine && column == targetColumn ? text.Length : -1;
        }

        private TextPointer GetTextPointerAtOffset(RichTextBox editor, int offset)
        {
            TextPointer navigator = editor.Document.ContentStart;
            int currentOffset = 0;

            while (navigator != null)
            {
                if (navigator.GetPointerContext(LogicalDirection.Forward) == TextPointerContext.Text)
                {
                    string textRun = navigator.GetTextInRun(LogicalDirection.Forward);
                    if (currentOffset + textRun.Length >= offset)
                    {
                        return navigator.GetPositionAtOffset(offset - currentOffset);
                    }

                    currentOffset += textRun.Length;
                }

                TextPointer next = navigator.GetNextContextPosition(LogicalDirection.Forward);
                if (next == null)
                {
                    break;
                }

                navigator = next;
            }

            return editor.Document.ContentEnd;
        }

        // ==================== НУМЕРАЦИЯ СТРОК ====================
        private void UpdateLineNumbers()
        {
            try
            {
                if (_isUpdating) return;
                _isUpdating = true;

                var currentTab = EditorTabControl.SelectedItem as TabItem;
                if (currentTab == null)
                {
                    _isUpdating = false;
                    return;
                }

                var grid = currentTab.Content as Grid;
                var lineNumbersScroll = grid?.Children.OfType<ScrollViewer>().FirstOrDefault();
                var lineNumbers = lineNumbersScroll?.Content as ItemsControl;
                var editor = grid?.Children.OfType<RichTextBox>().FirstOrDefault();

                if (lineNumbers == null || editor == null)
                {
                    _isUpdating = false;
                    return;
                }

                string text = new TextRange(editor.Document.ContentStart, editor.Document.ContentEnd).Text;

                // Убираем дополнительный перевод строки в конце (RichTextBox добавляет его автоматически)
                if (text.EndsWith("\r\n"))
                    text = text.Substring(0, text.Length - 2);
                else if (text.EndsWith("\n"))
                    text = text.Substring(0, text.Length - 1);

                int lineCount = 1;
                foreach (char c in text)
                {
                    if (c == '\n') lineCount++;
                }

                var numbers = new List<string>();
                for (int i = 1; i <= lineCount; i++)
                {
                    numbers.Add(i.ToString());
                }

                lineNumbers.ItemsSource = numbers;
                lineNumbers.FontSize = currentFontSize;
                
                _isUpdating = false;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Ошибка обновления нумерации: {ex.Message}");
                _isUpdating = false;
            }
        }

        private void UpdateStatusBar()
        {
            try
            {
                var editor = GetCurrentEditor();
                if (editor == null) return;

                TextPointer caretPos = editor.CaretPosition;

                int line = 1;
                int column = 1;

                TextPointer pointer = editor.Document.ContentStart;
                while (pointer != null && pointer.CompareTo(caretPos) < 0)
                {
                    if (pointer.GetPointerContext(LogicalDirection.Forward) == TextPointerContext.Text)
                    {
                        string text = pointer.GetTextInRun(LogicalDirection.Forward);
                        column += text.Length;
                    }

                    if (pointer.GetPointerContext(LogicalDirection.Forward) == TextPointerContext.ElementStart &&
                        pointer.GetAdjacentElement(LogicalDirection.Forward) is Paragraph)
                    {
                        line++;
                        column = 1;
                    }

                    pointer = pointer.GetNextContextPosition(LogicalDirection.Forward);
                }

                LineColumnText.Text = $"{(currentLanguage == "ru-RU" ? "Стр" : "Ln")}: {line} {(currentLanguage == "ru-RU" ? "Стлб" : "Col")}: {column}";
            }
            catch { }
        }

        private void EditorTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            try
            {
                if (isClosing || _ignoreTextChanges || _isUpdating) return;

                isModified = true;
                UpdateTitle();
                UpdateLineNumbers();
                
                // Убедимся, что все параграфы имеют правильные настройки
                RichTextBox editor = sender as RichTextBox;
                if (editor != null && editor.Document != null)
                {
                    foreach (Block block in editor.Document.Blocks)
                    {
                        if (block is Paragraph para)
                        {
                            para.Margin = new Thickness(0);
                            para.Padding = new Thickness(0);
                            // Не устанавливаем LineHeight, дадим RichTextBox использовать натуральный размер
                        }
                    }
                }
            }
            catch { }
        }

        private void EditorTextBox_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            try
            {
                if (e.Key == Key.LeftCtrl || e.Key == Key.RightCtrl ||
                    e.Key == Key.LeftShift || e.Key == Key.RightShift ||
                    e.Key == Key.LeftAlt || e.Key == Key.RightAlt ||
                    e.Key == Key.CapsLock || e.Key == Key.NumLock ||
                    e.Key == Key.Scroll || e.Key == Key.PrintScreen ||
                    e.Key == Key.Pause)
                {
                    return;
                }

                if (Keyboard.Modifiers == ModifierKeys.Control)
                {
                    switch (e.Key)
                    {
                        case Key.N:
                            e.Handled = true;
                            NewFile();
                            break;
                        case Key.O:
                            e.Handled = true;
                            OpenFile();
                            break;
                        case Key.S:
                            e.Handled = true;
                            SaveFile();
                            break;
                        case Key.Z:
                            e.Handled = true;
                            Undo_Click(sender, e);
                            break;
                        case Key.Y:
                            e.Handled = true;
                            Redo_Click(sender, e);
                            break;
                        case Key.X:
                            e.Handled = true;
                            Cut_Click(sender, e);
                            break;
                        case Key.C:
                            e.Handled = true;
                            Copy_Click(sender, e);
                            break;
                        case Key.V:
                            e.Handled = true;
                            Paste_Click(sender, e);
                            break;
                        case Key.A:
                            e.Handled = true;
                            SelectAll_Click(sender, e);
                            break;
                        case Key.OemPlus:
                            e.Handled = true;
                            IncreaseFontSize_Click(sender, e);
                            break;
                        case Key.OemMinus:
                            e.Handled = true;
                            DecreaseFontSize_Click(sender, e);
                            break;
                        case Key.D0:
                            e.Handled = true;
                            ResetFontSize_Click(sender, e);
                            break;
                    }
                }
                else if (e.Key == Key.F1)
                {
                    e.Handled = true;
                    Help_Click(sender, e);
                }
                else if (e.Key == Key.F5)
                {
                    e.Handled = true;
                    StartAnalysis_Click(sender, e);
                }
                else if (e.Key == Key.Delete)
                {
                    Delete_Click(sender, e);
                }
            }
            catch { }
        }

        private void Window_Drop(object sender, DragEventArgs e)
        {
            try
            {
                if (e.Data.GetDataPresent(DataFormats.FileDrop))
                {
                    string[] files = (string[])e.Data.GetData(DataFormats.FileDrop);
                    if (files.Length > 0 && File.Exists(files[0]))
                    {
                        OpenFile(files[0]);
                    }
                }
            }
            catch { }
        }

        private void ResultsListView_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            try
            {
                if (ResultsListView.SelectedItem is ResultItem selected)
                {
                    NavigateToLocation(selected.Line, selected.StartColumn, selected.EndColumn);
                }
            }
            catch { }
        }

        private void ErrorsListView_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            try
            {
                if (ErrorsListView.SelectedItem is ErrorItem selected)
                {
                    NavigateToLocation(selected.Line, selected.StartColumn, selected.EndColumn);
                }
            }
            catch { }
        }

        private void SyntaxErrorsListView_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            try
            {
                if (SyntaxErrorsListView.SelectedItem is SyntaxErrorItem selected)
                {
                    NavigateToLocation(selected.Line, selected.Column, selected.Column + selected.Fragment.Length - 1);
                }
            }
            catch { }
        }

        private RichTextBox GetCurrentEditor()
        {
            try
            {
                var currentTab = EditorTabControl.SelectedItem as TabItem;
                if (currentTab == null) return null;

                var grid = currentTab.Content as Grid;
                return grid?.Children.OfType<RichTextBox>().FirstOrDefault();
            }
            catch
            {
                return null;
            }
        }
    }

    public static class RichTextBoxExtensions
    {
        public static void AppendText(this RichTextBox box, string text)
        {
            try
            {
                var range = new TextRange(box.Document.ContentEnd, box.Document.ContentEnd);
                range.Text = text;
            }
            catch { }
        }
    }
}
