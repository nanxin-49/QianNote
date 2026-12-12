using System;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Rendering;

namespace QianNote
{
    // Adapted from Noty/Editor/Styler.cs and Noty/Core/TaskSyntax.cs (MIT).
    // Keep the user's Markdown intact. Only the visual line has styled spans.
    internal sealed class Markdown : DocumentColorizingTransformer
    {
        internal static readonly Regex Prefix = new Regex(@"^([ \t]*)([-*+][ \t]+)(?:\[([ xX])\][ \t]+)?");
        static readonly Regex Heading = new Regex(@"^(#{1,6})[ \t]+(?=\S)");
        static readonly Regex Inline = new Regex(@"(?<code>\x60[^\x60]+\x60)|(?<bold>(\*\*|__)(?=\S).+?(?<=\S)\1)|(?<strike>~~(?=\S).+?(?<=\S)~~)");
        readonly TextEditor editor;
        internal int ActiveLine;
        Brush Soft, Code, CodeBg, Muted;
        internal void SetColors(Brush soft, Brush code, Brush bg, Brush muted)
        {
            Soft = soft; Code = code; CodeBg = bg; Muted = muted;
        }
        internal static Brush BrushOf(string hex)
        {
            Brush b = (Brush)new BrushConverter().ConvertFromString(hex);
            b.Freeze();
            return b;
        }
        internal Markdown(TextEditor editor)
        {
            this.editor = editor;
            var view = editor.TextArea.TextView;
            view.LineTransformers.Add(this);
            view.ElementGenerators.Insert(0, new Bullets(this));
            editor.Options.EnableHyperlinks = false;
            editor.Options.EnableEmailHyperlinks = false;
            editor.Options.ShowBoxForControlCharacters = false;
            editor.TextArea.Caret.PositionChanged += delegate { UpdateLine(); };
            editor.IsKeyboardFocusWithinChanged += delegate { UpdateLine(); };
        }
        internal void UpdateLine()
        {
            int next = !editor.IsReadOnly && editor.IsKeyboardFocusWithin ? editor.TextArea.Caret.Line : 0;
            if (ActiveLine == next) return;
            int old = ActiveLine;
            ActiveLine = next;
            foreach (int n in new[]{old, next})
                if (n > 0 && n <= editor.Document.LineCount)
                    editor.TextArea.TextView.Redraw(editor.Document.GetLineByNumber(n));
        }
        static void Weight(VisualLineElement e)
        {
            var font = e.TextRunProperties.Typeface;
            e.TextRunProperties.SetTypeface(new Typeface(font.FontFamily, font.Style, FontWeights.Bold, font.Stretch));
        }
        void Mark(int start, int count, bool edit)
        {
            ChangeLinePart(start, start + count, e => {
                e.TextRunProperties.SetForegroundBrush(edit ? Soft : Brushes.Transparent);
                if (!edit) e.TextRunProperties.SetFontRenderingEmSize(0.1);
            });
        }
        protected override void ColorizeLine(DocumentLine line)
        {
            if (line.Length == 0 || line.Length > 8192) return;
            string s = CurrentContext.Document.GetText(line);
            int offset = line.Offset;
            bool edit = line.LineNumber == ActiveLine;
            Match h = Heading.Match(s), prefix = Prefix.Match(s);
            if (h.Success)
            {
                double sz = editor.FontSize + Math.Max(2, 10 - h.Groups[1].Length * 2);
                ChangeLinePart(offset, line.EndOffset, e => { Weight(e); e.TextRunProperties.SetFontRenderingEmSize(sz); });
                Mark(offset, h.Length, edit);
            }
            if (prefix.Success)
            {
                if (edit) Mark(offset, prefix.Length, true);
                if (prefix.Groups[3].Success && prefix.Groups[3].Value != " " && s.Length > prefix.Length)
                    ChangeLinePart(offset + prefix.Length, line.EndOffset, e => {
                        e.TextRunProperties.SetForegroundBrush(Muted);
                        e.TextRunProperties.SetTextDecorations(TextDecorations.Strikethrough);
                    });
            }
            foreach (Match m in Inline.Matches(s, prefix.Length))
            {
                bool code = m.Groups["code"].Success;
                int n = code ? 1 : 2, start = offset + m.Index, end = start + m.Length;
                Mark(start, n, edit);
                Mark(end - n, n, edit);
                ChangeLinePart(start + n, end - n, e => {
                    if (code)
                    {
                        e.TextRunProperties.SetForegroundBrush(Code);
                        e.TextRunProperties.SetBackgroundBrush(CodeBg);
                        e.TextRunProperties.SetTypeface(new Typeface("Consolas, Microsoft YaHei UI"));
                    }
                    else if (m.Groups["bold"].Success) Weight(e);
                    else e.TextRunProperties.SetTextDecorations(TextDecorations.Strikethrough);
                });
            }
        }

        // Map one visible marker to its original range, so clicking restores the right caret.
        sealed class Bullets : VisualLineElementGenerator
        {
            readonly Markdown owner;
            Match prefix;
            int start;
            internal Bullets(Markdown md) { owner = md; }
            public override void StartGeneration(ITextRunConstructionContext context)
            {
                base.StartGeneration(context);
                var line = context.VisualLine.FirstDocumentLine;
                prefix = line.LineNumber == owner.ActiveLine || line.Length > 8192 ? Match.Empty :
                    Prefix.Match(context.Document.GetText(line));
                start = line.Offset + prefix.Groups[1].Length;
            }
            public override int GetFirstInterestedOffset(int from)
            {
                return prefix.Success && from <= start ? start : -1;
            }
            public override VisualLineElement ConstructElement(int offset)
            {
                if (!prefix.Success || offset != start) return null;
                string task = prefix.Groups[3].Value;
                return new FormattedTextElement(task == "" ? "•  " : task == " " ? "☐ " : "☑ ",
                    prefix.Length - prefix.Groups[1].Length);
            }
        }
    }
}
