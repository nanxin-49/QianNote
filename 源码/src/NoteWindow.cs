using System;
using System.IO;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using System.Windows.Markup;
using ICSharpCode.AvalonEdit;
using System.Diagnostics;

namespace QianNote
{
    internal partial class NoteWindow : Window
    {
        readonly Notebook notes;
        readonly Grid root;
        readonly TextEditor edit, reader;
        readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
        bool dirty, compact = true;
        int page; // 0 draft, 1 history list, 2 archived note
        string opened;
        internal T Get<T>(string name) where T : class { return (T)root.FindName(name); }
        void Visible(string name, bool show) { Get<UIElement>(name).Visibility = show ? Visibility.Visible : Visibility.Collapsed; }
        Button Btn(string name) { return Get<Button>(name); }
        TextBlock Label(string name) { return Get<TextBlock>(name); }

        internal NoteWindow(Notebook book)
        {
            notes = book;
            Title = "随手记";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ShowActivated = false;
            using (var xaml = Program.Resource("Note.xaml")) root = (Grid)XamlReader.Load(xaml);
            Content = root;
            edit = MakeEditor(false);
            reader = MakeEditor(true);
            edit.Text = notes.Load();
            edit.CaretOffset = edit.Text.Length;
            edit.TextChanged += delegate {
                dirty = true;
                timer.Stop();
                timer.Start();
                if (page == 0) DraftStatus();
            };
            timer.Tick += delegate { Save(); };
            Deactivated += delegate { Save(); };
            Closing += delegate(object s, System.ComponentModel.CancelEventArgs e) {
                if (!Save()) { e.Cancel = true; Expand(); }
                Remember();
            };
            Btn("Fold").Click += delegate { Collapse(); };
            Btn("History").Click += delegate { History(); };
            Btn("Action").Click += delegate {
                if (page == 0) Archive();
                else if (page == 1) OpenFolder();
                else TryAction(delegate { Clipboard.SetText(reader.Text); Status("已复制 Markdown 原文"); });
            };
            Btn("Back").Click += delegate { Go(page - 1); };
            Get<TextBox>("Find").TextChanged += delegate { Filter(); };
            var menu = new ContextMenu { FontFamily = new FontFamily("Microsoft YaHei UI"), FontSize = 14 };
            Item(menu, "打开存档文件夹", OpenFolder);
            Item(menu, "Markdown 用法", Help);
            menu.Items.Add(new Separator());
            Item(menu, "退出随手记", Close);
            Get<Border>("Float").ContextMenu = menu;
            Btn("Menu").Click += delegate { menu.PlacementTarget = Btn("Menu"); menu.Placement = PlacementMode.Bottom; menu.IsOpen = true; };
            PreviewKeyDown += delegate(object sender, KeyEventArgs e) {
                if (e.Key == Key.Escape && !menu.IsOpen) {
                    if (AlphaOpen) CloseAlpha();
                    else if (page != 0) Go(page - 1); else Collapse();
                    e.Handled = true;
                }
                if (e.Key == Key.A && Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift) && page == 0) {
                    Archive(); e.Handled = true;
                }
            };
            InitPosition();
            InitAppearance();
            Go(0);
        }

        TextEditor MakeEditor(bool readOnly)
        {
            var editor = new TextEditor {
                WordWrap = true, FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI Symbol"),
                FontSize = 16,
                Background = Brushes.Transparent, BorderThickness = new Thickness(0),
                Padding = new Thickness(2,0,3,0), IsReadOnly = readOnly,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            };
            editor.TextArea.SelectionBorder = null;
            editor.TextArea.SelectionCornerRadius = 2;
            editor.Options.EnableTextDragDrop = false;
            editor.Options.EnableImeSupport = true;
            editor.Options.EnableRectangularSelection = false;
            editor.Options.EnableVirtualSpace = false;
            editor.Options.AllowScrollBelowDocument = false;
            new Markdown(editor);
            Get<Grid>("EditorHost").Children.Add(editor);
            return editor;
        }

        static void Item(ContextMenu menu, string label, Action action)
        {
            var item = new MenuItem { Header = label };
            item.Click += delegate { action(); };
            menu.Items.Add(item);
        }
        void Help()
        {
            MessageBox.Show(this, "# 标题\n**加粗**　~~删除线~~　" + (char)96 + "代码" + (char)96 +
                "\n- 无序列表\n- [ ] 待办　　- [x] 已完成\n\n光标所在段落显示原文，离开后自动排版。\n拖动顶栏可移动，拖动右下角可调整大小。\n\nEsc　返回或收起\nCtrl + Shift + A　归档当前草稿\n\n存档保留 Markdown 原文，可用「历史记录」查看。", "随手记 · 用法");
        }

