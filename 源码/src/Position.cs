using System;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Forms;

namespace QianNote
{
    internal partial class NoteWindow
    {
        const int Small = 70;
        double wide = 396, high = 412, anchorX, anchorY;
        Point? down;
        void InitPosition()
        {
            Width = Height = Small;
            var area = SystemParameters.WorkArea;
            anchorX = area.Right - Small - 10;
            anchorY = area.Top + area.Height * .32;
            try {
                string[] values = File.ReadAllLines(notes.Layout);
                if (values.Length >= 4) {
                    double[] n = Array.ConvertAll(new[]{values[0],values[1],values[2],values[3]}, v => Double.Parse(v, CultureInfo.InvariantCulture));
                    if (Array.TrueForAll(n, d => Math.Abs(d) < 100000)) {
                        anchorX = n[0]; anchorY = n[1]; wide = Math.Max(330, n[2]); high = Math.Max(265, n[3]);
                    }
                    dark = values.Length >= 5 && values[4] == "dark";
                    int percent;
                    if (values.Length >= 6 && Int32.TryParse(values[5], out percent))
                        transparency = Math.Max(0, Math.Min(80, percent));
                }
            } catch (Exception) { /* Default position on first run or damaged preferences. */ }
            Left = anchorX; Top = anchorY;
            SourceInitialized += delegate { Place(anchorX, anchorY); anchorX = Left; anchorY = Top; };
            var bubble = Get<Border>("Float");
            bubble.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) {
                down = e.GetPosition(this);
                bubble.CaptureMouse();
            };
            bubble.MouseMove += delegate(object s, System.Windows.Input.MouseEventArgs e) {
                if (!down.HasValue || e.LeftButton != MouseButtonState.Pressed) return;
                if ((e.GetPosition(this) - down.Value).Length < 5) return;
                down = null;
                bubble.ReleaseMouseCapture();
                MoveWindow();
            };
            bubble.MouseLeftButtonUp += delegate {
                bool click = down.HasValue;
                down = null;
                bubble.ReleaseMouseCapture();
                if (click) Expand();
            };
            bubble.LostMouseCapture += delegate { down = null; };
            Get<Grid>("Bar").MouseLeftButtonDown += delegate { MoveWindow(); };
            Get<Thumb>("Grip").DragDelta += delegate(object s, DragDeltaEventArgs e) {
                Width = Math.Max(330, Math.Min(Width + e.HorizontalChange, AreaAt(Left, Top).Right - Left + 8));
                Height = Math.Max(265, Math.Min(Height + e.VerticalChange, AreaAt(Left, Top).Bottom - Top + 8));
            };
            Get<Thumb>("Grip").DragCompleted += delegate { Track(); };
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged += RefreshPosition;
            Closed += delegate { Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= RefreshPosition; };
        }
        void RefreshPosition(object sender, EventArgs args)
        {
            Dispatcher.BeginInvoke(new Action(delegate {
                if (!IsVisible) return;
                Place(Left, Top);
                Track();
            }));
        }
        Rect AreaAt(double x, double y)
        {
            var source = PresentationSource.FromVisual(this);
            if (source == null) return SystemParameters.WorkArea;
            var m = source.CompositionTarget.TransformToDevice;
            var wa = Screen.FromPoint(new System.Drawing.Point((int)((x + 32)*m.M11), (int)((y + 32)*m.M22))).WorkingArea;
            return new Rect(wa.X/m.M11, wa.Y/m.M22, wa.Width/m.M11, wa.Height/m.M22);
        }
        void Place(double x, double y)
        {
            var area = AreaAt(x,y);
            Clamp(area, x, y);
        }
        void Clamp(Rect area, double x, double y)
        {
            Width = Math.Min(area.Width, Width);
            Height = Math.Min(area.Height, Height);
            Left = Math.Max(area.Left - 7, Math.Min(x, area.Right - Width + 7));
            Top = Math.Max(area.Top - 5, Math.Min(y, area.Bottom - Height + 8));
        }
        void MoveWindow()
        {
            if (Mouse.LeftButton != MouseButtonState.Pressed) return;
            DragMove();
            Place(Left, Top);
            Track();
        }
        void Track()
        {
            var area = AreaAt(Left, Top);
            if (!compact) { wide = Width; high = Height; }
            anchorX = Left + (Left + Width/2 > area.Left + area.Width/2 ? Width - Small : 0);
            anchorY = Top + (Top + Height/2 > area.Top + area.Height/2 ? Height - Small : 0);
            Remember();
        }
        void Remember()
        {
            try {
                string bounds = String.Join("\n", Array.ConvertAll(new[]{anchorX,anchorY,wide,high}, d => d.ToString(CultureInfo.InvariantCulture)));
                Notebook.Write(notes.Layout, bounds + "\n" + (dark ? "dark" : "light") + "\n" + transparency);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        internal void Expand()
        {
            if (compact)
            {
                compact = false;
                var area = AreaAt(anchorX, anchorY);
                Width = wide; Height = high;
                Clamp(area, anchorX + (anchorX + Small/2 > area.Left + area.Width/2 ? Small - wide : 0),
                    anchorY + (anchorY + Small/2 > area.Top + area.Height/2 ? Small - high : 0));
                Visible("Float", false);
                Visible("Sheet", true);
            }
            ShowActivated = true;
            Activate();
            FocusPage();
            Dispatcher.BeginInvoke(new Action(delegate {
                if (!compact && IsActive && !IsKeyboardFocusWithin) FocusPage();
            }), System.Windows.Threading.DispatcherPriority.Input);
        }
        internal void Collapse()
        {
            if (compact || !Save()) return;
            compact = true;
            Go(0);
            Visible("Sheet", false);
            Visible("Float", true);
            Width = Height = Small;
            Place(anchorX,anchorY);
        }
    }
}
