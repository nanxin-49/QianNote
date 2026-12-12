using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.IO;
using ICSharpCode.AvalonEdit;
using System.Runtime.CompilerServices;
using System.Windows.Interop;
using System.Runtime.InteropServices;

namespace QianNote
{
    internal static class Tests
    {
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h,int index);
        [STAThread]
        static int Main()
        {
            Program.Init();
            try { Run(); return 0; }
            catch (Exception e) { Console.Error.WriteLine(e); return 1; }
        }
        static void Assert(bool pass, string what)
        {
            if (!pass) throw new Exception(what);
            Console.WriteLine("PASS " + what);
        }
        static void Pump(int ms = 85)
        {
            var f = new DispatcherFrame();
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
            timer.Tick += delegate { timer.Stop(); f.Continue = false; };
            timer.Start();
            Dispatcher.PushFrame(f);
        }
        static void Snap(NoteWindow w, string name)
        {
            w.UpdateLayout();
            Pump();
            var bitmap = new RenderTargetBitmap((int)w.ActualWidth*2, (int)w.ActualHeight*2, 192, 192, PixelFormats.Pbgra32);
            bitmap.Render((Grid)w.Content);
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(bitmap));
            using (var file = File.Create("bin/" + name + ".png")) png.Save(file);
        }
        static void Click(NoteWindow w, string control)
        {
            w.Get<Button>(control).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Pump();
        }
        static byte Alpha(NoteWindow w, string name)
        {
            return ((SolidColorBrush)w.Get<Border>(name).Background).Color.A;
        }
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Run()
        {
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            string temp = Path.Combine(Path.GetTempPath(), "NoteTest_" + Guid.NewGuid().ToString("N"));
            var notes = new Notebook(temp);
            string sample = "# 阅读灵感\r\n\r\n对比两种方案，先看 **实际效果**。\r\n\r\n- [x] 整理笔记\r\n- [ ] 明天验证这个想法\r\n- 记得检查 \u0060draft.md\u0060\r\n\r\n~~原来的方案~~\r\n";
            Assert(notes.Archive(" ") == null && notes.Load() == "", "blank");
            File.WriteAllText(notes.ArchiveDir, "blocked");
            try { notes.Archive(sample); throw new Exception("failure expected"); } catch (IOException) {}
            Assert(notes.Load() == sample, "failed archive keeps draft");
            File.Delete(notes.ArchiveDir);
            notes.Archive("old");
            Notebook.Write(notes.Layout, "150\n185\n396\n412");
            var w = new NoteWindow(notes);
            w.Show();
            Pump();
            Snap(w,"bubble");
            Assert(w.Width == 70 && w.Topmost, "compact");
            Assert(w.Left == 150 && w.Top == 185 && Alpha(w, "Float") == 255 &&
                w.Get<FrameworkElement>("Moon").IsVisible == false, "read old four-line layout");
            w.Expand();
            Pump();
            Snap(w,"empty");
            var ed = (TextEditor)w.Get<Grid>("EditorHost").Children[0];
            var md = ed.TextArea.TextView.LineTransformers.OfType<Markdown>().First();
            ed.Text = sample;
            ed.CaretOffset = ed.Text.Length;
            Pump(500);
            Assert(notes.Load() == sample, "autosave UTF-8 markdown");
            Snap(w,"draft");
            Assert(w.Get<FrameworkElement>("Moon").IsVisible && Alpha(w,"Sheet") == 255, "light default");
            Click(w, "Mode");
            Assert(w.Get<FrameworkElement>("Sun").IsVisible && ed.Foreground.ToString() == "#FFF1F5F8", "switch to dark");
            Snap(w,"night");
            Click(w,"Alpha");
            var slider = w.Get<Slider>("Transparency");
            slider.Value = 35;
            Snap(w,"alpha");
            Assert(w.Get<Border>("AlphaPanel").IsVisible && Alpha(w,"Sheet") == 166 && Alpha(w,"Float") == 166 &&
                w.Get<TextBlock>("Percent").Text == "35%" && ed.Opacity == 1, "live transparency, opaque text");
            slider.Value = 100;
            Assert(slider.Value == 80 && Alpha(w,"Sheet") == 51, "limited transparency");
            Click(w, "ResetAlpha");
            Assert(slider.Value == 0 && Alpha(w,"Sheet") == 255, "reset");
            Click(w,"Mode");
            Assert(ed.Text == sample && !ed.CanUndo && notes.Load() == sample, "mode changes preserve text and undo stack");
            w.Width = 330;
            Snap(w,"narrow");
            w.Width = 396;
            Click(w,"Alpha");
            Console.WriteLine("active=" + w.IsActive + ", focus=" + ed.IsKeyboardFocusWithin + ", activeLine=" + md.ActiveLine + " keyboard=" + System.Windows.Input.Keyboard.FocusedElement);
            ed.CaretOffset = sample.IndexOf("实际") + 1;
            Pump();
            Snap(w,"editing");
            Assert(md.ActiveLine == 3 && ed.IsKeyboardFocusWithin, "focus on expand and show inline tokens");
            Assert(ed.Options.EnableImeSupport, "IME support enabled");
            ed.Document.Insert(ed.CaretOffset,"例");
            ed.Undo();
            Assert(ed.Text == sample, "edit and undo");
            var other = new Window { Width=120,Height=90,ShowInTaskbar=false,Title="Test" };
            other.Show();
            other.Activate();
            Pump();
            Assert(w.IsVisible && w.Width > 300 && (GetWindowLong(new WindowInteropHelper(w).Handle, -20)&8)!=0, "topmost after switching");
            Assert(ed.Text == sample && md.ActiveLine == 0, "inactive display leaves source intact");
            other.Close();
            w.Collapse();
            Assert(w.Width == 70 && notes.Load() == sample, "collapse and save");
            w.Expand(); Pump();
            Assert(ed.Text == sample, "reopen");
            ed.CaretOffset = sample.IndexOf("[x]") + 1;
            Pump();
            Assert(md.ActiveLine == 5, "show task markup on caret line");
            ed.Select(2, sample.Length-4);
            ed.SelectedText = "多行\r\n**测试**";
            ed.Undo();
            Pump();
            Assert(ed.Text == sample, "cross-paragraph replace and undo");
            ed.CaretOffset = sample.Length;
            Click(w, "Mode");
            slider.Value = 20;
            ed.Document.Insert(ed.CaretOffset,"未等待保存");
            w.Close();
            w = new NoteWindow(notes);
            w.Show(); w.Expand(); Pump();
            ed = (TextEditor)w.Get<Grid>("EditorHost").Children[0];
            Assert(ed.Text == sample + "未等待保存", "restart after immediate close");
            Assert(w.Get<FrameworkElement>("Sun").IsVisible && Alpha(w,"Sheet") == 204 &&
                w.Get<Slider>("Transparency").Value == 20, "theme and opacity restored");
            w.Get<Slider>("Transparency").Value = 0;
            ed.Document.Remove(sample.Length, ed.Document.TextLength-sample.Length);
            w.Archive();
            Assert(ed.Text == "" && !ed.CanUndo && notes.Load() == "" && notes.History().Length == 2 && Notebook.Read(notes.History()[0]) == sample, "archive then fresh draft");
            ed.Text = "next";
            w.History();
            Snap(w,"history-dark");
            Click(w,"Mode");
            Snap(w,"history");
            w.Get<TextBox>("Find").Text = "实际";
            var rows = w.Get<StackPanel>("Items");
            Assert(rows.Children.Count == 1, "filter by body");
            ((Button)rows.Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Snap(w,"reader");
            Assert(((TextEditor)w.Get<Grid>("EditorHost").Children[1]).Text == sample && ed.Text == "next", "read history without changing draft");
            w.Close();
            app.Shutdown();
            Console.WriteLine("PASS all");
        }
    }
}