        void OpenFolder()
        {
            TryAction(delegate {
                Directory.CreateDirectory(notes.ArchiveDir);
                Process.Start(new ProcessStartInfo(notes.ArchiveDir) { UseShellExecute = true });
            });
        }
        void TryAction(Action action)
        {
            try { action(); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "随手记"); }
        }
        void Status(string text, string error = null)
        {
            var status = Label("Status");
            status.Text = text;
            status.ToolTip = error ?? text;
            statusError = error != null;
            status.Foreground = Tone(statusError ? "Error" : "Muted");
        }
        void DraftStatus()
        {
            int n = edit.Document.TextLength;
            Visible("Hint", n == 0);
            Btn("Action").IsEnabled = n > 0 && !String.IsNullOrWhiteSpace(edit.Text);
            Status(dirty ? "保存中…" : n == 0 ? "自动保存到本地" : "已保存   ·   " + n + " 字符");
        }
        internal bool Save()
        {
            timer.Stop();
            if (!dirty) return true;
            try
            {
                Notebook.Write(notes.Draft, edit.Text);
                dirty = false;
                if (page == 0) DraftStatus();
                return true;
            }
            catch (Exception ex) { Status("未保存 · 请检查存储空间或权限", ex.Message); return false; }
        }
        internal void Archive()
        {
            if (page != 0 || String.IsNullOrWhiteSpace(edit.Text)) return;
            try { notes.Archive(edit.Text); }
            catch (Exception e) {
                MessageBox.Show(this, "原文已保留在便签中。\n" + e.Message, "归档失败");
                return;
            }
            edit.Text = "";
            edit.Document.UndoStack.ClearAll();
            timer.Stop();
            dirty = false;
            DraftStatus();
            Status("已归档到历史记录");
            edit.TextArea.Focus();
        }
        void Go(int target)
        {
            if (AlphaOpen) CloseAlpha();
            page = target;
            Visible("Logo", page == 0);
            Visible("History", page == 0);
            Visible("Back", page != 0);
            Visible("ArchiveIcon", page == 0);
            Visible("Library", page == 1);
            Visible("EditorHost", page != 1);
            Visible("Hint", false);
            edit.Visibility = page == 0 ? Visibility.Visible : Visibility.Collapsed;
            reader.Visibility = page == 2 ? Visibility.Visible : Visibility.Collapsed;
            Label("Heading").Text = new[] { "随手记", "历史记录", "归档便签" }[page];
            Label("English").Text = new[] { "FIELD NOTES", "ARCHIVES", "ARCHIVE FILE" }[page];
            Label("ActionLabel").Text = new[] { "归档", "打开文件夹", "复制原文" }[page];
            Btn("Action").ToolTip = page == 0 ? "归档并开始新便签 (Ctrl+Shift+A)" : null;
            Btn("Action").IsEnabled = true;
            if (page == 0) DraftStatus();
            if (page == 1) Filter();
            if (page == 2) Status(File.GetLastWriteTime(opened).ToString("yyyy-MM-dd  HH:mm:ss"));
            if (!compact) FocusPage();
        }
        void FocusPage()
        {
            UpdateLayout();
            if (page == 0) { edit.TextArea.Focus(); edit.TextArea.Caret.BringCaretToView(); }
            else if (page == 1) Get<TextBox>("Find").Focus();
            else { reader.TextArea.Focus(); reader.ScrollToHome(); }
        }

        sealed class Entry
        {
            internal string FileName, Body, Title, Time;
        }
        readonly List<Entry> index = new List<Entry>();
        int skipped;
        internal void History()
        {
            if (!Save()) return;
            index.Clear();
            skipped = 0;
            try {
                foreach (var file in notes.History())
                {
                    try {
                        string text = Notebook.Read(file);
                        string first = text.TrimStart(' ', '\r', '\n', '\t', '#').Split(new[]{'\r','\n'}, 2)[0];
                        index.Add(new Entry { FileName = file, Body = text, Title = first.Length == 0 ? "无标题" : first,
                            Time = File.GetLastWriteTime(file).ToString("yyyy-MM-dd   HH:mm:ss") });
                    } catch (Exception) { skipped++; }
                }
            }
            catch (Exception e) { Status("无法读取历史记录", e.Message); return; }
            Get<TextBox>("Find").Clear();
            Go(1);
        }
        void Filter()
        {
            var list = Get<StackPanel>("Items");
            list.Children.Clear();
            string query = Get<TextBox>("Find").Text.Trim();
            Visible("FindHint", Get<TextBox>("Find").Text.Length == 0);
            foreach (var item in index)
            {
                if (query != "" && item.Body.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0) continue;
                var lines = new StackPanel();
                lines.Children.Add(new TextBlock { Text = item.Title, FontSize = 15, FontWeight = FontWeights.SemiBold,
                    TextTrimming = TextTrimming.CharacterEllipsis });
                var stamp = new TextBlock { Text = item.Time, FontSize = 12, FontFamily = new FontFamily("Consolas"), Margin = new Thickness(0,5,0,0) };
                stamp.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
                lines.Children.Add(stamp);
                var row = new Button { Content = lines, HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    Margin = new Thickness(0,1,5,3), Padding = new Thickness(12,10,10,10) };
                row.SetResourceReference(Button.BackgroundProperty, "Wash");
                row.Click += delegate { opened = item.FileName; reader.Text = item.Body; Go(2); };
                list.Children.Add(row);
            }
            int count = list.Children.Count;
            Visible("Empty", count == 0);
            Label("Empty").Text = query.Length > 0 ? "没有匹配的便签" : "还没有归档的便签";
            Status(count + " 条记录" + (skipped == 0 ? "" : " · " + skipped + " 条无法读取"));
        }
    }
}
