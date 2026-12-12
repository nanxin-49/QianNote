using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using ICSharpCode.AvalonEdit;

namespace QianNote
{
    internal partial class NoteWindow
    {
        bool dark;
        bool statusError;
        int transparency;
        readonly DispatcherTimer appearanceSave = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };

        void InitAppearance()
        {
            var slider = Get<Slider>("Transparency");
            slider.Value = transparency;
            slider.ValueChanged += delegate {
                transparency = (int)Math.Round(slider.Value);
                ApplyTransparency();
                appearanceSave.Stop();
                appearanceSave.Start();
            };
            appearanceSave.Tick += delegate { appearanceSave.Stop(); Remember(); };
            Closed += delegate { appearanceSave.Stop(); };
            Btn("Mode").Click += delegate {
                dark = !dark;
                ApplyTheme();
                Remember();
                RestoreFocus();
            };
            Btn("Alpha").Click += delegate {
                if (AlphaOpen) CloseAlpha();
                else {
                    Visible("AlphaPanel", true);
                    Btn("Alpha").Background = Tone("Wash");
                    slider.Focus();
                }
            };
            Btn("ResetAlpha").Click += delegate { slider.Value = 0; };
            PreviewMouseWheel += delegate(object sender, MouseWheelEventArgs e) {
                if (Keyboard.Modifiers != ModifierKeys.Control) return;
                slider.Value = Math.Max(slider.Minimum, Math.Min(slider.Maximum, slider.Value - 5 * Math.Sign(e.Delta)));
                e.Handled = true;
            };
            ApplyTheme();
        }
        bool AlphaOpen { get { return Get<Border>("AlphaPanel").Visibility == Visibility.Visible; } }
        void CloseAlpha()
        {
            Visible("AlphaPanel", false);
            Btn("Alpha").Background = Brushes.Transparent;
            if (!compact) RestoreFocus();
        }
        void RestoreFocus()
        {
            if (page == 0) edit.TextArea.Focus();
            else if (page == 1) Get<TextBox>("Find").Focus();
            else reader.TextArea.Focus();
        }
        Brush Tone(string key) { return (Brush)root.Resources[key]; }
        void SetTone(string key, string day, string night)
        {
            root.Resources[key] = Markdown.BrushOf(dark ? night : day);
        }

        void ApplyTheme()
        {
            SetTone("Ink", "#182129", "#F1F5F8");
            SetTone("Muted", "#536370", "#AFBDC9");
            SetTone("Frame", "#86949D", "#6A7883");
            SetTone("Line", "#405E707F", "#485F7587");
            SetTone("Signal", "#007993", "#3CDAFF");
            SetTone("TopTint", "#20728B9C", "#71060B11");
            SetTone("Panel", "#F5F8FA", "#171D23");
            SetTone("Wash", "#2549697F", "#335C768B");
            SetTone("Error", "#B92420", "#FF9A82");
            SetTone("Marker", "#577588", "#91B6CB");
            SetTone("Code", "#00677A", "#85E8FD");
            SetTone("CodeBg", "#CCE9F0", "#153C4C");
            Visible("Moon", !dark);
            Visible("Sun", dark);
            string mode = dark ? "切换到浅色" : "切换到深色";
            Btn("Mode").ToolTip = mode;
            System.Windows.Automation.AutomationProperties.SetName(Btn("Mode"), mode);
            if (AlphaOpen) Btn("Alpha").Background = Tone("Wash");
            Label("Status").Foreground = Tone(statusError ? "Error" : "Muted");
            foreach (var editor in new[]{edit,reader})
            {
                editor.Foreground = Tone("Ink");
                editor.TextArea.Caret.CaretBrush = Tone("Ink");
                editor.TextArea.SelectionBrush = Markdown.BrushOf(dark ? "#22657E" : "#8DDEEF");
                foreach (var t in editor.TextArea.TextView.LineTransformers)
                {
                    var md = t as Markdown;
                    if (md != null) md.SetColors(Tone("Marker"), Tone("Code"), Tone("CodeBg"), Tone("Muted"));
                }
                editor.TextArea.TextView.Redraw();
            }
            ApplyTransparency();
        }
        void ApplyTransparency()
        {
            // Fade only the backing surface. Text, controls and the emblem remain visible.
            Color color = ((SolidColorBrush)Tone("Panel")).Color;
            color.A = (byte)Math.Round(255 * (1 - transparency / 100.0));
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            Get<Border>("Sheet").Background = Get<Border>("Float").Background = brush;
            Label("Percent").Text = transparency + "%";
            Btn("Alpha").ToolTip = "背景透明度 " + transparency + "%  ·  Ctrl + 滚轮";
            Get<Border>("Float").ToolTip = "展开随手记  ·  拖动移动  ·  透明度 " + transparency + "%";
        }
    }
}
